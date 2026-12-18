using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Structure;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Modularis.Revit.Mcp.Tools;

/// <summary>Local frame of a prismatic structural member: axis d, section axes r and u (u points up), and the extents of its body.</summary>
internal sealed class MemberFrame
{
    public XYZ D = XYZ.BasisX, R = XYZ.BasisY, U = XYZ.BasisZ;
    public double S0, S1, R0, R1, U0, U1;
    public XYZ At(double s, double r, double u) => D * s + R * r + U * u;

    public static MemberFrame Of(Document document, long hostId)
    {
        var host = document.GetElement(ToolUtil.Eid(hostId)) ?? throw new ToolException("ELEMENT_NOT_FOUND", "Host element was not found.");
        if (host is not FamilyInstance instance || (instance.StructuralType != StructuralType.Beam && instance.StructuralType != StructuralType.Column))
            throw new ToolException("INVALID_ARGUMENT", "The host must be a structural beam or column.");
        XYZ axis;
        if (instance.Location is LocationCurve lc && lc.Curve is Line line) axis = line.Direction;
        else if (instance.StructuralType == StructuralType.Column && instance.Location is LocationPoint)
        {
            if (instance.IsSlantedColumn) throw new ToolException("NOT_SUPPORTED", "Slanted columns are not supported.");
            axis = XYZ.BasisZ;
        }
        else throw new ToolException("NOT_SUPPORTED", "Only straight beams and vertical columns are supported.");
        axis = axis.Normalize();

        var frame = new MemberFrame { D = axis };
        frame.R = Math.Abs(axis.Z) > 0.99 ? XYZ.BasisX : axis.CrossProduct(XYZ.BasisZ).Normalize();
        frame.U = frame.R.CrossProduct(axis).Normalize();
        if (frame.U.Z < -1e-9) { frame.U = -frame.U; }

        var options = new Options { DetailLevel = ViewDetailLevel.Fine, ComputeReferences = false };
        var points = new List<XYZ>();
        var circular = false;
        void Collect(GeometryElement geometry)
        {
            foreach (var obj in geometry)
            {
                if (obj is Solid solid && solid.Volume > 1e-9)
                {
                    foreach (Edge edge in solid.Edges) points.AddRange(edge.Tessellate());
                    foreach (Face face in solid.Faces)
                        if (face is CylindricalFace cylinder && Math.Abs(cylinder.Axis.Normalize().DotProduct(axis)) > 0.99) circular = true;
                }
                else if (obj is GeometryInstance gi) Collect(gi.GetInstanceGeometry());
            }
        }
        var geo = host.get_Geometry(options) ?? throw new ToolException("INVALID_ARGUMENT", "The host has no geometry.");
        Collect(geo);
        if (points.Count == 0) throw new ToolException("INVALID_ARGUMENT", "The host has no solid geometry.");
        if (circular) throw new ToolException("NOT_SUPPORTED", "Round members are not supported. Only rectangular sections.");

        frame.S0 = points.Min(p => p.DotProduct(frame.D)); frame.S1 = points.Max(p => p.DotProduct(frame.D));
        frame.R0 = points.Min(p => p.DotProduct(frame.R)); frame.R1 = points.Max(p => p.DotProduct(frame.R));
        frame.U0 = points.Min(p => p.DotProduct(frame.U)); frame.U1 = points.Max(p => p.DotProduct(frame.U));
        return frame;
    }
}

internal static class RebarSupport
{
    public static RebarBarType BarType(Document document, long? id, string? name) => SiteSupport.Pick<RebarBarType>(document, id, name, "Rebar bar type");

    public static double Mm(double internalLength) => Math.Round(UnitCompat.FromInternalLengthToMillimeters(internalLength), 1);

    public static Rebar Create(Document document, RebarStyle style, RebarBarType type, Element host, XYZ normal, IList<Curve> curves) =>
#if REVIT2026_OR_GREATER
        Rebar.CreateFromCurves(document, style, type, host, normal, curves, new BarTerminationsData(document), true, true)
#else
        Rebar.CreateFromCurves(document, style, type, null, null, host, normal, curves, RebarHookOrientation.Right, RebarHookOrientation.Right, true, true)
#endif
        ?? throw new ToolException("OPERATION_FAILED", "Revit could not create the rebar.");

    public static List<double> Spread(double from, double to, int count)
    {
        var list = new List<double>();
        if (count <= 0) return list;
        if (count == 1) { list.Add((from + to) / 2); return list; }
        for (var i = 0; i < count; i++) list.Add(from + (to - from) * i / (count - 1));
        return list;
    }
}

public sealed class CreateStirrupsTool : WriteToolBase<CreateStirrupsArguments>
{
    public override string Id => McpProtocol.CreateStirrupsToolId;
    public override string Description => McpProtocol.CreateStirrupsDescription;
    protected override string Summary => "Stirrups created.";

    protected override object Apply(Document document, CreateStirrupsArguments a)
    {
        if (a.SpacingMm <= 0) throw new ToolException("INVALID_ARGUMENT", "spacingMm must be positive.");
        if (a.CoverMm < 0) throw new ToolException("INVALID_ARGUMENT", "coverMm must not be negative.");
        var zones = a.EndZoneLengthMm > 0;
        if (zones && a.EndSpacingMm <= 0) throw new ToolException("INVALID_ARGUMENT", "endSpacingMm is needed with endZoneLengthMm.");
        var host = document.GetElement(ToolUtil.Eid(a.HostId)) ?? throw new ToolException("ELEMENT_NOT_FOUND", "Host element was not found.");
        var frame = MemberFrame.Of(document, a.HostId);
        var type = RebarSupport.BarType(document, a.BarTypeId, a.BarTypeName);
        var diameter = type.BarNominalDiameter;
        var cover = ToolUtil.Mm(a.CoverMm);
        var inset = cover + diameter / 2;
        if (frame.R1 - frame.R0 <= 2 * inset + 1e-6 || frame.U1 - frame.U0 <= 2 * inset + 1e-6) throw new ToolException("INVALID_ARGUMENT", "The section is too small for this cover and bar.");

        var from = frame.S0 + cover;
        var to = frame.S1 - cover;
        var total = to - from;
        if (total <= 0) throw new ToolException("INVALID_ARGUMENT", "The member is shorter than twice the cover.");
        var spacing = ToolUtil.Mm(a.SpacingMm);
        var zone = ToolUtil.Mm(a.EndZoneLengthMm);
        var dense = ToolUtil.Mm(a.EndSpacingMm);
        if (zones && 2 * zone + 2 * spacing > total) throw new ToolException("INVALID_ARGUMENT", "The end zones leave no room for the middle zone.");

        IList<Curve> Loop(double s)
        {
            var p1 = frame.At(s, frame.R0 + inset, frame.U0 + inset);
            var p2 = frame.At(s, frame.R1 - inset, frame.U0 + inset);
            var p3 = frame.At(s, frame.R1 - inset, frame.U1 - inset);
            var p4 = frame.At(s, frame.R0 + inset, frame.U1 - inset);
            return new List<Curve> { Line.CreateBound(p1, p2), Line.CreateBound(p2, p3), Line.CreateBound(p3, p4), Line.CreateBound(p4, p1) };
        }

        var created = new List<object>();
        var barTotal = 0;
        void Set(double start, double end, double step)
        {
            var rebar = RebarSupport.Create(document, RebarStyle.StirrupTie, type, host, frame.D, Loop(start));
            var length = end - start;
            var accessor = rebar.GetShapeDrivenAccessor();
            if (length > step * 0.5) accessor.SetLayoutAsMaximumSpacing(step, length, true, true, true);
            barTotal += rebar.Quantity;
            created.Add(new { rebarId = ToolUtil.L(rebar.Id), bars = rebar.Quantity, fromMm = RebarSupport.Mm(start - frame.S0), toMm = RebarSupport.Mm(end - frame.S0), spacingMm = RebarSupport.Mm(step) });
        }

        if (!zones) Set(from, to, spacing);
        else
        {
            Set(from, from + zone, dense);
            var mid0 = from + zone + spacing;
            var mid1 = to - zone - spacing;
            if (mid1 >= mid0 - 1e-9) Set(mid0, mid1, spacing);
            Set(to - zone, to, dense);
        }
        return new { hostId = a.HostId, barType = type.Name, sets = created, totalBars = barTotal };
    }
}

public sealed class CreateLongitudinalBarsTool : WriteToolBase<CreateLongitudinalBarsArguments>
{
    public override string Id => McpProtocol.CreateLongitudinalBarsToolId;
    public override string Description => McpProtocol.CreateLongitudinalBarsDescription;
    protected override string Summary => "Longitudinal bars created.";

    protected override object Apply(Document document, CreateLongitudinalBarsArguments a)
    {
        if (a.TopCount < 0 || a.BottomCount < 0 || a.SideCountEach < 0) throw new ToolException("INVALID_ARGUMENT", "Counts must not be negative.");
        if (a.TopCount + a.BottomCount + a.SideCountEach == 0) throw new ToolException("INVALID_ARGUMENT", "Give at least one bar count.");
        if (a.TopCount + a.BottomCount + 2 * a.SideCountEach > 200) throw new ToolException("INVALID_ARGUMENT", "At most 200 bars per call.");
        var host = document.GetElement(ToolUtil.Eid(a.HostId)) ?? throw new ToolException("ELEMENT_NOT_FOUND", "Host element was not found.");
        var frame = MemberFrame.Of(document, a.HostId);
        var type = RebarSupport.BarType(document, a.BarTypeId, a.BarTypeName);
        var cover = ToolUtil.Mm(a.CoverMm);
        var inset = cover + ToolUtil.Mm(a.StirrupDiameterMm) + type.BarNominalDiameter / 2;
        if (frame.R1 - frame.R0 <= 2 * inset + 1e-6 || frame.U1 - frame.U0 <= 2 * inset + 1e-6) throw new ToolException("INVALID_ARGUMENT", "The section is too small for this cover and bars.");
        var s0 = frame.S0 + cover;
        var s1 = frame.S1 - cover;
        if (s1 - s0 <= 0) throw new ToolException("INVALID_ARGUMENT", "The member is shorter than twice the cover.");

        var positions = new List<(double R, double U)>();
        var rLeft = frame.R0 + inset;
        var rRight = frame.R1 - inset;
        var uTop = frame.U1 - inset;
        var uBottom = frame.U0 + inset;
        foreach (var r in RebarSupport.Spread(rLeft, rRight, a.TopCount)) positions.Add((r, uTop));
        foreach (var r in RebarSupport.Spread(rLeft, rRight, a.BottomCount)) positions.Add((r, uBottom));
        for (var k = 1; k <= a.SideCountEach; k++)
        {
            var u = uBottom + (uTop - uBottom) * k / (a.SideCountEach + 1);
            positions.Add((rLeft, u));
            positions.Add((rRight, u));
        }
        var ids = new List<long>();
        foreach (var (r, u) in positions)
        {
            var bar = Line.CreateBound(frame.At(s0, r, u), frame.At(s1, r, u));
            var rebar = RebarSupport.Create(document, RebarStyle.Standard, type, host, frame.R, new List<Curve> { bar });
            ids.Add(ToolUtil.L(rebar.Id));
        }
        return new { hostId = a.HostId, barType = type.Name, bars = ids.Count, lengthMm = RebarSupport.Mm(s1 - s0), rebarIds = ids };
    }
}

public sealed class SetRebarLayoutTool : WriteToolBase<SetRebarLayoutArguments>
{
    public override string Id => McpProtocol.SetRebarLayoutToolId;
    public override string Description => McpProtocol.SetRebarLayoutDescription;
    protected override string Summary => "Rebar layout set.";
    protected override object Apply(Document document, SetRebarLayoutArguments a)
    {
        if (a.ElementIds == null || a.ElementIds.Count == 0) throw new ToolException("INVALID_ARGUMENT", "elementIds must not be empty.");
        var layout = (a.Layout ?? "").Trim().ToLowerInvariant();
        var side = a.BarsOnNormalSide ?? true;
        var first = a.IncludeFirstBar ?? true;
        var last = a.IncludeLastBar ?? true;
        double Length() => a.ArrayLengthMm.HasValue && a.ArrayLengthMm.Value > 0 ? ToolUtil.Mm(a.ArrayLengthMm.Value) : throw new ToolException("INVALID_ARGUMENT", "arrayLengthMm is required for this layout.");
        double Spacing() => a.SpacingMm.HasValue && a.SpacingMm.Value > 0 ? ToolUtil.Mm(a.SpacingMm.Value) : throw new ToolException("INVALID_ARGUMENT", "spacingMm is required for this layout.");
        int Count() => a.Count.HasValue && a.Count.Value >= 1 ? a.Count.Value : throw new ToolException("INVALID_ARGUMENT", "count is required for this layout.");
        var changed = new List<object>();
        foreach (var id in a.ElementIds.Distinct())
        {
            var rebar = document.GetElement(ToolUtil.Eid(id)) as Rebar ?? throw new ToolException("NOT_FOUND", $"Element {id} is not a rebar.");
            if (!rebar.IsRebarShapeDriven()) throw new ToolException("NOT_SUPPORTED", $"Rebar {id} is free form. Its layout cannot be changed this way.");
            var accessor = rebar.GetShapeDrivenAccessor();
            switch (layout)
            {
                case "single": accessor.SetLayoutAsSingle(); break;
                case "fixed_number": accessor.SetLayoutAsFixedNumber(Count(), Length(), side, first, last); break;
                case "maximum_spacing": accessor.SetLayoutAsMaximumSpacing(Spacing(), Length(), side, first, last); break;
                case "number_with_spacing": accessor.SetLayoutAsNumberWithSpacing(Count(), Spacing(), side, first, last); break;
                case "minimum_clear_spacing": accessor.SetLayoutAsMinimumClearSpacing(Spacing(), Length(), side, first, last); break;
                default: throw new ToolException("INVALID_ARGUMENT", "layout must be single, fixed_number, maximum_spacing, number_with_spacing or minimum_clear_spacing.");
            }
            changed.Add(new { rebarId = id, bars = rebar.Quantity });
        }
        return new { layout, changed };
    }
}

public sealed class SetRebarCoverTool : WriteToolBase<SetRebarCoverArguments>
{
    public override string Id => McpProtocol.SetRebarCoverToolId;
    public override string Description => McpProtocol.SetRebarCoverDescription;
    protected override string Summary => "Rebar cover set.";
    protected override object Apply(Document document, SetRebarCoverArguments a)
    {
        if (a.HostIds == null || a.HostIds.Count == 0) throw new ToolException("INVALID_ARGUMENT", "hostIds must not be empty.");
        var cover = SiteSupport.Pick<RebarCoverType>(document, a.CoverTypeId, a.CoverTypeName, "Rebar cover type");
        var faces = (a.Faces == null || a.Faces.Count == 0 ? new List<string> { "top", "bottom", "other" } : a.Faces).Select(f => f.Trim().ToLowerInvariant()).Distinct().ToList();
        var map = new Dictionary<string, BuiltInParameter>
        {
            ["top"] = BuiltInParameter.CLEAR_COVER_TOP, ["bottom"] = BuiltInParameter.CLEAR_COVER_BOTTOM, ["other"] = BuiltInParameter.CLEAR_COVER_OTHER
        };
        foreach (var f in faces) if (!map.ContainsKey(f)) throw new ToolException("INVALID_ARGUMENT", "faces must be top, bottom or other.");
        var updated = 0;
        var skipped = new List<object>();
        foreach (var id in a.HostIds.Distinct())
        {
            var host = document.GetElement(ToolUtil.Eid(id)) ?? throw new ToolException("ELEMENT_NOT_FOUND", $"Element {id} was not found.");
            var any = false;
            foreach (var f in faces)
            {
                var p = host.get_Parameter(map[f]);
                if (p == null || p.IsReadOnly) continue;
                p.Set(cover.Id);
                any = true;
            }
            if (any) updated++; else skipped.Add(new { elementId = id, reason = "no rebar cover parameter (not a concrete host)" });
        }
        if (updated == 0) throw new ToolException("NOTHING_CHANGED", "None of the elements has rebar cover parameters.");
        return new { cover = cover.Name, faces, updated, skipped };
    }
}

public sealed class GetRebarQuantitiesTool : DirectToolBase<GetRebarQuantitiesArguments>
{
    public override string Id => McpProtocol.GetRebarQuantitiesToolId;
    public override string Description => McpProtocol.GetRebarQuantitiesDescription;
    protected override object Run(Autodesk.Revit.UI.UIApplication application, Document document, GetRebarQuantitiesArguments a, out string summary)
    {
        if (a.DensityKgM3 <= 0) throw new ToolException("INVALID_ARGUMENT", "densityKgM3 must be positive.");
        HashSet<long>? hosts = a.HostIds == null || a.HostIds.Count == 0 ? null : new HashSet<long>(a.HostIds);
        var rebars = new FilteredElementCollector(document).OfClass(typeof(Rebar)).Cast<Rebar>().ToList();
        if (hosts != null) rebars = rebars.Where(r => hosts.Contains(ToolUtil.L(r.GetHostId()))).ToList();
        if (rebars.Count == 0) throw new ToolException("NOT_FOUND", "No rebar found.");

        double WeightKg(Rebar r, RebarBarType? t)
        {
            var d = t?.BarNominalDiameter ?? 0;
            var lengthM = UnitCompat.FromInternalLengthToMillimeters(r.TotalLength) / 1000.0;
            var dM = UnitCompat.FromInternalLengthToMillimeters(d) / 1000.0;
            return Math.PI / 4 * dM * dM * lengthM * a.DensityKgM3;
        }
        var rows = rebars.Select(r =>
        {
            var t = document.GetElement(r.GetTypeId()) as RebarBarType;
            return new { Rebar = r, Type = t, Name = t?.Name ?? "?", DiameterMm = t == null ? 0 : Math.Round(UnitCompat.FromInternalLengthToMillimeters(t.BarNominalDiameter), 1), Quantity = r.Quantity, LengthM = UnitCompat.FromInternalLengthToMillimeters(r.TotalLength) / 1000.0, Weight = WeightKg(r, t), Host = ToolUtil.L(r.GetHostId()) };
        }).ToList();
        var byType = rows.GroupBy(x => x.Name).OrderBy(g => g.First().DiameterMm).Select(g => new
        {
            barType = g.Key, diameterMm = g.First().DiameterMm, rebarElements = g.Count(), bars = g.Sum(x => x.Quantity),
            totalLengthM = Math.Round(g.Sum(x => x.LengthM), 2), weightKg = Math.Round(g.Sum(x => x.Weight), 2)
        }).ToList();
        var byHost = rows.GroupBy(x => x.Host).OrderByDescending(g => g.Sum(x => x.Weight)).Take(200).Select(g => new
        {
            hostId = g.Key, bars = g.Sum(x => x.Quantity), totalLengthM = Math.Round(g.Sum(x => x.LengthM), 2), weightKg = Math.Round(g.Sum(x => x.Weight), 2)
        }).ToList();
        summary = $"{rows.Count} rebar element(s), {Math.Round(rows.Sum(x => x.Weight), 1)} kg.";
        return new { rebarElements = rows.Count, bars = rows.Sum(x => x.Quantity), totalWeightKg = Math.Round(rows.Sum(x => x.Weight), 2), densityKgM3 = a.DensityKgM3, byBarType = byType, byHost };
    }
}
