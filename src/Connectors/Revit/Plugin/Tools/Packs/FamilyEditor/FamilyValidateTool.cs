using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Modularis.Revit.Mcp.Tools;

/// <summary>
/// family_validate: audit_family, validate_family_types. Read-only structural checks on a family session.
/// The findings are facts about the family; judging them against company standards is the job of the
/// skill that has read the approved Knowledge sources, never of this tool.
/// </summary>
public sealed class FamilyValidateTool : IMcpRevitTool
{
    private static readonly string[] AuditChecks = { "parameters", "geometry", "references", "imports", "nested", "types" };

    public string Id => McpProtocol.FamilyValidateToolId;
    public string Description => McpProtocol.FamilyValidateDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var args = FamilyToolSupport.Read<FamilyValidateArguments>(request);
        var operation = (args.Operation ?? string.Empty).Trim().ToLowerInvariant();
        if (operation is not ("audit_family" or "validate_family_types"))
            return FamilyToolSupport.BadOperation(Id, args.Operation, "audit_family", "validate_family_types");
        var session = FamilyToolSupport.RequireSession(Id, args.FamilySessionId, out var failure);
        if (session == null) return failure!;
        try
        {
            return operation == "audit_family" ? Audit(session, args) : ValidateTypes(session, args);
        }
        catch (Exception exception)
        {
            return BridgeResponse.Failure(Id, "FAMILY_VALIDATE_FAILED", exception.Message);
        }
    }

    private sealed record Finding(string Check, string Code, string Severity, string Message, int Count, long[] ElementIds);

    // ---- audit_family -------------------------------------------------------------------------

    private BridgeResponse Audit(FamilySession session, FamilyValidateArguments args)
    {
        var document = session.Document;
        var selected = (args.Checks ?? Array.Empty<string>()).Select(c => c.Trim().ToLowerInvariant()).Where(c => c.Length > 0).ToHashSet();
        var unknown = selected.Except(AuditChecks).ToArray();
        if (unknown.Length > 0)
            return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", $"Unknown check(s): {string.Join(", ", unknown)}. Valid: {string.Join(", ", AuditChecks)}.");
        bool Run(string check) => selected.Count == 0 || selected.Contains(check);

        var findings = new List<Finding>();

        if (Run("parameters"))
        {
            var parameters = FamilyToolSupport.Parameters(document);
            var duplicates = parameters.GroupBy(p => p.Definition.Name, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).ToArray();
            if (duplicates.Length > 0)
                findings.Add(new Finding("parameters", "duplicate_parameter_names", "warning", $"Parameter names that differ only by case: {string.Join(", ", duplicates.Select(g => g.Key))}.", duplicates.Length, Array.Empty<long>()));
            var analysis = FamilyDependencyAnalysis.Run(document);
            if (analysis.Unreferenced.Count > 0)
                findings.Add(new Finding("parameters", "unreferenced_parameters", "info", $"Parameters with no formula reference, labeled dimension or element association: {string.Join(", ", analysis.Unreferenced.Take(20))}{(analysis.Unreferenced.Count > 20 ? ", ..." : string.Empty)}.", analysis.Unreferenced.Count, Array.Empty<long>()));
            var shared = parameters.Count(p => p.IsShared);
            findings.Add(new Finding("parameters", "parameter_summary", "info", $"{parameters.Count} parameter(s): {parameters.Count(p => p.IsInstance)} instance, {parameters.Count(p => !p.IsInstance)} type, {shared} shared, {parameters.Count(p => p.IsDeterminedByFormula)} formula-driven.", parameters.Count, Array.Empty<long>()));
        }

        if (Run("geometry"))
        {
            var forms = FamilyToolSupport.Forms(document).ToList();
            var solids = forms.Count(f => (f as GenericForm)?.IsSolid == true);
            if (forms.Count == 0)
                findings.Add(new Finding("geometry", "no_forms", "warning", "The family has no extrusion, blend, revolve, sweep, swept blend or free-form geometry.", 0, Array.Empty<long>()));
            else if (solids == 0)
                findings.Add(new Finding("geometry", "no_solid_forms", "warning", "The family has forms but none is solid.", forms.Count, Array.Empty<long>()));

            var manager = document.FamilyManager;
            var options = new Options { ComputeReferences = true, DetailLevel = ViewDetailLevel.Fine };
            var byCategory = new List<long>();
            foreach (var form in forms.Where(f => (f as GenericForm)?.IsSolid == true))
            {
                var parameter = form.get_Parameter(BuiltInParameter.MATERIAL_ID_PARAM);
                if (parameter == null) continue;
                var material = parameter.AsElementId();
                if (material != ElementId.InvalidElementId) continue;
                try { if (manager.GetAssociatedFamilyParameter(parameter) != null) continue; } catch { }
                var painted = false;
                try
                {
                    var geometry = form.get_Geometry(options);
                    if (geometry != null)
                        foreach (var obj in geometry)
                            if (obj is Solid solid && solid.Volume > 1e-9)
                                foreach (Face face in solid.Faces)
                                    if (document.IsPainted(form.Id, face)) { painted = true; break; }
                }
                catch { }
                if (!painted) byCategory.Add(FamilyToolSupport.IdOf(form.Id));
            }
            if (byCategory.Count > 0)
                findings.Add(new Finding("geometry", "solids_material_by_category", "info", $"{byCategory.Count} solid form(s) have no material, no material parameter and no painted face (they use the subcategory/category material).", byCategory.Count, byCategory.Take(20).ToArray()));
        }

        if (Run("references"))
        {
            var planes = FamilyToolSupport.Collect<ReferencePlane>(document).ToList();
            var repeated = planes.GroupBy(p => p.Name, StringComparer.Ordinal).Where(g => g.Count() > 1).ToArray();
            if (repeated.Length > 0)
            {
                var ids = repeated.SelectMany(g => g).Select(p => FamilyToolSupport.IdOf(p.Id)).ToArray();
                findings.Add(new Finding("references", "repeated_reference_plane_names", "info", $"{ids.Length} reference plane(s) share a name with another plane (typically unnamed default planes): {string.Join(", ", repeated.Select(g => $"'{g.Key}' x{g.Count()}"))}.", ids.Length, ids.Take(20).ToArray()));
            }
            var unlabeled = 0;
            foreach (var dimension in FamilyToolSupport.Collect<Dimension>(document))
            {
                try { if (dimension.FamilyLabel == null) unlabeled++; } catch { }
            }
            findings.Add(new Finding("references", "reference_summary", "info", $"{planes.Count} reference plane(s); {unlabeled} dimension(s) without a parameter label.", planes.Count, Array.Empty<long>()));
        }

        if (Run("imports"))
        {
            var imports = FamilyToolSupport.Collect<ImportInstance>(document).ToList();
            if (imports.Count > 0)
                findings.Add(new Finding("imports", "import_instances", "warning", $"{imports.Count} imported CAD/other instance(s) in the family; imports add file weight and are not parametric.", imports.Count, imports.Take(20).Select(i => FamilyToolSupport.IdOf(i.Id)).ToArray()));
        }

        if (Run("nested"))
        {
            var nested = FamilyToolSupport.Collect<FamilyInstance>(document).Where(i => i.Symbol?.Family != null).ToList();
            if (nested.Count > 0)
            {
                var families = nested.Select(i => i.Symbol.Family).GroupBy(f => FamilyToolSupport.IdOf(f.Id)).Select(g => g.First()).ToList();
                var notShared = families.Where(f => FamilyToolSupport.ReadFlag(f, BuiltInParameter.FAMILY_SHARED) != true).Select(f => f.Name).ToArray();
                findings.Add(new Finding("nested", "nested_summary", "info", $"{nested.Count} nested instance(s) of {families.Count} family(ies); {notShared.Length} not shared{(notShared.Length > 0 ? $": {string.Join(", ", notShared.Take(10))}" : string.Empty)}.", nested.Count, Array.Empty<long>()));
            }
        }

        if (Run("types"))
        {
            var count = FamilyToolSupport.Types(document).Count;
            if (count == 0)
                findings.Add(new Finding("types", "no_types", "warning", "The family has no types.", 0, Array.Empty<long>()));
            else
                findings.Add(new Finding("types", "type_summary", "info", $"{count} type(s).", count, Array.Empty<long>()));
        }

        return RevitInspectionTools.Success(Id, $"Audit of '{session.FamilyName}': {findings.Count(f => f.Severity == "warning")} warning(s), {findings.Count(f => f.Severity == "info")} info.", new
        {
            familyName = session.FamilyName,
            checks = selected.Count == 0 ? AuditChecks : selected.ToArray(),
            warnings = findings.Count(f => f.Severity == "warning"),
            infos = findings.Count(f => f.Severity == "info"),
            findings = findings.Select(f => new { check = f.Check, code = f.Code, severity = f.Severity, message = f.Message, count = f.Count, elementIds = f.ElementIds.Length == 0 ? null : f.ElementIds })
        }, new List<string> { "Findings are structural facts. Compare them with approved Knowledge sources (naming, parameters) before calling anything non-compliant." });
    }

    // ---- validate_family_types ----------------------------------------------------------------

    private BridgeResponse ValidateTypes(FamilySession session, FamilyValidateArguments args)
    {
        var document = session.Document;
        var types = FamilyToolSupport.Types(document);
        var parameters = FamilyToolSupport.Parameters(document).Where(p => !p.IsInstance).ToList();
        var findings = new List<object>();

        // Name hygiene.
        foreach (var group in types.GroupBy(t => t.Name.Trim(), StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
            findings.Add(new { code = "duplicate_type_names", severity = "warning", message = $"Type names equal ignoring case/whitespace: {string.Join(", ", group.Select(t => $"'{t.Name}'"))}." });
        foreach (var type in types.Where(t => t.Name != t.Name.Trim() || t.Name.Length == 0))
            findings.Add(new { code = "type_name_whitespace", severity = "warning", message = $"Type name '{type.Name}' has leading/trailing whitespace or is empty." });

        // Value grid: every type value is read without touching CurrentType.
        var grid = types.ToDictionary(t => t.Name, t => parameters.Select(p => FamilyToolSupport.TypeValue(t, p)).ToArray(), StringComparer.Ordinal);

        // Types with identical type-parameter values (candidates for duplicates).
        foreach (var group in types.Where(t => grid.ContainsKey(t.Name)).GroupBy(t => string.Join("\u0001", grid[t.Name])).Where(g => g.Count() > 1 && parameters.Count > 0))
            findings.Add(new { code = "identical_type_values", severity = "info", message = $"Types with identical type-parameter values: {string.Join(", ", group.Select(t => $"'{t.Name}'"))}." });

        // Lengths that are zero or negative, and formula-driven values that differ between types without a reason to.
        for (var i = 0; i < parameters.Count; i++)
        {
            var parameter = parameters[i];
            if (parameter.StorageType != StorageType.Double) continue;
            var isLength = false;
            try { isLength = parameter.Definition.GetDataType() == SpecTypeId.Length; } catch { }
            if (!isLength) continue;
            var bad = new List<string>();
            foreach (var type in types)
            {
                double? value = null;
                try { value = type.AsDouble(parameter); } catch { }
                if (value.HasValue && value.Value <= 0) bad.Add(type.Name);
            }
            if (bad.Count > 0)
                findings.Add(new { code = "non_positive_length", severity = "info", message = $"Length parameter '{parameter.Definition.Name}' is zero or negative in: {string.Join(", ", bad.Take(10).Select(n => $"'{n}'"))}{(bad.Count > 10 ? ", ..." : string.Empty)}.", parameter = parameter.Definition.Name, types = bad.Take(20).ToArray() });
        }

        // Empty text values per type.
        for (var i = 0; i < parameters.Count; i++)
        {
            var parameter = parameters[i];
            if (parameter.StorageType != StorageType.String || parameter.IsDeterminedByFormula) continue;
            var empty = types.Where(t => string.IsNullOrEmpty(grid[t.Name][i])).Select(t => t.Name).ToArray();
            if (empty.Length > 0 && empty.Length < types.Count)
                findings.Add(new { code = "partially_empty_text_parameter", severity = "info", message = $"Text parameter '{parameter.Definition.Name}' is empty in {empty.Length} of {types.Count} type(s).", parameter = parameter.Definition.Name, types = empty.Take(20).ToArray() });
        }

        return RevitInspectionTools.Success(Id, $"Validated {types.Count} type(s) across {parameters.Count} type parameter(s): {findings.Count} finding(s).", new
        {
            familyName = session.FamilyName,
            typeCount = types.Count,
            typeParameterCount = parameters.Count,
            findingCount = findings.Count,
            findings
        }, new List<string> { "Values are read directly from each type; FamilyManager.CurrentType is not changed (it is unreliable in some Revit 2025 builds)." });
    }

}
