using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

/// <summary>Reads that can run on a .rvt file opened in the background as well as on the active project.</summary>
internal static class ModelExtract
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = false };

    public static double Mm(double feet) => Math.Round(UnitCompat.FromInternalLengthToMillimeters(feet), 1);
    public static double[] P(XYZ p) => new[] { Mm(p.X), Mm(p.Y), Mm(p.Z) };
    public static double M2(double sqFt) => Math.Round(sqFt * 0.09290304, 3);
    public static double M3(double cuFt) => Math.Round(cuFt * 0.028316846592, 4);

    public static readonly string[] DefaultGeometryCategories = { "Walls", "Floors", "Ceilings", "Roofs", "Rooms", "Structural Columns", "Columns", "Structural Framing" };

    public static ElementId LevelOf(Element e)
    {
        var id = e.LevelId;
        if (id != null && id != ElementId.InvalidElementId) return id;
        foreach (var bip in new[] { BuiltInParameter.INSTANCE_REFERENCE_LEVEL_PARAM, BuiltInParameter.FAMILY_LEVEL_PARAM, BuiltInParameter.SCHEDULE_LEVEL_PARAM, BuiltInParameter.WALL_BASE_CONSTRAINT })
        {
            var p = e.get_Parameter(bip);
            if (p != null && p.StorageType == StorageType.ElementId && p.AsElementId() != ElementId.InvalidElementId) return p.AsElementId();
        }
        return ElementId.InvalidElementId;
    }

    public static List<Element> Elements(Document document, IList<string>? categories, string? levelName, int max)
    {
        FilteredElementCollector collector = new FilteredElementCollector(document);
        if (categories != null && categories.Count > 0)
        {
            var cats = categories.Select(c => ToolUtil.Category(c)).Distinct().ToList();
            collector = collector.WherePasses(new ElementMulticategoryFilter(cats));
        }
        IEnumerable<Element> elements = collector.WhereElementIsNotElementType();
        if (categories == null || categories.Count == 0)
            elements = elements.Where(e => e.Category != null && e.Category.CategoryType == CategoryType.Model
                && (int)ToolUtil.L(e.Category.Id) != (int)BuiltInCategory.OST_Levels && (int)ToolUtil.L(e.Category.Id) != (int)BuiltInCategory.OST_Grids);
        if (!string.IsNullOrWhiteSpace(levelName))
        {
            var level = ToolUtil.ResolveLevel(document, null, levelName);
            elements = elements.Where(e => LevelOf(e) == level.Id);
        }
        return elements.Take(Math.Max(1, max)).ToList();
    }

    public static Dictionary<string, object?> Base(Document document, Element e, bool bbox)
    {
        var type = document.GetElement(e.GetTypeId()) as ElementType;
        var levelId = LevelOf(e);
        var row = new Dictionary<string, object?>
        {
            ["id"] = ToolUtil.L(e.Id), ["uniqueId"] = e.UniqueId, ["category"] = e.Category?.Name,
            ["family"] = (e as FamilyInstance)?.Symbol?.FamilyName ?? type?.FamilyName, ["type"] = type?.Name,
            ["level"] = levelId == ElementId.InvalidElementId ? null : document.GetElement(levelId)?.Name
        };
        if (bbox)
        {
            var box = e.get_BoundingBox(null);
            if (box != null) { row["bboxMin"] = P(box.Min); row["bboxMax"] = P(box.Max); }
        }
        return row;
    }

    public static List<Dictionary<string, object?>> Data(Document document, ExtractModelDataArguments a)
    {
        var rows = new List<Dictionary<string, object?>>();
        foreach (var e in Elements(document, a.Categories, a.LevelName, Math.Clamp(a.MaxItems, 1, 500000)))
        {
            var row = Base(document, e, a.IncludeBoundingBox);
            if (a.Parameters != null && a.Parameters.Count > 0)
            {
                var type = document.GetElement(e.GetTypeId());
                var values = new Dictionary<string, string?>();
                foreach (var name in a.Parameters)
                {
                    var p = e.LookupParameter(name) ?? type?.LookupParameter(name);
                    values[name] = p == null ? null : SheetOps.Text(p);
                }
                row["parameters"] = values;
            }
            rows.Add(row);
        }
        return rows;
    }

    public static object LevelsAndGrids(Document document)
    {
        var levels = new FilteredElementCollector(document).OfClass(typeof(Level)).Cast<Level>().OrderBy(l => l.Elevation)
            .Select(l => new { id = ToolUtil.L(l.Id), name = l.Name, elevationMm = Mm(l.Elevation), projectElevationMm = Mm(l.ProjectElevation) }).ToList();
        var grids = new List<object>();
        foreach (var g in new FilteredElementCollector(document).OfClass(typeof(Grid)).Cast<Grid>().OrderBy(g => g.Name, StringComparer.OrdinalIgnoreCase))
        {
            var c = g.Curve;
            if (c is Line line) grids.Add(new { id = ToolUtil.L(g.Id), name = g.Name, kind = "line", start = P(line.GetEndPoint(0)), end = P(line.GetEndPoint(1)) });
            else if (c is Arc arc) grids.Add(new { id = ToolUtil.L(g.Id), name = g.Name, kind = "arc", start = P(arc.GetEndPoint(0)), end = P(arc.GetEndPoint(1)), center = P(arc.Center), radiusMm = Mm(arc.Radius) });
            else grids.Add(new { id = ToolUtil.L(g.Id), name = g.Name, kind = c?.GetType().Name ?? "unknown" });
        }
        object? baseP = null, survey = null;
        foreach (var bp in new FilteredElementCollector(document).OfClass(typeof(BasePoint)).Cast<BasePoint>())
        {
            if (bp.IsShared) survey = new { positionMm = P(bp.Position), sharedPositionMm = P(bp.SharedPosition) };
            else baseP = new { positionMm = P(bp.Position), sharedPositionMm = P(bp.SharedPosition) };
        }
        object? location = null;
        try
        {
            var pos = document.ActiveProjectLocation.GetProjectPosition(XYZ.Zero);
            location = new
            {
                name = document.ActiveProjectLocation.Name, eastWestMm = Mm(pos.EastWest), northSouthMm = Mm(pos.NorthSouth), elevationMm = Mm(pos.Elevation),
                trueNorthAngleDegrees = Math.Round(pos.Angle * 180.0 / Math.PI, 6)
            };
        }
        catch { /* the project has no usable location */ }
        string? lengthUnit = null;
        try { lengthUnit = document.GetUnits().GetFormatOptions(SpecTypeId.Length).GetUnitTypeId().TypeId; } catch { }
        return new
        {
            model = document.Title, units = "mm", coordinateNote = "All coordinates are project internal coordinates in millimetres. Use sharedPositionMm and projectLocation to convert to shared coordinates.",
            projectLengthUnit = lengthUnit, levels, grids, projectBasePoint = baseP, surveyPoint = survey, projectLocation = location
        };
    }

    public static List<Dictionary<string, object?>> Geometry(Document document, ExtractGeometrySummaryArguments a)
    {
        var categories = a.Categories != null && a.Categories.Count > 0 ? a.Categories : DefaultGeometryCategories.ToList();
        var cats = new List<string>();
        foreach (var c in categories) { try { ToolUtil.Category(c); cats.Add(c); } catch (ToolException) { if (a.Categories != null && a.Categories.Count > 0) throw; } }
        var rows = new List<Dictionary<string, object?>>();
        foreach (var e in Elements(document, cats, a.LevelName, Math.Clamp(a.MaxItems, 1, 200000)))
        {
            var row = Base(document, e, true);
            try
            {
                if (e.Location is LocationCurve lc && lc.Curve != null)
                {
                    row["shape"] = "curve";
                    row["start"] = P(lc.Curve.GetEndPoint(0)); row["end"] = P(lc.Curve.GetEndPoint(1));
                    row["lengthMm"] = Mm(lc.Curve.Length);
                    if (lc.Curve is Arc arc) { row["center"] = P(arc.Center); row["radiusMm"] = Mm(arc.Radius); }
                    if (e is Wall wall)
                    {
                        row["widthMm"] = Mm(wall.Width);
                        var h = wall.get_Parameter(BuiltInParameter.WALL_USER_HEIGHT_PARAM);
                        if (h != null && h.HasValue) row["heightMm"] = Mm(h.AsDouble());
                    }
                }
                else if (e.Location is LocationPoint lp)
                {
                    row["shape"] = "point"; row["point"] = P(lp.Point); row["rotationDegrees"] = Math.Round(lp.Rotation * 180.0 / Math.PI, 3);
                    if (e is FamilyInstance fi) { row["mirrored"] = fi.Mirrored; row["hand"] = fi.HandFlipped; row["facing"] = fi.FacingFlipped; }
                }
                var footprint = Footprint(document, e);
                if (footprint != null) { row["shape"] = "polygon"; row["footprint"] = footprint; }
                var thickness = e.get_Parameter(BuiltInParameter.FLOOR_ATTR_THICKNESS_PARAM);
                if (thickness != null && thickness.HasValue && thickness.StorageType == StorageType.Double) row["thicknessMm"] = Mm(thickness.AsDouble());
                var area = e.get_Parameter(BuiltInParameter.HOST_AREA_COMPUTED);
                if (area != null && area.HasValue) row["areaM2"] = M2(area.AsDouble());
                var volume = e.get_Parameter(BuiltInParameter.HOST_VOLUME_COMPUTED);
                if (volume != null && volume.HasValue) row["volumeM3"] = M3(volume.AsDouble());
                if (e is Autodesk.Revit.DB.Architecture.Room room) { row["number"] = room.Number; row["name"] = room.Name; row["areaM2"] = M2(room.Area); }
            }
            catch (Exception ex) { row["geometryError"] = ex.Message; }
            rows.Add(row);
        }
        return rows;
    }

    private static List<double[]>? Footprint(Document document, Element e)
    {
        IEnumerable<Curve>? loop = null;
        if (e is Autodesk.Revit.DB.Architecture.Room room)
        {
            var segments = room.GetBoundarySegments(new SpatialElementBoundaryOptions());
            if (segments != null && segments.Count > 0) loop = segments.OrderByDescending(s => s.Sum(x => x.GetCurve().Length)).First().Select(s => s.GetCurve());
        }
        else if (e is Floor || e is Ceiling || e is RoofBase)
        {
            var refs = HostObjectUtils.GetTopFaces((HostObject)e);
            if (refs.Count > 0 && e.GetGeometryObjectFromReference(refs[0]) is Face face)
            {
                var loops = face.GetEdgesAsCurveLoops();
                if (loops.Count > 0) loop = loops.OrderByDescending(l => l.GetExactLength()).First();
            }
        }
        if (loop == null) return null;
        var points = new List<double[]>();
        foreach (var curve in loop)
        {
            var pts = curve is Line ? new List<XYZ> { curve.GetEndPoint(0) } : curve.Tessellate().Take(curve.Tessellate().Count - 1).ToList();
            foreach (var p in pts) points.Add(P(p));
            if (points.Count > 2000) break;
        }
        return points;
    }

    // ---- file output ----
    public static (string path, long bytes) Write(string path, object header, List<Dictionary<string, object?>> rows)
    {
        var full = Path.GetFullPath(path);
        if (!Path.IsPathRooted(path)) throw new ToolException("INVALID_ARGUMENT", "outputPath must be an absolute path.");
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        if (string.Equals(Path.GetExtension(full), ".csv", StringComparison.OrdinalIgnoreCase)) WriteCsv(full, rows);
        else
        {
            using var stream = File.Create(full);
            using var writer = new Utf8JsonWriter(stream);
            writer.WriteStartObject();
            writer.WritePropertyName("info"); JsonSerializer.Serialize(writer, header, Json);
            writer.WritePropertyName("count"); writer.WriteNumberValue(rows.Count);
            writer.WritePropertyName("items");
            writer.WriteStartArray();
            foreach (var row in rows) JsonSerializer.Serialize(writer, row, Json);
            writer.WriteEndArray();
            writer.WriteEndObject();
        }
        return (full, new FileInfo(full).Length);
    }

    public static void WriteObject(string path, object value)
    {
        var full = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, JsonSerializer.Serialize(value, Json), new UTF8Encoding(false));
    }

    private static void Flatten(string prefix, object? value, IDictionary<string, string> into)
    {
        switch (value)
        {
            case null: into[prefix] = ""; break;
            case IDictionary dict: foreach (DictionaryEntry kv in dict) Flatten(prefix + "." + kv.Key, kv.Value, into); break;
            case double[] arr: into[prefix] = string.Join(";", arr.Select(x => x.ToString("0.###", CultureInfo.InvariantCulture))); break;
            case double d: into[prefix] = d.ToString("0.###", CultureInfo.InvariantCulture); break;
            case IEnumerable list when value is not string: into[prefix] = JsonSerializer.Serialize(list, Json); break;
            default: into[prefix] = Convert.ToString(value, CultureInfo.InvariantCulture) ?? ""; break;
        }
    }

    private static void WriteCsv(string path, List<Dictionary<string, object?>> rows)
    {
        var flat = rows.Select(r => { var d = new Dictionary<string, string>(); foreach (var kv in r) Flatten(kv.Key, kv.Value, d); return d; }).ToList();
        var headers = new List<string>(); var seen = new HashSet<string>();
        foreach (var d in flat) foreach (var k in d.Keys) if (seen.Add(k)) headers.Add(k);
        static string Q(string s) => s.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
        using var w = new StreamWriter(path, false, new UTF8Encoding(true));
        w.WriteLine(string.Join(",", headers.Select(Q)));
        foreach (var d in flat) w.WriteLine(string.Join(",", headers.Select(h => Q(d.TryGetValue(h, out var v) ? v : ""))));
    }
}

/// <summary>Base of read tools that take an optional .rvt path and work without an open project.</summary>
public abstract class ModelSourceToolBase<TArgs> : IMcpRevitTool where TArgs : ModelSourceArguments, new()
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public abstract string Id { get; }
    public abstract string Description { get; }
    protected abstract object Run(Document document, TArgs args, out string summary);

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        TArgs args;
        try { args = JsonSerializer.Deserialize<TArgs>(request.ArgumentsJson, JsonOptions) ?? new TArgs(); }
        catch (JsonException exception) { return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", exception.Message); }
        try
        {
            using var model = string.IsNullOrWhiteSpace(args.Path)
                ? BackgroundModel.Active(application, Id)
                : BackgroundModel.Open(application, args.Path!, args.Worksets, args.OpenWorksets, false);
            var data = Run(model.Document, args, out var summary);
            return RevitInspectionTools.Success(Id, summary, data);
        }
        catch (ToolException exception) { return BridgeResponse.Failure(Id, exception.Code, exception.Message); }
        catch (Exception exception) { return BridgeResponse.Failure(Id, "OPERATION_FAILED", exception.Message); }
    }
}

public sealed class ExtractModelDataTool : ModelSourceToolBase<ExtractModelDataArguments>
{
    public override string Id => McpProtocol.ExtractModelDataToolId;
    public override string Description => McpProtocol.ExtractModelDataDescription;

    protected override object Run(Document document, ExtractModelDataArguments a, out string summary)
    {
        var rows = ModelExtract.Data(document, a);
        var header = new { model = document.Title, units = "mm", categories = a.Categories, level = a.LevelName };
        summary = $"{rows.Count} elements.";
        if (string.IsNullOrWhiteSpace(a.OutputPath))
        {
            var limit = Math.Min(rows.Count, 500);
            return new { model = document.Title, count = rows.Count, returned = limit, truncated = rows.Count > limit, items = rows.Take(limit).ToList(), note = rows.Count > limit ? "Set outputPath to get all rows in a file." : null };
        }
        var (path, bytes) = ModelExtract.Write(a.OutputPath!, header, rows);
        summary = $"{rows.Count} elements written to {path}.";
        return new { model = document.Title, count = rows.Count, file = path, bytes, preview = rows.Take(Math.Clamp(a.InlineRows, 0, 100)).ToList() };
    }
}

public sealed class ExtractLevelsAndGridsTool : ModelSourceToolBase<ExtractLevelsAndGridsArguments>
{
    public override string Id => McpProtocol.ExtractLevelsAndGridsToolId;
    public override string Description => McpProtocol.ExtractLevelsAndGridsDescription;

    protected override object Run(Document document, ExtractLevelsAndGridsArguments a, out string summary)
    {
        var data = ModelExtract.LevelsAndGrids(document);
        summary = "Levels, grids and coordinates read.";
        if (!string.IsNullOrWhiteSpace(a.OutputPath))
        {
            if (!Path.IsPathRooted(a.OutputPath)) throw new ToolException("INVALID_ARGUMENT", "outputPath must be an absolute path.");
            ModelExtract.WriteObject(a.OutputPath!, data);
            summary = $"Levels and grids written to {a.OutputPath}.";
        }
        return data;
    }
}

public sealed class ExtractGeometrySummaryTool : ModelSourceToolBase<ExtractGeometrySummaryArguments>
{
    public override string Id => McpProtocol.ExtractGeometrySummaryToolId;
    public override string Description => McpProtocol.ExtractGeometrySummaryDescription;

    protected override object Run(Document document, ExtractGeometrySummaryArguments a, out string summary)
    {
        var rows = ModelExtract.Geometry(document, a);
        var header = new { model = document.Title, units = "mm", coordinates = "project internal", categories = a.Categories, level = a.LevelName };
        summary = $"{rows.Count} elements.";
        if (string.IsNullOrWhiteSpace(a.OutputPath))
        {
            var limit = Math.Min(rows.Count, 200);
            return new { model = document.Title, count = rows.Count, returned = limit, truncated = rows.Count > limit, items = rows.Take(limit).ToList(), note = rows.Count > limit ? "Set outputPath to get all rows in a file." : null };
        }
        var (path, bytes) = ModelExtract.Write(a.OutputPath!, header, rows);
        summary = $"{rows.Count} elements written to {path}.";
        return new { model = document.Title, count = rows.Count, file = path, bytes, preview = rows.Take(Math.Clamp(a.InlineRows, 0, 100)).ToList() };
    }
}
