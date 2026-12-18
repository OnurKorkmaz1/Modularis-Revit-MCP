using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Compatibility;
using Modularis.Revit.Mcp.Contracts;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Modularis.Revit.Mcp.Tools;

/// <summary>
/// family_inspect: get_family_document_info, get_family_geometry, get_nested_family_tree,
/// analyze_family_dependencies, get_family_sizes. Read-only; works on a family session
/// (and, for analyze_family_dependencies scope=project, on a family in the active project).
/// </summary>
public sealed class FamilyInspectTool : IMcpRevitTool
{
    public string Id => McpProtocol.FamilyInspectToolId;
    public string Description => McpProtocol.FamilyInspectDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var args = FamilyToolSupport.Read<FamilyInspectArguments>(request);
        var operation = (args.Operation ?? string.Empty).Trim().ToLowerInvariant();
        if (operation == "analyze_family_dependencies" && string.Equals(args.Scope, "project", StringComparison.OrdinalIgnoreCase))
            return ProjectDependencies(application, args);

        var valid = new[] { "get_family_document_info", "get_family_geometry", "get_nested_family_tree", "analyze_family_dependencies", "get_family_sizes" };
        if (!valid.Contains(operation)) return FamilyToolSupport.BadOperation(Id, args.Operation, valid);

        var session = FamilyToolSupport.RequireSession(Id, args.FamilySessionId, out var failure);
        if (session == null) return failure!;

        try
        {
            return operation switch
            {
                "get_family_document_info" => DocumentInfo(session),
                "get_family_geometry" => Geometry(session, args),
                "get_nested_family_tree" => NestedTree(session, args),
                "analyze_family_dependencies" => FamilyDependencies(session, args),
                _ => Sizes(session, args)
            };
        }
        catch (Exception exception)
        {
            return BridgeResponse.Failure(Id, "FAMILY_INSPECT_FAILED", exception.Message);
        }
    }

    // ---- get_family_document_info -------------------------------------------------------------

    private BridgeResponse DocumentInfo(FamilySession session)
    {
        var document = session.Document;
        var owner = document.OwnerFamily;
        var parameters = FamilyToolSupport.Parameters(document);
        var types = FamilyToolSupport.Types(document);

        var counts = new
        {
            extrusions = FamilyToolSupport.Count<Extrusion>(document),
            blends = FamilyToolSupport.Count<Blend>(document),
            revolutions = FamilyToolSupport.Count<Revolution>(document),
            sweeps = FamilyToolSupport.Count<Sweep>(document),
            sweptBlends = FamilyToolSupport.Count<SweptBlend>(document),
            freeForms = FamilyToolSupport.Count<FreeFormElement>(document),
            conceptualForms = FamilyToolSupport.Count<Form>(document),
            referencePlanes = FamilyToolSupport.Count<ReferencePlane>(document),
            dimensions = FamilyToolSupport.Count<Dimension>(document),
            nestedInstances = FamilyToolSupport.Count<FamilyInstance>(document),
            imports = FamilyToolSupport.Count<ImportInstance>(document),
            textNotes = FamilyToolSupport.Count<TextNote>(document)
        };

        var data = new
        {
            session = FamilyToolSupport.Describe(session),
            title = document.Title,
            isModified = SafeModified(document),
            category = owner?.FamilyCategory?.Name,
            isParametric = SafeBool(() => owner?.IsParametric),
            isInPlace = SafeBool(() => owner?.IsInPlace),
            workPlaneBased = owner == null ? null : FamilyToolSupport.ReadFlag(owner, BuiltInParameter.FAMILY_WORK_PLANE_BASED),
            alwaysVertical = owner == null ? null : FamilyToolSupport.ReadFlag(owner, BuiltInParameter.FAMILY_ALWAYS_VERTICAL),
            shared = owner == null ? null : FamilyToolSupport.ReadFlag(owner, BuiltInParameter.FAMILY_SHARED),
            typeCount = types.Count,
            parameterCount = parameters.Count,
            instanceParameters = parameters.Count(p => p.IsInstance),
            typeParameters = parameters.Count(p => !p.IsInstance),
            sharedParameters = parameters.Count(p => p.IsShared),
            formulaParameters = parameters.Count(p => p.IsDeterminedByFormula),
            reportingParameters = parameters.Count(p => p.IsReporting),
            elementCounts = counts
        };
        return RevitInspectionTools.Success(Id, $"Family document info for '{session.FamilyName}'.", data);
    }

    // ---- get_family_geometry ------------------------------------------------------------------

    /// <summary>
    /// Reads the solids of a form, including combined forms whose solids can sit inside geometry instances.
    /// Tries with references first and without them when nothing was found, and reports why geometry is missing.
    /// </summary>
    private static List<Solid> ReadFormSolids(Element form, Options options, out string? note)
    {
        note = null;
        var found = new List<Solid>();
        foreach (var computeReferences in new[] { true, false })
        {
            try
            {
                var attempt = new Options { ComputeReferences = computeReferences, DetailLevel = options.DetailLevel, IncludeNonVisibleObjects = true };
                var geometry = form.get_Geometry(attempt);
                if (geometry != null) CollectSolids(geometry, found);
                if (found.Count > 0) { note = computeReferences ? null : "Geometry was read without references (face painting cannot be checked for references)."; return found; }
            }
            catch (Exception exception)
            {
                note = "Geometry could not be read: " + exception.Message;
            }
        }
        return found;
    }

    private static void CollectSolids(IEnumerable<GeometryObject> objects, List<Solid> into)
    {
        foreach (var item in objects)
        {
            if (item is Solid solid && solid.Faces.Size > 0) into.Add(solid);
            else if (item is GeometryInstance instance) CollectSolids(instance.GetInstanceGeometry(), into);
        }
    }

    private BridgeResponse Geometry(FamilySession session, FamilyInspectArguments args)
    {
        var document = session.Document;
        var manager = document.FamilyManager;
        var limit = FamilyToolSupport.Cap(args.Limit, 100, 500);
        var faceLimit = FamilyToolSupport.Cap(args.FaceLimit, 200, 2000);
        var options = new Options { ComputeReferences = true, DetailLevel = ViewDetailLevel.Fine, IncludeNonVisibleObjects = false };

        // A combination owns the solid of the forms it combined; its members then report no geometry. List it too.
        var forms = FamilyToolSupport.Forms(document).Concat(new FilteredElementCollector(document).OfClass(typeof(GeomCombination)).ToElements()).ToList();
        var items = new List<object>();
        var materialTotals = new Dictionary<long, (string? name, int faces)>();
        var totalFaces = 0;
        var totalPainted = 0;
        var solids = 0;
        var voids = 0;

        foreach (var form in forms)
        {
            bool? isSolid = (form as GenericForm)?.IsSolid;
            if (isSolid == true) solids++; else if (isSolid == false) voids++;

            var materialParameter = form.get_Parameter(BuiltInParameter.MATERIAL_ID_PARAM);
            ElementId? materialId = materialParameter?.AsElementId();
            string? associated = null;
            if (materialParameter != null)
            {
                try { associated = manager.GetAssociatedFamilyParameter(materialParameter)?.Definition.Name; } catch { }
            }
            var subcategory = (form as GenericForm)?.Subcategory;

            var faces = new List<object>();
            var faceCount = 0;
            var paintedCount = 0;
            var paintedByMaterial = new Dictionary<long, int>();
            string? geometryNote = null;
            var formSolids = ReadFormSolids(form, options, out geometryNote);
            foreach (var solid in formSolids)
            {
                foreach (Face face in solid.Faces)
                {
                    faceCount++;
                    long? paintedMaterial = null;
                    try
                    {
                        if (document.IsPainted(form.Id, face))
                        {
                            paintedCount++;
                            var paint = document.GetPaintedMaterial(form.Id, face);
                            paintedMaterial = FamilyToolSupport.IdOf(paint);
                            paintedByMaterial[paintedMaterial.Value] = paintedByMaterial.TryGetValue(paintedMaterial.Value, out var n) ? n + 1 : 1;
                        }
                    }
                    catch { }
                    if (args.IncludeFaces && faces.Count < faceLimit)
                        faces.Add(new { index = faceCount - 1, type = face.GetType().Name, areaM2 = Math.Round(face.Area * FamilyToolSupport.SqFeetToSqM, 4), paintedMaterialId = paintedMaterial });
                }
            }
            if (faceCount == 0 && geometryNote == null)
            {
                var owner = CombinationId(form);
                geometryNote = owner != null
                    ? $"This form is combined into combination {owner}; the solid is reported on that combination."
                    : "The form returned no solid with faces.";
            }
            totalFaces += faceCount;
            totalPainted += paintedCount;
            foreach (var pair in paintedByMaterial)
            {
                var name = FamilyToolSupport.MaterialName(document, FamilyToolSupport.ElementIdFrom(pair.Key));
                materialTotals[pair.Key] = materialTotals.TryGetValue(pair.Key, out var existing) ? (name, existing.faces + pair.Value) : (name, pair.Value);
            }

            if (items.Count < limit)
            {
                items.Add(new
                {
                    id = FamilyToolSupport.IdOf(form.Id),
                    kind = form.GetType().Name,
                    isSolid,
                    combinationId = CombinationId(form),
                    subcategory = subcategory?.Name,
                    materialId = materialId == null || materialId == ElementId.InvalidElementId ? (long?)null : FamilyToolSupport.IdOf(materialId),
                    materialName = FamilyToolSupport.MaterialName(document, materialId),
                    materialParameter = associated,
                    subcategoryMaterial = FamilyToolSupport.MaterialName(document, subcategory?.Material?.Id),
                    faceCount,
                    paintedFaceCount = paintedCount,
                    geometryNote,
                    paintedMaterials = paintedByMaterial.Select(p => new { materialId = p.Key, name = FamilyToolSupport.MaterialName(document, FamilyToolSupport.ElementIdFrom(p.Key)), faceCount = p.Value }).ToArray(),
                    boundsMm = FamilyToolSupport.BoxMm(form.get_BoundingBox(null)),
                    faces = args.IncludeFaces ? faces : null
                });
            }
        }

        var warnings = new List<string>();
        if (forms.Count > items.Count) warnings.Add($"Returned {items.Count} of {forms.Count} forms; raise limit to see more.");
        return RevitInspectionTools.Success(Id, $"Returned {items.Count} form(s) with material and painted-face data.", new
        {
            familyName = session.FamilyName,
            formCount = forms.Count,
            solidCount = solids,
            voidCount = voids,
            totalFaces,
            paintedFaces = totalPainted,
            paintedMaterials = materialTotals.Select(p => new { materialId = p.Key, name = p.Value.name, faceCount = p.Value.faces }).ToArray(),
            forms = items
        }, warnings);
    }

    // ---- get_nested_family_tree ---------------------------------------------------------------

    private BridgeResponse NestedTree(FamilySession session, FamilyInspectArguments args)
    {
        var depth = Math.Clamp(args.Depth ?? 1, 1, 3);
        var budget = FamilyToolSupport.Cap(args.Limit, 100, 300);
        var warnings = new List<string>();
        var tree = BuildTree(session.Document, 1, depth, ref budget, warnings);
        if (budget <= 0) warnings.Add("Node limit reached; the tree is truncated.");
        return RevitInspectionTools.Success(Id, $"Nested family tree for '{session.FamilyName}' (depth {depth}).", new { familyName = session.FamilyName, depth, nested = tree }, warnings);
    }

    private static List<object> BuildTree(Document document, int level, int maxDepth, ref int budget, List<string> warnings)
    {
        var nodes = new List<object>();
        var groups = FamilyToolSupport.Collect<FamilyInstance>(document)
            .Where(instance => instance.Symbol?.Family != null)
            .GroupBy(instance => FamilyToolSupport.IdOf(instance.Symbol.Id))
            .OrderBy(group => group.First().Symbol.FamilyName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(group => group.First().Symbol.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var childCache = new Dictionary<long, List<object>>();
        foreach (var group in groups)
        {
            if (budget <= 0) break;
            budget--;
            var symbol = group.First().Symbol;
            var family = symbol.Family;
            var familyId = FamilyToolSupport.IdOf(family.Id);
            List<object>? children = null;
            if (level < maxDepth && family.IsEditable)
            {
                if (!childCache.TryGetValue(familyId, out children))
                {
                    Document? nested = null;
                    try
                    {
                        nested = document.EditFamily(family);
                        children = BuildTree(nested, level + 1, maxDepth, ref budget, warnings);
                    }
                    catch (Exception exception)
                    {
                        warnings.Add($"Could not open nested family '{family.Name}': {exception.Message}");
                        children = null;
                    }
                    finally
                    {
                        if (nested != null) { try { nested.Close(false); } catch { } }
                    }
                    if (children != null) childCache[familyId] = children;
                }
            }
            nodes.Add(new
            {
                familyId,
                familyName = symbol.FamilyName,
                typeName = symbol.Name,
                category = family.FamilyCategory?.Name,
                isShared = FamilyToolSupport.ReadFlag(family, BuiltInParameter.FAMILY_SHARED),
                instanceCount = group.Count(),
                nested = children
            });
        }
        return nodes;
    }

    // ---- analyze_family_dependencies (scope=family) -------------------------------------------

    private BridgeResponse FamilyDependencies(FamilySession session, FamilyInspectArguments args)
    {
        var analysis = FamilyDependencyAnalysis.Run(session.Document);
        var limit = FamilyToolSupport.Cap(args.Limit, 200, 500);
        return RevitInspectionTools.Success(Id, $"Parameter dependency analysis for '{session.FamilyName}'.", new
        {
            familyName = session.FamilyName,
            scope = "family",
            parameterCount = analysis.Parameters.Count,
            formulas = analysis.Formulas.Take(limit).Select(f => new { parameter = f.Parameter, formula = f.Formula, references = f.References }).ToArray(),
            labeledDimensions = analysis.DimensionLabels.Select(p => new { parameter = p.Key, dimensions = p.Value }).ToArray(),
            associations = analysis.Associations.Take(limit).Select(a => new { parameter = a.Parameter, drives = a.Targets }).ToArray(),
            unreferencedCandidates = analysis.Unreferenced.Take(limit).ToArray()
        }, new List<string>
        {
            "Formula references are matched by parameter name and are approximate.",
            "unreferencedCandidates have no formula reference, labeled dimension or element association found; they may still drive something not inspected (arrays, visibility, type catalog, size tables). Treat as candidates, not proof."
        });
    }

    // ---- analyze_family_dependencies (scope=project) ------------------------------------------

    private BridgeResponse ProjectDependencies(UIApplication application, FamilyInspectArguments args)
    {
        var project = application.ActiveUIDocument?.Document;
        if (project == null) return RevitInspectionTools.NoDocument(Id);
        if (!args.FamilyId.HasValue) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "familyId is required for scope=project.");
        var family = project.GetElement(ElementIdCompat.FromInt64(args.FamilyId.Value)) as Family;
        if (family == null) return BridgeResponse.Failure(Id, "FAMILY_NOT_FOUND", "The requested family was not found in the active project.");

        var perType = new List<object>();
        var perLevel = new Dictionary<string, int>();
        var parents = new Dictionary<string, int>();
        int total = 0, hosted = 0, nestedInParent = 0, grouped = 0, assembled = 0, viewSpecific = 0;

        foreach (var symbolId in family.GetFamilySymbolIds())
        {
            var symbol = project.GetElement(symbolId) as FamilySymbol;
            if (symbol == null) continue;
            var count = 0;
            foreach (var element in new FilteredElementCollector(project).OfClass(typeof(FamilyInstance)).WherePasses(new FamilyInstanceFilter(project, symbolId)))
            {
                var instance = (FamilyInstance)element;
                count++;
                total++;
                if (instance.Host != null) hosted++;
                if (instance.SuperComponent is FamilyInstance parent)
                {
                    nestedInParent++;
                    var parentName = parent.Symbol?.FamilyName ?? "(unknown)";
                    parents[parentName] = parents.TryGetValue(parentName, out var p) ? p + 1 : 1;
                }
                if (instance.GroupId != ElementId.InvalidElementId) grouped++;
                if (instance.AssemblyInstanceId != ElementId.InvalidElementId) assembled++;
                if (instance.OwnerViewId != ElementId.InvalidElementId) viewSpecific++;
                var levelName = instance.LevelId == ElementId.InvalidElementId ? "(none)" : (project.GetElement(instance.LevelId)?.Name ?? "(unknown)");
                perLevel[levelName] = perLevel.TryGetValue(levelName, out var l) ? l + 1 : 1;
            }
            perType.Add(new { typeId = FamilyToolSupport.IdOf(symbolId), typeName = symbol.Name, instanceCount = count });
        }

        return RevitInspectionTools.Success(Id, $"Project usage of family '{family.Name}': {total} instance(s).", new
        {
            familyId = args.FamilyId.Value,
            familyName = family.Name,
            scope = "project",
            category = family.FamilyCategory?.Name,
            isEditable = family.IsEditable,
            isInPlace = family.IsInPlace,
            instanceCount = total,
            hostedInstances = hosted,
            nestedInParentInstances = nestedInParent,
            inGroups = grouped,
            inAssemblies = assembled,
            viewSpecific,
            types = perType,
            byLevel = perLevel.OrderByDescending(p => p.Value).Take(30).Select(p => new { level = p.Key, count = p.Value }).ToArray(),
            nestedInParentFamilies = parents.OrderByDescending(p => p.Value).Take(30).Select(p => new { family = p.Key, count = p.Value }).ToArray()
        }, new List<string>
        {
            "Counts FamilyInstance elements only. Tag, title block and other non-instance families report 0 even when used.",
            "Use of this family as a nested family inside other loadable families is not detected here; open those families with family_session and use get_nested_family_tree."
        });
    }

    // ---- get_family_sizes ---------------------------------------------------------------------

    private BridgeResponse Sizes(FamilySession session, FamilyInspectArguments args)
    {
        var document = session.Document;
        var typeLimit = FamilyToolSupport.Cap(args.Limit, 100, 300);
        var parameters = FamilyToolSupport.Parameters(document)
            .Where(p => args.IncludeInstanceParameters || !p.IsInstance)
            .Take(60).ToList();
        var types = FamilyToolSupport.Types(document);

        var rows = types.Take(typeLimit).Select(type => new
        {
            type = type.Name,
            values = parameters.Select(p => FamilyToolSupport.TypeValue(type, p)).ToArray()
        }).ToArray();

        string[] sizeTables = Array.Empty<string>();
        try
        {
            var manager = FamilySizeTableManager.GetFamilySizeTableManager(document, document.OwnerFamily.Id);
            if (manager != null) sizeTables = manager.GetAllSizeTableNames().ToArray();
        }
        catch { }

        var warnings = new List<string>();
        if (types.Count > rows.Length) warnings.Add($"Returned {rows.Length} of {types.Count} types; raise limit to see more.");
        return RevitInspectionTools.Success(Id, $"Type table: {rows.Length} type(s) x {parameters.Count} parameter(s).", new
        {
            familyName = session.FamilyName,
            typeCount = types.Count,
            parameters = parameters.Select(p => new
            {
                name = p.Definition.Name,
                isInstance = p.IsInstance,
                storageType = p.StorageType.ToString(),
                dataType = FamilyToolSupport.DataType(p),
                formula = p.IsDeterminedByFormula ? p.Formula : null
            }).ToArray(),
            types = rows,
            sizeTables
        }, warnings);
    }

    private static bool? SafeBool(Func<bool?> read)
    {
        try { return read(); } catch { return null; }
    }

    private static bool SafeModified(Document document)
    {
        try { return document.IsModified; } catch { return false; }
    }

    private static long? CombinationId(Element form)
    {
        try
        {
            if (form is not CombinableElement combinable) return null;
            foreach (GeomCombination combination in combinable.Combinations) return FamilyToolSupport.IdOf(combination.Id);
            return null;
        }
        catch { return null; }
    }

}

/// <summary>Parameter dependency graph inside a family document (shared by family_inspect and family_validate).</summary>
internal sealed class FamilyDependencyAnalysis
{
    public sealed record FormulaInfo(string Parameter, string Formula, string[] References);
    public sealed record AssociationInfo(string Parameter, string[] Targets);

    public List<FamilyParameter> Parameters { get; private set; } = new();
    public List<FormulaInfo> Formulas { get; } = new();
    public Dictionary<string, int> DimensionLabels { get; } = new();
    public List<AssociationInfo> Associations { get; } = new();
    public List<string> Unreferenced { get; } = new();

    public static FamilyDependencyAnalysis Run(Document document)
    {
        var result = new FamilyDependencyAnalysis { Parameters = FamilyToolSupport.Parameters(document) };
        var manager = document.FamilyManager;
        var referenced = new HashSet<string>(StringComparer.Ordinal);

        foreach (var parameter in result.Parameters.Where(p => p.IsDeterminedByFormula && !string.IsNullOrWhiteSpace(p.Formula)))
        {
            var formula = parameter.Formula!;
            var references = result.Parameters
                .Where(other => !ReferenceEquals(other, parameter) && Mentions(formula, other.Definition.Name))
                .Select(other => other.Definition.Name).ToArray();
            foreach (var name in references) referenced.Add(name);
            result.Formulas.Add(new FormulaInfo(parameter.Definition.Name, formula, references));
        }

        foreach (var dimension in FamilyToolSupport.Collect<Dimension>(document))
        {
            try
            {
                var label = dimension.FamilyLabel?.Definition?.Name;
                if (label == null) continue;
                referenced.Add(label);
                result.DimensionLabels[label] = result.DimensionLabels.TryGetValue(label, out var n) ? n + 1 : 1;
            }
            catch { }
        }

        var targets = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var associable = FamilyToolSupport.Forms(document).Concat(FamilyToolSupport.Collect<FamilyInstance>(document));
        foreach (var element in associable)
        {
            string elementLabel = element is FamilyInstance fi ? $"nested {fi.Symbol?.FamilyName}" : element.GetType().Name;
            foreach (Parameter parameter in element.Parameters)
            {
                FamilyParameter? associated = null;
                try { associated = manager.GetAssociatedFamilyParameter(parameter); } catch { }
                if (associated == null) continue;
                var name = associated.Definition.Name;
                referenced.Add(name);
                if (!targets.TryGetValue(name, out var list)) targets[name] = list = new List<string>();
                if (list.Count < 20) list.Add($"{elementLabel}.{parameter.Definition?.Name}");
            }
        }
        foreach (var pair in targets) result.Associations.Add(new AssociationInfo(pair.Key, pair.Value.ToArray()));

        foreach (var parameter in result.Parameters)
        {
            var name = parameter.Definition.Name;
            // Built-in family parameters have negative ids; they are never "unused user parameters".
            if (FamilyToolSupport.IdOf(parameter.Id) < 0) continue;
            if (!referenced.Contains(name)) result.Unreferenced.Add(name);
        }
        return result;
    }

    private static bool Mentions(string formula, string name) =>
        Regex.IsMatch(formula, @"(?<![\p{L}\p{N}_])" + Regex.Escape(name) + @"(?![\p{L}\p{N}_])", RegexOptions.CultureInvariant);
}
