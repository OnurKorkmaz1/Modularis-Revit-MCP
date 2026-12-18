using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Structure;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Compatibility;
using Modularis.Revit.Mcp.Contracts;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

/// <summary>
/// create_family_from_instances: copies the solids of project elements into a new non-adaptive family
/// (free-form elements), loads it into the project and places one instance at the original location.
/// </summary>
public sealed class CreateFamilyFromInstancesTool : IMcpRevitTool
{
    private const int MaxElements = 50;
    private const double Mm = 304.8;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string Id => McpProtocol.CreateFamilyFromInstancesToolId;
    public string Description => McpProtocol.CreateFamilyFromInstancesDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var project = application.ActiveUIDocument?.Document;
        if (project == null) return RevitInspectionTools.NoDocument(Id);
        if (project.IsFamilyDocument) return BridgeResponse.Failure(Id, "ACTIVE_DOCUMENT_IS_FAMILY", "The active document is a family; this tool works on the active project.");
        var args = JsonSerializer.Deserialize<CreateFamilyFromInstancesArguments>(string.IsNullOrWhiteSpace(request.ArgumentsJson) ? "{}" : request.ArgumentsJson, JsonOptions) ?? new CreateFamilyFromInstancesArguments();
        try
        {
            return Run(application, project, args, request);
        }
        catch (Exception exception)
        {
            return BridgeResponse.Failure(Id, "CREATE_FAMILY_FAILED", exception.Message);
        }
    }

    private BridgeResponse Run(UIApplication application, Document project, CreateFamilyFromInstancesArguments args, BridgeRequest request)
    {
        // ---- validate ------------------------------------------------------------------------
        var ids = (args.ElementIds ?? Array.Empty<long>()).Distinct().ToArray();
        if (ids.Length == 0) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "elementIds is required.");
        if (ids.Length > MaxElements) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", $"At most {MaxElements} elements per call.");
        var template = args.TemplatePath?.Trim();
        if (string.IsNullOrWhiteSpace(template) || !template!.EndsWith(".rft", StringComparison.OrdinalIgnoreCase) || !File.Exists(template))
            return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "templatePath must point to an existing .rft family template file.");
        var familyName = args.FamilyName?.Trim();
        if (string.IsNullOrWhiteSpace(familyName) || familyName!.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "familyName is required and must be a valid file name.");
        var originMode = (args.Origin ?? "bboxMin").Trim().ToLowerInvariant();
        if (originMode is not ("bboxmin" or "firstinstancelevel" or "point"))
            return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "origin must be bboxMin, firstInstanceLevel or point.");
        if (originMode == "point" && args.OriginMm == null) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "originMm is required when origin is 'point'.");
        var materialMode = (args.MaterialMode ?? "dominantFace").Trim().ToLowerInvariant();
        if (materialMode is not ("dominantface" or "persolid"))
            return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "materialMode must be dominantFace or perSolid.");

        var savePath = args.SavePath?.Trim();
        if (string.IsNullOrEmpty(savePath))
            savePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Modularis", "MCP", "families", familyName + ".rfa");
        if (!savePath!.EndsWith(".rfa", StringComparison.OrdinalIgnoreCase)) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "savePath must end with .rfa.");
        var warnings = new List<string>();
        var effectiveName = Path.GetFileNameWithoutExtension(savePath);
        if (!string.Equals(effectiveName, familyName, StringComparison.OrdinalIgnoreCase))
            warnings.Add($"The family is named '{effectiveName}' after the file name in savePath, not '{familyName}'.");

        var existing = FamilyToolSupport.Collect<Family>(project).FirstOrDefault(f => string.Equals(f.Name, effectiveName, StringComparison.OrdinalIgnoreCase));
        if (existing != null && !args.Overwrite)
            return BridgeResponse.Failure(Id, "FAMILY_EXISTS", $"A family named '{effectiveName}' is already loaded; set overwrite=true or choose another name.");

        // ---- read source geometry -------------------------------------------------------------
        var sources = new List<Element>();
        foreach (var id in ids)
        {
            var element = project.GetElement(ElementIdCompat.FromInt64(id));
            if (element == null) return BridgeResponse.Failure(Id, "ELEMENT_NOT_FOUND", $"Element {id} was not found.");
            sources.Add(element);
        }
        var solids = new List<(Element Source, Solid Solid)>();
        foreach (var element in sources)
        {
            var geometry = RevitGeometryHelper.Read(element, ViewDetailLevel.Fine);
            if (geometry.Solids.Count == 0) warnings.Add($"Element {ElementIdCompat.ToInt64(element.Id)} has no solid geometry and was skipped.");
            foreach (var solid in geometry.Solids) solids.Add((element, solid));
        }
        if (solids.Count == 0) return BridgeResponse.Failure(Id, "NO_GEOMETRY", "None of the elements has solid geometry to copy.");

        var sourceBounds = RevitGeometryHelper.Bounds(solids.Select(s => s.Solid))!.Value;
        var sourceVolume = solids.Sum(s => s.Solid.Volume);

        // ---- origin ---------------------------------------------------------------------------
        XYZ origin;
        Level? firstLevel = ResolveLevel(project, sources[0]);
        switch (originMode)
        {
            case "point":
                origin = new XYZ(args.OriginMm!.XMm / Mm, args.OriginMm.YMm / Mm, args.OriginMm.ZMm / Mm);
                break;
            case "firstinstancelevel":
                if (firstLevel == null)
                {
                    warnings.Add("The first element has no level; the bounding box minimum Z was used.");
                    origin = sourceBounds.Min;
                }
                else origin = new XYZ(sourceBounds.Min.X, sourceBounds.Min.Y, firstLevel.Elevation);
                break;
            default:
                origin = sourceBounds.Min;
                break;
        }
        var toFamily = Transform.CreateTranslation(-origin);

        // ---- materials ------------------------------------------------------------------------
        var sourceFaces = new List<(Face Face, int SolidIndex)>();
        for (var i = 0; i < solids.Count; i++)
            foreach (Face face in solids[i].Solid.Faces) sourceFaces.Add((face, i));

        var sumOfSolidsVolume = sourceVolume;
        var merged = false;
        List<SolidPlan> plan;
        if (args.MergeSolids && solids.Count > 1)
        {
            var groups = MergeTouching(solids.Select(s => s.Solid).ToList(), warnings);
            merged = groups.Count < solids.Count;
            // The form material (what the volume is made of, normally the concrete) comes from the source element;
            // a united solid takes the material with the largest volume over all sources.
            var overallMaterial = VolumeMaterial(sources);
            plan = merged
                ? groups.Select(g => new SolidPlan { Source = sources[0], Solid = g, MaterialId = overallMaterial, FromSourceFaces = true }).ToList()
                : solids.Select(item => new SolidPlan { Source = item.Source, Solid = item.Solid, MaterialId = VolumeMaterial(new[] { item.Source }) ?? overallMaterial, FromSourceFaces = true }).ToList();
            if (merged) sourceVolume = plan.Sum(p => p.Solid.Volume);
        }
        else
        {
            // Separate solids: each keeps its own volume material (the concrete); faces take the source face materials and joints stay empty.
            var overallMaterial = VolumeMaterial(sources);
            plan = solids.Select(item => new SolidPlan { Source = item.Source, Solid = item.Solid, MaterialId = VolumeMaterial(new[] { item.Source }) ?? overallMaterial, FromSourceFaces = true }).ToList();
        }
        var materialNames = solids.SelectMany(s => s.Solid.Faces.Cast<Face>().Select(f => f.MaterialElementId)).Concat(plan.Select(p => p.MaterialId))
            .Where(id => id != null && id != ElementId.InvalidElementId).Select(id => id!).DistinctBy(ElementIdCompat.ToInt64)
            .Select(id => project.GetElement(id) as Material).Where(m => m != null).Select(m => m!).ToList();

        var preview = new
        {
            sourceElements = sources.Count,
            solids = plan.Count,
            solidsWithMaterial = plan.Count(p => p.MaterialId != null),
            materials = materialNames.Select(m => m.Name).ToArray(),
            volumeM3 = sourceVolume * RevitGeometryHelper.CubicFeetToCubicMeters,
            merge = new
            {
                requested = args.MergeSolids,
                merged,
                resultSolids = plan.Count,
                sumOfSolidsVolumeM3 = sumOfSolidsVolume * RevitGeometryHelper.CubicFeetToCubicMeters,
                overlapVolumeM3 = (sumOfSolidsVolume - sourceVolume) * RevitGeometryHelper.CubicFeetToCubicMeters
            },
            boundingBoxMm = BoxMm(sourceBounds.Min, sourceBounds.Max),
            originMm = new { x = origin.X * Mm, y = origin.Y * Mm, z = origin.Z * Mm },
            transformTranslationMm = new { x = -origin.X * Mm, y = -origin.Y * Mm, z = -origin.Z * Mm },
            familyName = effectiveName,
            savePath,
            replacesExistingFamily = existing != null
        };
        if (request.Execution.DryRun)
            return RevitInspectionTools.Success(Id, $"Would copy {plan.Count} solid(s) from {sources.Count} element(s) into family '{effectiveName}'.", new { dryRun = true, preview }, warnings);

        // ---- build the family document ---------------------------------------------------------
        Directory.CreateDirectory(Path.GetDirectoryName(savePath)!);
        var familyDocument = application.Application.NewFamilyDocument(template);
        if (familyDocument == null) return BridgeResponse.Failure(Id, "CREATE_FAMILY_FAILED", "Revit could not create a family from the template.");
        Family? family = null;
        try
        {
            var copied = BuildFamily(project, familyDocument, plan, toFamily, materialNames, sourceFaces, warnings);
            if (copied == 0) return BridgeResponse.Failure(Id, "CREATE_FAMILY_FAILED", "No solid could be copied into the family; nothing was loaded.");

            // verification: volume and bounding box of the new family against the source
            var created = FamilyToolSupport.Collect<FreeFormElement>(familyDocument).ToList();
            var createdSolids = created.SelectMany(e => RevitGeometryHelper.Read(e, ViewDetailLevel.Fine).Solids).ToList();
            var targetVolume = createdSolids.Sum(s => s.Volume);
            var targetBounds = RevitGeometryHelper.Bounds(createdSolids);
            var expectedMax = sourceBounds.Max - origin;
            var expectedMin = sourceBounds.Min - origin;
            var volumeDeltaPercent = sourceVolume > 1e-9 ? Math.Abs(targetVolume - sourceVolume) / sourceVolume * 100.0 : 0;
            var boxDeltaMm = targetBounds == null ? double.NaN : Math.Max(
                Math.Max(Math.Abs(targetBounds.Value.Min.X - expectedMin.X), Math.Abs(targetBounds.Value.Min.Y - expectedMin.Y)),
                Math.Max(Math.Max(Math.Abs(targetBounds.Value.Min.Z - expectedMin.Z), Math.Abs(targetBounds.Value.Max.X - expectedMax.X)),
                    Math.Max(Math.Abs(targetBounds.Value.Max.Y - expectedMax.Y), Math.Abs(targetBounds.Value.Max.Z - expectedMax.Z)))) * Mm;
            var verified = copied == plan.Count && volumeDeltaPercent <= 0.5 && !double.IsNaN(boxDeltaMm) && boxDeltaMm <= 2.0;
            if (!verified) warnings.Add($"Verification differs: {copied} of {plan.Count} solid(s) copied, volume difference {volumeDeltaPercent:0.###}%, bounding box difference {boxDeltaMm:0.#} mm.");

            familyDocument.SaveAs(savePath, new SaveAsOptions { OverwriteExistingFile = true, MaximumBackups = 1 });
            family = familyDocument.LoadFamily(project, new LoadOptions(args.Overwrite));
            if (family == null) return BridgeResponse.Failure(Id, "CREATE_FAMILY_FAILED", "Revit did not load the new family into the project.");

            long? instanceId = null;
            long? symbolId = null;
            var deleted = 0;
            if (args.PlaceInstance)
            {
                var symbol = family.GetFamilySymbolIds().Select(id => project.GetElement(id)).OfType<FamilySymbol>().FirstOrDefault();
                if (symbol == null) warnings.Add("The loaded family has no type; no instance was placed.");
                else
                {
                    symbolId = ElementIdCompat.ToInt64(symbol.Id);
                    using var transaction = new Transaction(project, "Modularis MCP - Place created family");
                    transaction.Start();
                    try
                    {
                        if (!symbol.IsActive) { symbol.Activate(); project.Regenerate(); }
                        var level = firstLevel ?? FamilyToolSupport.Collect<Level>(project).OrderBy(l => Math.Abs(l.Elevation - origin.Z)).FirstOrDefault();
                        FamilyInstance instance;
                        if (level == null) instance = project.Create.NewFamilyInstance(origin, symbol, StructuralType.NonStructural);
                        else instance = project.Create.NewFamilyInstance(origin, symbol, level, StructuralType.NonStructural);
                        instanceId = ElementIdCompat.ToInt64(instance.Id);

                        if (args.DeleteSources && verified)
                        {
                            var removed = project.Delete(sources.Select(s => s.Id).ToList());
                            deleted = removed.Count;
                        }
                        else if (args.DeleteSources)
                        {
                            warnings.Add("Sources were not deleted because verification did not pass.");
                        }
                        transaction.Commit();
                    }
                    catch (Exception exception)
                    {
                        if (transaction.GetStatus() == TransactionStatus.Started) transaction.RollBack();
                        warnings.Add($"The family was loaded but placing the instance failed: {exception.Message}");
                        instanceId = null;
                        deleted = 0;
                    }
                }
            }
            else if (args.DeleteSources)
            {
                warnings.Add("deleteSources was ignored because placeInstance is false.");
            }

            var data = new
            {
                dryRun = false,
                familyId = ElementIdCompat.ToInt64(family.Id),
                familyName = family.Name,
                typeId = symbolId,
                instanceId,
                savedPath = savePath,
                copiedSolidCount = copied,
                sourceSolidCount = plan.Count,
                verified,
                comparison = new
                {
                    source = new { volumeM3 = sourceVolume * RevitGeometryHelper.CubicFeetToCubicMeters, boundingBoxMm = BoxMm(sourceBounds.Min - origin, sourceBounds.Max - origin) },
                    target = new { volumeM3 = targetVolume * RevitGeometryHelper.CubicFeetToCubicMeters, boundingBoxMm = targetBounds == null ? null : BoxMm(targetBounds.Value.Min, targetBounds.Value.Max) },
                    volumeDeltaPercent,
                    boundingBoxMaxDeltaMm = boxDeltaMm
                },
                transform = new { translationMm = new { x = -origin.X * Mm, y = -origin.Y * Mm, z = -origin.Z * Mm }, originMm = new { x = origin.X * Mm, y = origin.Y * Mm, z = origin.Z * Mm } },
                sourcesDeleted = deleted
            };
            return RevitInspectionTools.Success(Id, $"Created family '{family.Name}' from {copied} solid(s){(instanceId.HasValue ? " and placed an instance" : string.Empty)}.", data, warnings);
        }
        finally
        {
            try { familyDocument.Close(false); } catch (Exception) { /* the background family document is only a scratch copy */ }
        }
    }

    private static int BuildFamily(Document project, Document familyDocument, List<SolidPlan> plan, Transform toFamily, List<Material> materials, List<(Face Face, int SolidIndex)> sourceFaces, List<string> warnings)
    {
        var copied = 0;
        using var transaction = new Transaction(familyDocument, "Modularis MCP - Build family from instances");
        transaction.Start();

        var materialMap = new Dictionary<string, ElementId>(StringComparer.OrdinalIgnoreCase);
        var missing = new List<Material>();
        foreach (var material in materials)
        {
            var found = FamilyToolSupport.Collect<Material>(familyDocument).FirstOrDefault(m => string.Equals(m.Name, material.Name, StringComparison.OrdinalIgnoreCase));
            if (found != null) materialMap[material.Name] = found.Id; else missing.Add(material);
        }
        // CopyElements between a project and a family document raises a non-ignorable Revit error
        // ("Can't copy between Family and Project"), so materials are recreated with their basic look.
        foreach (var material in missing)
        {
            try
            {
                var id = Material.Create(familyDocument, material.Name);
                if (familyDocument.GetElement(id) is Material created)
                {
                    try { created.Color = material.Color; } catch (Exception) { /* optional */ }
                    try { created.Transparency = material.Transparency; } catch (Exception) { /* optional */ }
                    try { created.Shininess = material.Shininess; } catch (Exception) { /* optional */ }
                    try { created.Smoothness = material.Smoothness; } catch (Exception) { /* optional */ }
                }
                materialMap[material.Name] = id;
            }
            catch (Exception exception)
            {
                warnings.Add($"Material '{material.Name}' could not be created in the family: {exception.Message}");
            }
        }
        if (missing.Count > 0) warnings.Add("Materials were recreated in the family with name, color, transparency and gloss only; render appearance assets were not copied.");

        foreach (var item in plan)
        {
            try
            {
                var moved = SolidUtils.CreateTransformed(item.Solid, toFamily);
                var form = FreeFormElement.Create(familyDocument, moved);
                if (form == null) continue;
                copied++;
                if (item.FromSourceFaces)
                {
                    if (item.MaterialId != null && project.GetElement(item.MaterialId) is Material baseMaterial && materialMap.TryGetValue(baseMaterial.Name, out var baseTarget))
                        form.get_Parameter(BuiltInParameter.MATERIAL_ID_PARAM)?.Set(baseTarget);
                    PaintFromSource(project, familyDocument, form, sourceFaces, toFamily, materialMap, item.MaterialId, warnings);
                    continue;
                }
                ElementId? formMaterial = null;
                if (item.MaterialId != null && project.GetElement(item.MaterialId) is Material material && materialMap.TryGetValue(material.Name, out var targetId))
                {
                    form.get_Parameter(BuiltInParameter.MATERIAL_ID_PARAM)?.Set(targetId);
                    formMaterial = item.MaterialId;
                }
                PaintFaces(project, familyDocument, form, item.Solid, toFamily, formMaterial, materialMap, warnings);
            }
            catch (Exception exception)
            {
                warnings.Add($"Solid of element {ElementIdCompat.ToInt64(item.Source.Id)} was not copied: {exception.Message}");
            }
        }
        transaction.Commit();
        return copied;
    }

    // Pieces that are poured together become one solid: the faces between them disappear, so no material
    // (formwork) is counted on the joints. Pieces that cannot be unioned stay separate.
    private static List<Solid> MergeTouching(List<Solid> solids, List<string> warnings)
    {
        var groups = new List<Solid>(solids);
        var reasons = new List<string>();
        for (var pass = 0; pass < 6; pass++)
        {
            var changed = false;
            for (var a = 0; a < groups.Count && !changed; a++)
            {
                for (var b = a + 1; b < groups.Count && !changed; b++)
                {
                    try
                    {
                        var union = BooleanOperationsUtils.ExecuteBooleanOperation(groups[a], groups[b], BooleanOperationsType.Union);
                        if (union == null || union.Volume <= 1e-9) { reasons.Add($"{a}+{b}: empty result"); continue; }
                        var lumps = SolidUtils.SplitVolumes(union).Count;
                        if (lumps != 1) { reasons.Add($"{a}+{b}: result has {lumps} separate lumps (the pieces do not share volume or an area)"); continue; }
                        groups[a] = union;
                        groups.RemoveAt(b);
                        changed = true;
                    }
                    catch (Exception exception) { reasons.Add($"{a}+{b}: {exception.GetType().Name}: {exception.Message}"); }
                }
            }
            if (!changed) break;
        }
        if (groups.Count < solids.Count) warnings.Add($"{solids.Count} solids were united into {groups.Count}.");
        if (groups.Count > 1) warnings.Add("Not united: " + string.Join(" | ", reasons.Distinct().Take(12)));
        return groups;
    }

    private static XYZ SamplePoint(Face face)
    {
        var mesh = face.Triangulate();
        XYZ? best = null;
        var bestArea = -1.0;
        for (var i = 0; i < mesh.NumTriangles; i++)
        {
            var t = mesh.get_Triangle(i);
            var a = t.get_Vertex(0); var b = t.get_Vertex(1); var c = t.get_Vertex(2);
            var area = (b - a).CrossProduct(c - a).GetLength();
            if (area > bestArea) { bestArea = area; best = (a + b + c) / 3.0; }
        }
        if (best == null) throw new InvalidOperationException("The face has no mesh.");
        var projected = face.Project(best);
        return projected?.XYZPoint ?? best;
    }

    // Every face of the new solid takes the material of the source face it coincides with. Faces that coincide with
    // faces of two different source solids facing each other are joints and stay without material.
    private static void PaintFromSource(Document project, Document familyDocument, FreeFormElement form, List<(Face Face, int SolidIndex)> sourceFaces, Transform toFamily, Dictionary<string, ElementId> materialMap, ElementId? baseMaterialId, List<string> warnings)
    {
        familyDocument.Regenerate();
        var options = new Options { ComputeReferences = true, DetailLevel = ViewDetailLevel.Fine };
        var back = toFamily.Inverse;
        int total = 0, painted = 0, joints = 0, unmatched = 0;
        foreach (var geometry in form.get_Geometry(options))
        {
            if (geometry is not Solid solid || solid.Volume <= 0) continue;
            foreach (Face face in solid.Faces)
            {
                total++;
                XYZ point;
                try { point = back.OfPoint(SamplePoint(face)); } catch (Exception) { unmatched++; continue; }
                var hits = new List<(Face Face, int Solid, XYZ Normal)>();
                foreach (var (sourceFace, index) in sourceFaces)
                {
                    try
                    {
                        var hit = sourceFace.Project(point);
                        if (hit == null || hit.Distance > 1e-3) continue;
                        hits.Add((sourceFace, index, sourceFace.ComputeNormal(hit.UVPoint)));
                    }
                    catch (Exception) { /* face cannot be projected */ }
                }
                if (hits.Count == 0) { unmatched++; continue; }
                if (hits.Any(x => hits.Any(y => x.Solid != y.Solid && x.Normal.DotProduct(y.Normal) < -0.5))) { joints++; continue; }
                var id = hits[0].Face.MaterialElementId;
                if (id == null || id == ElementId.InvalidElementId) continue;
                if (baseMaterialId != null && ElementIdCompat.ToInt64(id) == ElementIdCompat.ToInt64(baseMaterialId)) continue; // already the form material
                if (project.GetElement(id) is not Material sourceMaterial || !materialMap.TryGetValue(sourceMaterial.Name, out var target)) continue;
                try { familyDocument.Paint(form.Id, face, target); painted++; }
                catch (Exception exception) { warnings.Add($"A face material could not be applied: {exception.Message}"); }
            }
        }
        warnings.Add($"Face materials: {painted} of {total} face(s) painted, {joints} joint face(s) left without material, {unmatched} face(s) not matched to a source face.");
    }

    private static XYZ FaceCentroid(Face face)
    {
        var mesh = face.Triangulate();
        var vertices = mesh.Vertices;
        if (vertices.Count == 0) return XYZ.Zero;
        double x = 0, y = 0, z = 0;
        foreach (var v in vertices) { x += v.X; y += v.Y; z += v.Z; }
        return new XYZ(x / vertices.Count, y / vertices.Count, z / vertices.Count);
    }

    private static void PaintFaces(Document project, Document familyDocument, FreeFormElement form, Solid source, Transform toFamily, ElementId? formMaterial, Dictionary<string, ElementId> materialMap, List<string> warnings)
    {
        var wanted = new List<(XYZ Centroid, double Area, ElementId Target)>();
        foreach (Face face in source.Faces)
        {
            var id = face.MaterialElementId;
            if (id == null || id == ElementId.InvalidElementId) continue;
            if (formMaterial != null && ElementIdCompat.ToInt64(id) == ElementIdCompat.ToInt64(formMaterial)) continue;
            if (project.GetElement(id) is not Material sourceMaterial || !materialMap.TryGetValue(sourceMaterial.Name, out var target)) continue;
            wanted.Add((toFamily.OfPoint(FaceCentroid(face)), face.Area, target));
        }
        if (wanted.Count == 0) return;

        familyDocument.Regenerate();
        var targets = new List<Face>();
        var options = new Options { ComputeReferences = true, DetailLevel = ViewDetailLevel.Fine };
        foreach (var geometry in form.get_Geometry(options))
            if (geometry is Solid solid && solid.Volume > 0)
                foreach (Face face in solid.Faces) targets.Add(face);

        var painted = 0;
        foreach (var item in wanted)
        {
            var match = targets
                .Where(f => Math.Abs(f.Area - item.Area) <= Math.Max(1e-6, item.Area * 0.01))
                .OrderBy(f => FaceCentroid(f).DistanceTo(item.Centroid))
                .FirstOrDefault();
            if (match == null || FaceCentroid(match).DistanceTo(item.Centroid) > 0.01) continue;
            try { familyDocument.Paint(form.Id, match, item.Target); painted++; }
            catch (Exception exception) { warnings.Add($"A face material could not be applied: {exception.Message}"); }
        }
        if (painted < wanted.Count) warnings.Add($"{wanted.Count - painted} of {wanted.Count} extra face material(s) were not applied on one solid.");
    }

    // The material the element's volume is made of (largest material volume), normally the concrete.
    private static ElementId? VolumeMaterial(IEnumerable<Element> elements)
    {
        var volumes = new Dictionary<long, (ElementId Id, double Volume)>();
        foreach (var element in elements)
        {
            try
            {
                foreach (var id in element.GetMaterialIds(false))
                {
                    var key = ElementIdCompat.ToInt64(id);
                    volumes[key] = (id, (volumes.TryGetValue(key, out var v) ? v.Volume : 0) + element.GetMaterialVolume(id));
                }
            }
            catch (Exception) { /* element has no material quantities */ }
        }
        return volumes.Count == 0 ? null : volumes.Values.OrderByDescending(v => v.Volume).First().Id;
    }

    private static ElementId? PickMaterial(Solid solid, bool uniformOnly)
    {
        var areas = new Dictionary<long, double>();
        foreach (Face face in solid.Faces)
        {
            var id = face.MaterialElementId;
            if (id == null || id == ElementId.InvalidElementId) continue;
            var key = ElementIdCompat.ToInt64(id);
            areas[key] = (areas.TryGetValue(key, out var area) ? area : 0) + face.Area;
        }
        if (areas.Count == 0) return null;
        if (uniformOnly && areas.Count > 1) return null;
        return ElementIdCompat.FromInt64(areas.OrderByDescending(pair => pair.Value).First().Key);
    }

    private static Level? ResolveLevel(Document project, Element element)
    {
        if (element.LevelId != null && element.LevelId != ElementId.InvalidElementId && project.GetElement(element.LevelId) is Level level) return level;
        var parameter = element.get_Parameter(BuiltInParameter.FAMILY_LEVEL_PARAM);
        if (parameter != null && parameter.StorageType == StorageType.ElementId && project.GetElement(parameter.AsElementId()) is Level byParameter) return byParameter;
        return null;
    }

    private static object BoxMm(XYZ min, XYZ max) => new
    {
        min = new[] { Math.Round(min.X * Mm, 1), Math.Round(min.Y * Mm, 1), Math.Round(min.Z * Mm, 1) },
        max = new[] { Math.Round(max.X * Mm, 1), Math.Round(max.Y * Mm, 1), Math.Round(max.Z * Mm, 1) }
    };

    private sealed class SolidPlan
    {
        public Element Source { get; set; } = null!;
        public Solid Solid { get; set; } = null!;
        public ElementId? MaterialId { get; set; }
        public bool FromSourceFaces { get; set; }
    }

    private sealed class LoadOptions : IFamilyLoadOptions
    {
        private readonly bool _overwrite;
        public LoadOptions(bool overwrite) { _overwrite = overwrite; }

        public bool OnFamilyFound(bool familyInUse, out bool overwriteParameterValues)
        {
            overwriteParameterValues = true;
            return _overwrite;
        }

        public bool OnSharedFamilyFound(Family sharedFamily, bool familyInUse, out FamilySource source, out bool overwriteParameterValues)
        {
            source = FamilySource.Family;
            overwriteParameterValues = true;
            return _overwrite;
        }
    }
}
