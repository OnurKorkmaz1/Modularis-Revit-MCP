using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Modularis.Revit.Mcp.Tools;

internal sealed class CadPolyline
{
    public int Index { get; init; }
    public string Layer { get; init; } = "";
    public List<XYZ> Points { get; init; } = new();
    public double Length { get; init; }
}

internal static class CadSupport
{
    public static ImportInstance Resolve(Document document, long? elementId)
    {
        if (elementId.HasValue)
            return document.GetElement(ToolUtil.Eid(elementId.Value)) as ImportInstance ?? throw new ToolException("ELEMENT_NOT_FOUND", "The element is not an imported or linked CAD file.");
        var all = new FilteredElementCollector(document).OfClass(typeof(ImportInstance)).Cast<ImportInstance>().ToList();
        if (all.Count == 0) throw new ToolException("NOT_FOUND", "The project has no CAD file. Link one with link_cad first.");
        if (all.Count > 1) throw new ToolException("INVALID_ARGUMENT", "The project has several CAD files. Give cadElementId (see audit_cad_imports).");
        return all[0];
    }

    /// <summary>All polylines and curves of the CAD in project coordinates. Index counts every curve object in encounter order, before any layer filter.</summary>
    public static List<CadPolyline> Polylines(Document document, ImportInstance import, string? layer)
    {
        var result = new List<CadPolyline>();
        var options = new Options { DetailLevel = ViewDetailLevel.Fine, ComputeReferences = false };
        var geometry = import.get_Geometry(options);
        if (geometry == null) return result;
        var index = 0;
        void Add(GeometryObject obj, IList<XYZ> points)
        {
            var name = (document.GetElement(obj.GraphicsStyleId) as GraphicsStyle)?.GraphicsStyleCategory?.Name ?? "";
            var i = index++;
            if (!string.IsNullOrWhiteSpace(layer) && !string.Equals(name, layer, StringComparison.OrdinalIgnoreCase)) return;
            var list = points.ToList();
            double length = 0;
            for (var k = 0; k < list.Count - 1; k++) length += list[k].DistanceTo(list[k + 1]);
            result.Add(new CadPolyline { Index = i, Layer = name, Points = list, Length = length });
        }
        void Walk(GeometryElement element)
        {
            foreach (var obj in element)
            {
                if (obj is GeometryInstance gi) Walk(gi.GetInstanceGeometry());
                else if (obj is PolyLine pl) Add(pl, pl.GetCoordinates());
                else if (obj is Curve c && c.IsBound) Add(c, c is Line ? new List<XYZ> { c.GetEndPoint(0), c.GetEndPoint(1) } : c.Tessellate());
            }
        }
        Walk(geometry);
        return result;
    }

    public static CadPolyline Pick(List<CadPolyline> all, int? index)
    {
        if (all.Count == 0) throw new ToolException("NOT_FOUND", "The CAD has no polylines or curves (on that layer).");
        if (index.HasValue)
            return all.FirstOrDefault(p => p.Index == index.Value) ?? throw new ToolException("NOT_FOUND", $"There is no polyline with index {index}. Use get_cad_curves to list them.");
        if (all.Count > 1) throw new ToolException("INVALID_ARGUMENT", $"The CAD has {all.Count} polylines. Give polylineIndex (see get_cad_curves).");
        return all[0];
    }
}

public sealed class GetCadCurvesTool : DirectToolBase<GetCadCurvesArguments>
{
    public override string Id => McpProtocol.GetCadCurvesToolId;
    public override string Description => McpProtocol.GetCadCurvesDescription;

    protected override object Run(UIApplication application, Document document, GetCadCurvesArguments a, out string summary)
    {
        var import = CadSupport.Resolve(document, a.CadElementId);
        var all = CadSupport.Polylines(document, import, a.Layer);
        const double feetToM = 0.3048;
        var rows = new List<object>();
        foreach (var p in all)
        {
            var first = p.Points.First(); var last = p.Points.Last();
            var runs = a.FlatRunMinLengthM > 0 ? FlatRuns(p.Points, a.FlatRunMinLengthM / feetToM, a.FlatRunMaxGradePercent / 100.0, a.FlatRunMaxDeviationMm / 304.8) : null;
            rows.Add(new
            {
                index = p.Index, layer = p.Layer, pointCount = p.Points.Count, lengthM = Math.Round(p.Length * feetToM, 1),
                startM = new { x = Math.Round(first.X * feetToM, 1), y = Math.Round(first.Y * feetToM, 1), z = Math.Round(first.Z * feetToM, 2) },
                endM = new { x = Math.Round(last.X * feetToM, 1), y = Math.Round(last.Y * feetToM, 1), z = Math.Round(last.Z * feetToM, 2) },
                zRangeM = new { min = Math.Round(p.Points.Min(q => q.Z) * feetToM, 2), max = Math.Round(p.Points.Max(q => q.Z) * feetToM, 2) },
                flatRuns = runs
            });
        }
        var farthest = all.Count == 0 ? 0 : all.SelectMany(p => p.Points).Max(q => Math.Sqrt(q.X * q.X + q.Y * q.Y)) * feetToM;
        summary = $"{all.Count} polyline(s) in the CAD.";
        return new
        {
            cadElementId = ToolUtil.L(import.Id), isLinked = import.IsLinked, count = all.Count, polylines = rows,
            farthestFromOriginM = Math.Round(farthest, 0),
            note = farthest > 4800 ? "Part of the path lies more than about 4.8 km from the project origin. Revit loses precision there; consider moving the CAD or the project base point closer to the route." : null
        };
    }

    private static List<object> FlatRuns(List<XYZ> pts, double minLength, double maxGrade, double maxDeviation)
    {
        var n = pts.Count;
        var cum = new double[n];
        for (var i = 1; i < n; i++) cum[i] = cum[i - 1] + pts[i].DistanceTo(pts[i - 1]);
        var window = minLength;
        var stride = 20.0 / 0.3048;
        var runs = new List<(double From, double To, int I, int K)>();
        (double From, double To, int I, int K)? current = null;
        var i0 = 0;
        while (i0 < n - 1)
        {
            var k = i0;
            while (k < n - 1 && cum[k] - cum[i0] < window) k++;
            if (cum[k] - cum[i0] < window * 0.99) break;
            var rise = Math.Abs(pts[k].Z - pts[i0].Z);
            var run = Math.Sqrt(Math.Pow(pts[k].X - pts[i0].X, 2) + Math.Pow(pts[k].Y - pts[i0].Y, 2));
            var grade = run > 1e-9 ? rise / run : 9;
            double deviation = 0;
            var ax = pts[k].X - pts[i0].X; var ay = pts[k].Y - pts[i0].Y; var len2 = ax * ax + ay * ay;
            foreach (var m in new[] { i0 + (k - i0) / 4, (i0 + k) / 2, i0 + 3 * (k - i0) / 4 })
            {
                var t = len2 > 0 ? ((pts[m].X - pts[i0].X) * ax + (pts[m].Y - pts[i0].Y) * ay) / len2 : 0;
                var px = pts[i0].X + t * ax; var py = pts[i0].Y + t * ay;
                deviation = Math.Max(deviation, Math.Sqrt(Math.Pow(pts[m].X - px, 2) + Math.Pow(pts[m].Y - py, 2)));
            }
            if (grade <= maxGrade && deviation <= maxDeviation)
                current = current == null ? (cum[i0], cum[k], i0, k) : (current.Value.From, cum[k], current.Value.I, k);
            else if (current != null) { runs.Add(current.Value); current = null; }
            var target = cum[i0] + stride;
            while (i0 < n - 1 && cum[i0] < target) i0++;
        }
        if (current != null) runs.Add(current.Value);
        return runs.Select(r => (object)new
        {
            fromM = Math.Round(r.From * 0.3048, 0), toM = Math.Round(r.To * 0.3048, 0), lengthM = Math.Round((r.To - r.From) * 0.3048, 0),
            zM = Math.Round(pts[r.I].Z * 0.3048, 2),
            startXYM = new { x = Math.Round(pts[r.I].X * 0.3048, 0), y = Math.Round(pts[r.I].Y * 0.3048, 0) },
            endXYM = new { x = Math.Round(pts[r.K].X * 0.3048, 0), y = Math.Round(pts[r.K].Y * 0.3048, 0) }
        }).ToList();
    }
}

public sealed class PlaceAdaptiveAlongPathTool : WriteToolBase<PlaceAdaptiveAlongPathArguments>
{
    public override string Id => McpProtocol.PlaceAdaptiveAlongPathToolId;
    public override string Description => McpProtocol.PlaceAdaptiveAlongPathDescription;
    protected override string Summary => "Adaptive components placed along the path.";

    protected override object Apply(Document document, PlaceAdaptiveAlongPathArguments a)
    {
        if (a.RingLengthMm <= 0) throw new ToolException("INVALID_ARGUMENT", "ringLengthMm must be positive.");
        if (a.MaxInstances < 1 || a.MaxInstances > 20000) throw new ToolException("INVALID_ARGUMENT", "maxInstances must be between 1 and 20000.");
        ChainageSupport.CheckFormat(a.ChainageFormat);

        PathWalker path;
        if (a.Path != null || a.PathElementId.HasValue) path = PathWalker.Create(document, a.Path, a.PathElementId);
        else
        {
            var import = CadSupport.Resolve(document, a.CadElementId);
            var polyline = CadSupport.Pick(CadSupport.Polylines(document, import, a.CadLayer), a.PolylineIndex);
            path = PathWalker.FromPoints(document, polyline.Points);
        }

        FamilySymbol? symbol;
        if (a.SymbolId.HasValue) symbol = document.GetElement(ToolUtil.Eid(a.SymbolId.Value)) as FamilySymbol;
        else
        {
            if (string.IsNullOrWhiteSpace(a.FamilyName)) throw new ToolException("INVALID_ARGUMENT", "Give symbolId or familyName.");
            var candidates = new FilteredElementCollector(document).OfClass(typeof(FamilySymbol)).Cast<FamilySymbol>()
                .Where(s => string.Equals(s.FamilyName, a.FamilyName, StringComparison.OrdinalIgnoreCase)).ToList();
            symbol = string.IsNullOrWhiteSpace(a.TypeName)
                ? (candidates.Count == 1 ? candidates[0] : null)
                : candidates.FirstOrDefault(s => string.Equals(s.Name, a.TypeName, StringComparison.OrdinalIgnoreCase));
            if (symbol == null && candidates.Count > 1) throw new ToolException("INVALID_ARGUMENT", "The family has several types. Give typeName.");
        }
        if (symbol == null) throw new ToolException("NOT_FOUND", "Family type was not found. Load the adaptive family into the project first.");
        if (!AdaptiveComponentFamilyUtils.IsAdaptiveComponentFamily(symbol.Family)) throw new ToolException("INVALID_ARGUMENT", "The family is not an adaptive component family.");
        if (!symbol.IsActive) symbol.Activate();

        var familyPoints = AdaptiveComponentFamilyUtils.GetNumberOfAdaptivePoints(symbol.Family);
        var pointCount = a.PointCount ?? familyPoints;
        if (pointCount != familyPoints) throw new ToolException("INVALID_ARGUMENT", $"The family has {familyPoints} adaptive point(s) but pointCount is {pointCount}.");
        if (pointCount != 2 && pointCount != 3) throw new ToolException("INVALID_ARGUMENT", $"The family has {pointCount} adaptive points. Only 2 (ring start and end) or 3 (plus a roll point) are supported; use create_adaptive_instance for other layouts.");

        var ring = ToolUtil.Mm(a.RingLengthMm);
        var from = Math.Max(0, UnitCompat.FromMillimetersToInternalLength(a.FromM * 1000.0));
        var to = Math.Min(path.Length, a.ToM.HasValue ? UnitCompat.FromMillimetersToInternalLength(a.ToM.Value * 1000.0) : path.Length);
        if (to - from < ring - 1e-9) throw new ToolException("INVALID_ARGUMENT", "The section is shorter than one ring.");
        var excluded = new List<(double From, double To, string? Name)>();
        foreach (var r in a.ExcludeRanges ?? new List<ChainageRangeArguments>())
        {
            if (r.ToM < r.FromM) throw new ToolException("INVALID_ARGUMENT", "An excluded range ends before it starts.");
            excluded.Add((UnitCompat.FromMillimetersToInternalLength(r.FromM * 1000.0), UnitCompat.FromMillimetersToInternalLength(r.ToM * 1000.0), r.Name));
        }
        var total = (int)Math.Floor((to - from) / ring + 1e-9);
        var planned = 0;
        for (var i = 0; i < total; i++)
        {
            var s0 = from + i * ring; var s1 = s0 + ring;
            if (!excluded.Any(r => s0 < r.To - 1e-9 && s1 > r.From + 1e-9)) planned++;
        }
        if (planned == 0) throw new ToolException("INVALID_ARGUMENT", "No ring fits outside the excluded ranges.");
        if (planned > a.MaxInstances) throw new ToolException("INVALID_ARGUMENT", $"This would place {planned} adaptive components; the limit is {a.MaxInstances}. Build the path in sections with fromM and toM, or raise maxInstances.");

        var ids = new List<long>();
        var skipped = new Dictionary<string, int>();
        string? firstChainage = null, lastChainage = null;
        var ringNumber = a.FirstRingNumber - 1;
        var lift = ToolUtil.Mm(a.UpPointOffsetMm);
        for (var i = 0; i < total; i++)
        {
            var s0 = from + i * ring; var s1 = s0 + ring;
            ringNumber++;
            var hit = excluded.FirstOrDefault(r => s0 < r.To - 1e-9 && s1 > r.From + 1e-9);
            if (hit.To > 0 || hit.From > 0 || hit.Name != null)
            {
                var key = hit.Name ?? $"{UnitCompat.FromInternalLengthToMillimeters(hit.From) / 1000.0:0.#}-{UnitCompat.FromInternalLengthToMillimeters(hit.To) / 1000.0:0.#} m";
                skipped[key] = skipped.TryGetValue(key, out var n) ? n + 1 : 1;
                continue;
            }
            var p0 = path.At(s0).Point; var p1 = path.At(s1).Point;
            var instance = AdaptiveComponentInstanceUtils.CreateAdaptiveComponentInstance(document, symbol);
            var refs = AdaptiveComponentInstanceUtils.GetInstancePlacementPointElementRefIds(instance).ToList();
            var targets = pointCount == 2 ? new List<XYZ> { p0, p1 } : new List<XYZ> { p0, p1, p0 + new XYZ(0, 0, lift) };
            for (var k = 0; k < refs.Count; k++)
                (document.GetElement(refs[k]) as ReferencePoint ?? throw new ToolException("OPERATION_FAILED", "A placement point could not be read.")).Position = targets[k];
            var metres = a.ChainageStartM + UnitCompat.FromInternalLengthToMillimeters(s0) / 1000.0;
            if (!string.IsNullOrWhiteSpace(a.ChainageParameter))
            {
                ChainageSupport.Write(ChainageSupport.Require(instance, a.ChainageParameter!), metres, a.ChainageFormat);
                firstChainage ??= ChainageSupport.Format(metres, a.ChainageFormat);
                lastChainage = ChainageSupport.Format(metres, a.ChainageFormat);
            }
            if (!string.IsNullOrWhiteSpace(a.RingNumberParameter))
            {
                var p = ChainageSupport.Require(instance, a.RingNumberParameter!);
                if (p.StorageType == StorageType.String) p.Set(ringNumber.ToString(CultureInfo.InvariantCulture));
                else if (p.StorageType == StorageType.Integer) p.Set(ringNumber);
                else if (p.StorageType == StorageType.Double) p.Set((double)ringNumber);
                else throw new ToolException("INVALID_ARGUMENT", "ringNumberParameter must be a text or number parameter.");
            }
            ids.Add(ToolUtil.L(instance.Id));
        }
        return new
        {
            placed = ids.Count, family = symbol.FamilyName, type = symbol.Name, pointCount,
            pathLengthM = Math.Round(UnitCompat.FromInternalLengthToMillimeters(path.Length) / 1000.0, 1),
            sectionM = new { from = Math.Round(UnitCompat.FromInternalLengthToMillimeters(from) / 1000.0, 1), to = Math.Round(UnitCompat.FromInternalLengthToMillimeters(to) / 1000.0, 1) },
            ringsSkipped = skipped.Select(kv => new { range = kv.Key, rings = kv.Value }).ToList(),
            firstChainage, lastChainage, elementIds = ids.Take(200).ToList(), idsTruncated = ids.Count > 200
        };
    }
}
