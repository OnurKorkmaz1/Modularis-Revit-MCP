using Autodesk.Revit.DB;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Modularis.Revit.Mcp.Tools;

/// <summary>A path made of straight and arc pieces that can be sampled and projected by distance (chainage).</summary>
internal sealed class PathWalker
{
    private readonly List<Curve> _pieces = new();
    private readonly List<double> _start = new();
    public double Length { get; private set; }

    private PathWalker() { }

    public static PathWalker Create(Document document, List<Point3Arguments>? points, long? elementId)
    {
        var walker = new PathWalker();
        var tolerance = document.Application.ShortCurveTolerance;
        var curves = new List<Curve>();
        if (elementId.HasValue)
        {
            var element = document.GetElement(ToolUtil.Eid(elementId.Value)) ?? throw new ToolException("ELEMENT_NOT_FOUND", "Path element was not found.");
            if (element is CurveElement curveElement) curves.Add(curveElement.GeometryCurve);
            else if (element.Location is LocationCurve location) curves.Add(location.Curve);
            else throw new ToolException("INVALID_ARGUMENT", "The path element has no curve (use a model line, detail line or an element with a location line).");
        }
        else
        {
            if (points == null || points.Count < 2) throw new ToolException("INVALID_ARGUMENT", "Give path (at least 2 points) or pathElementId.");
            var list = points.Select(SiteSupport.P).ToList();
            for (var i = 0; i < list.Count - 1; i++)
            {
                if (list[i].DistanceTo(list[i + 1]) < tolerance) throw new ToolException("INVALID_ARGUMENT", "Two neighbouring path points are too close together.");
                curves.Add(Line.CreateBound(list[i], list[i + 1]));
            }
        }
        foreach (var curve in curves)
        {
            if (!curve.IsBound) throw new ToolException("INVALID_ARGUMENT", "The path curve must be bounded.");
            if (curve is Line || curve is Arc) walker.Add(curve);
            else
            {
                var tessellated = curve.Tessellate();
                for (var i = 0; i < tessellated.Count - 1; i++)
                    if (tessellated[i].DistanceTo(tessellated[i + 1]) > tolerance) walker.Add(Line.CreateBound(tessellated[i], tessellated[i + 1]));
            }
        }
        if (walker._pieces.Count == 0) throw new ToolException("INVALID_ARGUMENT", "The path has no usable length.");
        return walker;
    }

    /// <summary>Path through the given points in order (3D). Points closer than the short-curve tolerance are merged.</summary>
    public static PathWalker FromPoints(Document document, IList<XYZ> points)
    {
        var walker = new PathWalker();
        var tolerance = document.Application.ShortCurveTolerance;
        var previous = (XYZ?)null;
        foreach (var point in points)
        {
            if (previous != null && previous.DistanceTo(point) > tolerance * 1.01) walker.Add(Line.CreateBound(previous, point));
            else if (previous != null) continue;
            previous = point;
        }
        if (walker._pieces.Count == 0) throw new ToolException("INVALID_ARGUMENT", "The path has no usable length.");
        return walker;
    }

    private void Add(Curve curve)
    {
        _start.Add(Length);
        _pieces.Add(curve);
        Length += curve.Length;
    }

    /// <summary>Point and unit tangent at distance s (internal units) from the start.</summary>
    public (XYZ Point, XYZ Tangent) At(double s)
    {
        s = Math.Max(0, Math.Min(Length, s));
        var lo = 0; var hi = _pieces.Count - 1;
        while (lo < hi)
        {
            var mid = (lo + hi + 1) / 2;
            if (_start[mid] <= s) lo = mid; else hi = mid - 1;
        }
        var i = lo;
        var piece = _pieces[i];
        var u = piece.Length < 1e-12 ? 0 : Math.Max(0, Math.Min(1, (s - _start[i]) / piece.Length));
        var point = piece.Evaluate(u, true);
        var tangent = piece.ComputeDerivatives(u, true).BasisX;
        return (point, tangent.GetLength() < 1e-12 ? XYZ.BasisX : tangent.Normalize());
    }

    /// <summary>Closest point on the path: distance along the path, distance to the path and the path tangent there.</summary>
    public (double S, double Distance, XYZ Point, XYZ Tangent) Project(XYZ target)
    {
        var best = (S: 0.0, Distance: double.MaxValue, Point: XYZ.Zero, Tangent: XYZ.BasisX);
        for (var i = 0; i < _pieces.Count; i++)
        {
            var piece = _pieces[i];
            var result = piece.Project(target);
            if (result == null) continue;
            if (result.Distance < best.Distance)
            {
                var u = piece.ComputeNormalizedParameter(result.Parameter);
                var s = _start[i] + Math.Max(0, Math.Min(1, u)) * piece.Length;
                var tangent = piece.ComputeDerivatives(Math.Max(0, Math.Min(1, u)), true).BasisX;
                best = (s, result.Distance, result.XYZPoint, tangent.GetLength() < 1e-12 ? XYZ.BasisX : tangent.Normalize());
            }
        }
        if (best.Distance == double.MaxValue) throw new ToolException("OPERATION_FAILED", "The point could not be projected onto the path.");
        return best;
    }
}

internal static class ChainageSupport
{
    public static string Format(double metres, string? format)
    {
        if (string.Equals(format, "m", StringComparison.OrdinalIgnoreCase)) return metres.ToString("0.###", CultureInfo.InvariantCulture);
        var sign = metres < 0 ? "-" : "";
        var abs = Math.Abs(metres);
        var km = Math.Floor(abs / 1000.0);
        return sign + km.ToString("0", CultureInfo.InvariantCulture) + "+" + (abs - km * 1000.0).ToString("000.000", CultureInfo.InvariantCulture);
    }

    public static void CheckFormat(string? format)
    {
        if (format != null && !string.Equals(format, "m", StringComparison.OrdinalIgnoreCase) && !string.Equals(format, "km+m", StringComparison.OrdinalIgnoreCase))
            throw new ToolException("INVALID_ARGUMENT", "chainageFormat must be km+m or m.");
    }

    /// <summary>Checks that the parameter exists and can be written on this element. Returns it, or throws.</summary>
    public static Parameter Require(Element element, string name)
    {
        var p = element.LookupParameter(name) ?? throw new ToolException("PARAMETER_NOT_FOUND", $"Element {ToolUtil.L(element.Id)} has no parameter '{name}'.");
        if (p.IsReadOnly) throw new ToolException("READ_ONLY", $"Parameter '{name}' is read-only.");
        return p;
    }

    public static void Write(Parameter p, double metres, string? format)
    {
        switch (p.StorageType)
        {
            case StorageType.String: p.Set(Format(metres, format)); break;
            case StorageType.Double:
                if (!(p.Definition.GetDataType() == SpecTypeId.Length)) p.Set(metres);
                else p.Set(ToolUtil.Mm(metres * 1000.0));
                break;
            case StorageType.Integer: p.Set((int)Math.Round(metres)); break;
            default: throw new ToolException("INVALID_ARGUMENT", $"Parameter '{p.Definition.Name}' cannot hold a chainage. Use a text or number parameter.");
        }
    }

    public static XYZ ReferencePoint(Element element)
    {
        if (element.Location is LocationPoint lp) return lp.Point;
        if (element.Location is LocationCurve lc) return lc.Curve.Evaluate(0.5, true);
        var box = element.get_BoundingBox(null) ?? throw new ToolException("INVALID_ARGUMENT", $"Element {ToolUtil.L(element.Id)} has no location.");
        return (box.Min + box.Max) / 2.0;
    }
}

public sealed class PlaceAlongPathTool : WriteToolBase<PlaceAlongPathArguments>
{
    public override string Id => McpProtocol.PlaceAlongPathToolId;
    public override string Description => McpProtocol.PlaceAlongPathDescription;
    protected override string Summary => "Instances placed along the path.";
    protected override object Apply(Document document, PlaceAlongPathArguments a)
    {
        if (a.SpacingMm <= 0) throw new ToolException("INVALID_ARGUMENT", "spacingMm must be positive.");
        if (a.StartOffsetMm < 0 || a.EndOffsetMm < 0) throw new ToolException("INVALID_ARGUMENT", "Offsets must not be negative.");
        ChainageSupport.CheckFormat(a.ChainageFormat);
        var path = PathWalker.Create(document, a.Path, a.PathElementId);

        FamilySymbol? symbol;
        if (a.SymbolId.HasValue) symbol = document.GetElement(ToolUtil.Eid(a.SymbolId.Value)) as FamilySymbol;
        else
        {
            if (string.IsNullOrWhiteSpace(a.FamilyName)) throw new ToolException("INVALID_ARGUMENT", "Give symbolId or familyName.");
            var candidates = new FilteredElementCollector(document).OfClass(typeof(FamilySymbol)).Cast<FamilySymbol>()
                .Where(s => string.Equals(s.FamilyName, a.FamilyName, StringComparison.OrdinalIgnoreCase)).ToList();
            symbol = string.IsNullOrWhiteSpace(a.TypeName) ? (candidates.Count == 1 ? candidates[0] : null)
                : candidates.FirstOrDefault(s => string.Equals(s.Name, a.TypeName, StringComparison.OrdinalIgnoreCase));
            if (symbol == null && candidates.Count > 1) throw new ToolException("INVALID_ARGUMENT", "The family has several types. Give typeName.");
        }
        if (symbol == null) throw new ToolException("NOT_FOUND", "Family type was not found.");

        var start = ToolUtil.Mm(a.StartOffsetMm);
        var end = path.Length - ToolUtil.Mm(a.EndOffsetMm);
        var step = ToolUtil.Mm(a.SpacingMm);
        if (end < start - 1e-9) throw new ToolException("INVALID_ARGUMENT", "The offsets are longer than the path.");
        var count = (int)Math.Floor((end - start) / step + 1e-9) + 1;
        if (count > 5000) throw new ToolException("INVALID_ARGUMENT", $"This would place {count} instances. The limit is 5000 per call. Use a larger spacing or split the path.");

        Level? level = (a.LevelId.HasValue || !string.IsNullOrWhiteSpace(a.LevelName)) ? ToolUtil.ResolveLevel(document, a.LevelId, a.LevelName) : null;
        Parameter? probe = null;
        if (!symbol.IsActive) symbol.Activate();
        var align = a.AlignToPath ?? true;
        var ids = new List<long>();
        var first = (string?)null;
        var last = (string?)null;
        for (var i = 0; i < count; i++)
        {
            var s = start + i * step;
            var (point, tangent) = path.At(s);
            point = point + new XYZ(0, 0, ToolUtil.Mm(a.ZOffsetMm));
            FamilyInstance instance = level != null
                ? document.Create.NewFamilyInstance(point, symbol, level, Autodesk.Revit.DB.Structure.StructuralType.NonStructural)
                : document.Create.NewFamilyInstance(point, symbol, Autodesk.Revit.DB.Structure.StructuralType.NonStructural);
            var angle = (align ? Math.Atan2(tangent.Y, tangent.X) : 0) + a.RotationOffsetDeg * Math.PI / 180.0;
            if (Math.Abs(angle) > 1e-9) ElementTransformUtils.RotateElement(document, instance.Id, Line.CreateBound(point, point + XYZ.BasisZ), angle);
            if (!string.IsNullOrWhiteSpace(a.ChainageParameter))
            {
                probe = ChainageSupport.Require(instance, a.ChainageParameter!);
                var metres = a.ChainageStartM + UnitCompat.FromInternalLengthToMillimeters(s) / 1000.0;
                ChainageSupport.Write(probe, metres, a.ChainageFormat);
                if (i == 0) first = ChainageSupport.Format(metres, a.ChainageFormat);
                last = ChainageSupport.Format(metres, a.ChainageFormat);
            }
            ids.Add(ToolUtil.L(instance.Id));
        }
        return new
        {
            placed = ids.Count, family = symbol.FamilyName, type = symbol.Name,
            pathLengthMm = Math.Round(UnitCompat.FromInternalLengthToMillimeters(path.Length), 1),
            firstChainage = first, lastChainage = last, elementIds = ids.Take(200).ToList(), idsTruncated = ids.Count > 200
        };
    }
}

public sealed class AssignChainageTool : WriteToolBase<AssignChainageArguments>
{
    public override string Id => McpProtocol.AssignChainageToolId;
    public override string Description => McpProtocol.AssignChainageDescription;
    protected override string Summary => "Chainage written.";
    protected override object Apply(Document document, AssignChainageArguments a)
    {
        if (string.IsNullOrWhiteSpace(a.ChainageParameter)) throw new ToolException("INVALID_ARGUMENT", "chainageParameter is required.");
        ChainageSupport.CheckFormat(a.ChainageFormat);
        var elements = ToolUtil.Elements(document, a.ElementIds, 5000);
        var path = PathWalker.Create(document, a.Path, a.PathElementId);
        var rows = new List<object>();
        foreach (var element in elements)
        {
            var point = ChainageSupport.ReferencePoint(element);
            var hit = path.Project(point);
            var metres = a.ChainageStartM + UnitCompat.FromInternalLengthToMillimeters(hit.S) / 1000.0;
            ChainageSupport.Write(ChainageSupport.Require(element, a.ChainageParameter), metres, a.ChainageFormat);
            double? offsetMm = null;
            if (hit.Distance > 1e-9)
            {
                var side = hit.Tangent.CrossProduct(point - hit.Point).Z;
                offsetMm = Math.Round(UnitCompat.FromInternalLengthToMillimeters(hit.Distance) * (side >= 0 ? 1 : -1), 1);
            }
            else offsetMm = 0;
            if (!string.IsNullOrWhiteSpace(a.OffsetParameter))
            {
                var p = ChainageSupport.Require(element, a.OffsetParameter!);
                if (p.StorageType == StorageType.Double) p.Set(ToolUtil.Mm(offsetMm.Value));
                else if (p.StorageType == StorageType.String) p.Set(offsetMm.Value.ToString("0.#", CultureInfo.InvariantCulture));
                else throw new ToolException("INVALID_ARGUMENT", "offsetParameter must be a length or text parameter.");
            }
            rows.Add(new { elementId = ToolUtil.L(element.Id), chainage = ChainageSupport.Format(metres, a.ChainageFormat), offsetMm });
        }
        return new { count = rows.Count, results = rows.Take(500).ToList(), truncated = rows.Count > 500 };
    }
}
