using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Context;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

/// <summary>Geometry based clash check between two groups of elements of the active model.</summary>
public sealed class FindClashesTool : DirectToolBase<FindClashesArguments>
{
    public override string Id => McpProtocol.FindClashesToolId;
    public override string Description => McpProtocol.FindClashesDescription;
    private const double CubicFeetToCm3 = 28316.846592;
    private const int VolumeBudget = 300;

    private static List<Element> Group(Document document, List<string>? categories, List<long>? ids, string label)
    {
        if (ids != null && ids.Count > 0) return ToolUtil.Elements(document, ids, 5000);
        if (categories == null || categories.Count == 0) throw new ToolException("INVALID_ARGUMENT", $"Give categories{label} or elementIds{label}.");
        var filter = new ElementMulticategoryFilter(categories.Select(ToolUtil.Category).ToList());
        return new FilteredElementCollector(document).WherePasses(filter).WhereElementIsNotElementType().ToList();
    }

    private static List<Solid> Solids(Element element)
    {
        var result = new List<Solid>();
        var options = new Options { DetailLevel = ViewDetailLevel.Fine, ComputeReferences = false };
        void Walk(GeometryElement geometry)
        {
            foreach (var obj in geometry)
            {
                if (obj is Solid s && s.Volume > 1e-9) result.Add(s);
                else if (obj is GeometryInstance gi) Walk(gi.GetInstanceGeometry());
            }
        }
        var root = element.get_Geometry(options);
        if (root != null) Walk(root);
        return result;
    }

    private static bool Related(Document document, Element a, Element b)
    {
        try { if (JoinGeometryUtils.AreElementsJoined(document, a, b)) return true; } catch (Exception) { }
        if (a is FamilyInstance fa && fa.Host != null && fa.Host.Id == b.Id) return true;
        if (b is FamilyInstance fb && fb.Host != null && fb.Host.Id == a.Id) return true;
        if (a is FamilyInstance sa && sa.SuperComponent != null && sa.SuperComponent.Id == b.Id) return true;
        if (b is FamilyInstance sb && sb.SuperComponent != null && sb.SuperComponent.Id == a.Id) return true;
        return false;
    }

    protected override object Run(UIApplication application, Document document, FindClashesArguments a, out string summary)
    {
        var groupA = Group(document, a.CategoriesA, a.ElementIdsA, "A");
        var sameSet = (a.CategoriesB == null || a.CategoriesB.Count == 0) && (a.ElementIdsB == null || a.ElementIdsB.Count == 0);
        var groupB = sameSet ? groupA : Group(document, a.CategoriesB, a.ElementIdsB, "B");
        var limit = Math.Max(1, Math.Min(a.Limit, 2000));
        var skipJoined = a.SkipJoined ?? true;
        var computeVolume = a.ComputeVolume ?? true;
        var minCm3 = Math.Max(0, a.MinVolumeCm3);
        var idsB = new HashSet<long>(groupB.Select(e => ToolUtil.L(e.Id)));
        var seen = new HashSet<(long, long)>();
        var clashes = new List<object>();
        int candidates = 0, found = 0, volumes = 0, skippedNoGeometry = 0;

        foreach (var elementA in groupA)
        {
            var box = elementA.get_BoundingBox(null);
            if (box == null) { skippedNoGeometry++; continue; }
            var outline = new Outline(box.Min, box.Max);
            var intersectsBox = new BoundingBoxIntersectsFilter(outline);
            IEnumerable<Element> near = sameSet
                ? groupA.Where(e => e.Id != elementA.Id && BoxHit(e, outline))
                : groupB.Where(e => e.Id != elementA.Id && BoxHit(e, outline));
            foreach (var elementB in near)
            {
                var ka = ToolUtil.L(elementA.Id); var kb = ToolUtil.L(elementB.Id);
                var key = ka < kb ? (ka, kb) : (kb, ka);
                if (!seen.Add(key)) continue;
                candidates++;
                if (skipJoined && Related(document, elementA, elementB)) continue;

                bool hit;
                try { hit = new FilteredElementCollector(document, new List<ElementId> { elementB.Id }).WherePasses(new ElementIntersectsElementFilter(elementA)).GetElementCount() > 0; }
                catch (Exception) { continue; }
                if (!hit) continue;

                double? volumeCm3 = null; object? centre = null;
                if (computeVolume && volumes < VolumeBudget)
                {
                    volumes++;
                    try
                    {
                        double total = 0; double cx = 0, cy = 0, cz = 0;
                        var solidsB = Solids(elementB);
                        foreach (var sa in Solids(elementA))
                            foreach (var sb in solidsB)
                            {
                                Solid? common = null;
                                try { common = BooleanOperationsUtils.ExecuteBooleanOperation(sa, sb, BooleanOperationsType.Intersect); } catch (Exception) { }
                                if (common == null || common.Volume <= 1e-9) continue;
                                var c = common.ComputeCentroid();
                                total += common.Volume; cx += c.X * common.Volume; cy += c.Y * common.Volume; cz += c.Z * common.Volume;
                            }
                        if (total > 0)
                        {
                            volumeCm3 = Math.Round(total * CubicFeetToCm3, 1);
                            centre = new { x = Math.Round(cx / total * 304.8, 0), y = Math.Round(cy / total * 304.8, 0), z = Math.Round(cz / total * 304.8, 0) };
                        }
                    }
                    catch (Exception) { }
                    if (volumeCm3.HasValue && volumeCm3.Value < minCm3) continue;
                }
                found++;
                if (clashes.Count < limit)
                    clashes.Add(new
                    {
                        a = new { elementId = ka, category = elementA.Category?.Name, name = elementA.Name },
                        b = new { elementId = kb, category = elementB.Category?.Name, name = elementB.Name },
                        volumeCm3, centreMm = centre
                    });
            }
        }
        summary = found == 0 ? "No clashes found." : $"{found} clash(es) found.";
        return new
        {
            clashCount = found, returned = clashes.Count, truncated = found > clashes.Count, groupA = groupA.Count, groupB = groupB.Count, pairsTested = candidates,
            skippedWithoutGeometry = skippedNoGeometry,
            volumeNote = computeVolume && found > VolumeBudget ? $"Volumes were computed for the first {VolumeBudget} candidate pairs only." : null,
            clashes
        };

        static bool BoxHit(Element e, Outline outline)
        {
            var b = e.get_BoundingBox(null);
            if (b == null) return false;
            return new Outline(b.Min, b.Max).Intersects(outline, 1e-6);
        }
    }
}

public sealed class CheckoutElementsTool : DirectToolBase<CheckoutElementsArguments>
{
    public override string Id => McpProtocol.CheckoutElementsToolId;
    public override string Description => McpProtocol.CheckoutElementsDescription;
    protected override object Run(UIApplication application, Document document, CheckoutElementsArguments a, out string summary)
    {
        LinkSupport.RequireWorkshared(document);
        if (a.ElementIds == null || a.ElementIds.Count == 0) throw new ToolException("INVALID_ARGUMENT", "elementIds must not be empty.");
        if (a.ElementIds.Count > 5000) throw new ToolException("INVALID_ARGUMENT", "At most 5000 elements per call.");
        var ids = a.ElementIds.Select(ToolUtil.Eid).ToList();
        var notAvailable = WorksharingUtils.CheckoutElements(document, ids);
        var failed = notAvailable.Select(id =>
        {
            var status = WorksharingUtils.GetCheckoutStatus(document, id, out var owner);
            return new { elementId = ToolUtil.L(id), status = status.ToString(), owner };
        }).ToList();
        var ok = ids.Count - failed.Count;
        summary = failed.Count == 0 ? $"Checked out {ok} element(s)." : $"Checked out {ok} of {ids.Count} element(s); {failed.Count} unavailable.";
        return new { requested = ids.Count, checkedOut = ok, unavailable = failed };
    }
}

/// <summary>Creates a local copy of a central model without opening it in the UI.</summary>
public sealed class CreateLocalCopyTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.CreateLocalCopyToolId;
    public string Description => McpProtocol.CreateLocalCopyDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        CreateLocalCopyArguments a;
        try { a = JsonSerializer.Deserialize<CreateLocalCopyArguments>(request.ArgumentsJson, JsonOptions) ?? new CreateLocalCopyArguments(); }
        catch (JsonException exception) { return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", exception.Message); }
        var central = (a.CentralPath ?? "").Trim().Trim('"');
        var local = (a.LocalPath ?? "").Trim().Trim('"');
        if (!Path.IsPathRooted(central) || !Path.IsPathRooted(local)) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "centralPath and localPath must be absolute paths.");
        if (!string.Equals(Path.GetExtension(local), ".rvt", StringComparison.OrdinalIgnoreCase)) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "localPath must end with .rvt.");
        if (!File.Exists(central)) return BridgeResponse.Failure(Id, "FILE_NOT_FOUND", $"The central file '{central}' was not found.");
        if (string.Equals(Path.GetFullPath(central), Path.GetFullPath(local), StringComparison.OrdinalIgnoreCase)) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "localPath must differ from centralPath.");
        try
        {
            var info = BasicFileInfo.Extract(central);
            if (!info.IsWorkshared || !info.IsCentral) return BridgeResponse.Failure(Id, "NOT_CENTRAL", "The file is not a central model.");
        }
        catch (Exception exception) { return BridgeResponse.Failure(Id, "FILE_UNREADABLE", "Revit could not read the file header: " + exception.Message); }
        if (File.Exists(local) && !a.Overwrite) return BridgeResponse.Failure(Id, "FILE_EXISTS", "The local file exists. Set overwrite to true to replace it.");
        try
        {
            var directory = Path.GetDirectoryName(local);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            WorksharingUtils.CreateNewLocal(ModelPathUtils.ConvertUserVisiblePathToModelPath(central), ModelPathUtils.ConvertUserVisiblePathToModelPath(local));
        }
        catch (Exception exception) { return BridgeResponse.Failure(Id, "OPERATION_FAILED", exception.Message); }
        return RevitInspectionTools.Success(Id, $"Created local copy '{Path.GetFileName(local)}'.", new { localPath = local, sizeMb = Math.Round(new FileInfo(local).Length / 1048576.0, 2) });
    }
}

/// <summary>Opens a model, optionally detached from central, with control over the worksets that are opened.</summary>
public sealed class OpenModelDetachedTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.OpenModelDetachedToolId;
    public string Description => McpProtocol.OpenModelDetachedDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        OpenModelDetachedArguments a;
        try { a = JsonSerializer.Deserialize<OpenModelDetachedArguments>(request.ArgumentsJson, JsonOptions) ?? new OpenModelDetachedArguments(); }
        catch (JsonException exception) { return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", exception.Message); }
        var path = (a.Path ?? "").Trim().Trim('"');
        if (!Path.IsPathRooted(path) || !string.Equals(Path.GetExtension(path), ".rvt", StringComparison.OrdinalIgnoreCase))
            return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "Give the absolute path of a .rvt file.");
        if (!File.Exists(path)) return BridgeResponse.Failure(Id, "FILE_NOT_FOUND", $"The file '{path}' was not found.");

        var options = new OpenOptions { Audit = a.Audit };
        var detach = (a.Worksets ?? "preserve").Trim().ToLowerInvariant();
        if (detach == "discard") options.DetachFromCentralOption = DetachFromCentralOption.DetachAndDiscardWorksets;
        else if (detach == "preserve") options.DetachFromCentralOption = DetachFromCentralOption.DetachAndPreserveWorksets;
        else return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "worksets must be preserve or discard.");

        var mode = (a.OpenWorksets ?? "all").Trim().ToLowerInvariant();
        WorksetConfigurationOption? option = mode switch
        {
            "all" => WorksetConfigurationOption.OpenAllWorksets,
            "none" => WorksetConfigurationOption.CloseAllWorksets,
            "last_viewed" => WorksetConfigurationOption.OpenLastViewed,
            _ => null
        };
        if (option == null) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "openWorksets must be all, none or last_viewed.");
        options.SetOpenWorksetsConfiguration(new WorksetConfiguration(option.Value));

        try
        {
            var info = BasicFileInfo.Extract(path);
            if (!info.IsWorkshared) options.DetachFromCentralOption = DetachFromCentralOption.DoNotDetach;
        }
        catch (Exception exception) { return BridgeResponse.Failure(Id, "FILE_UNREADABLE", "Revit could not read the file header: " + exception.Message); }

        try
        {
            var ui = application.OpenAndActivateDocument(ModelPathUtils.ConvertUserVisiblePathToModelPath(path), options, false);
            var document = ui?.Document;
            if (document == null) return BridgeResponse.Failure(Id, "OPEN_FAILED", "Revit did not open the document.");
            return RevitInspectionTools.Success(Id, $"Opened '{document.Title}' detached from central.", new
            {
                documentId = McpDocumentIdentity.Create(document), title = document.Title, path = document.PathName,
                isWorkshared = document.IsWorkshared, worksets = detach, openWorksets = mode
            });
        }
        catch (Exception exception) { return BridgeResponse.Failure(Id, "OPEN_FAILED", exception.Message); }
    }
}
