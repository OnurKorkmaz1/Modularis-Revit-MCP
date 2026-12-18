using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;
using Autodesk.Revit.DB.Structure;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Modularis.Revit.Mcp.Tools;

internal static class SiteSupport
{
    public static XYZ P(Point3Arguments? p) => p == null ? XYZ.Zero : new XYZ(ToolUtil.Mm(p.XMm), ToolUtil.Mm(p.YMm), ToolUtil.Mm(p.ZMm));

    public static List<XYZ> Polygon(List<Point3Arguments>? points, string what, int min = 3)
    {
        if (points == null || points.Count < min) throw new ToolException("INVALID_ARGUMENT", $"{what} needs at least {min} points.");
        return points.Select(P).ToList();
    }

    public static CurveLoop Loop(IList<XYZ> points, double tolerance)
    {
        var loop = new CurveLoop();
        for (var i = 0; i < points.Count; i++)
        {
            var a = points[i];
            var b = points[(i + 1) % points.Count];
            if (a.DistanceTo(b) < tolerance) throw new ToolException("INVALID_ARGUMENT", "Two neighbouring profile points are too close together.");
            loop.Append(Line.CreateBound(a, b));
        }
        return loop;
    }

    public static CurveArray Array(IList<XYZ> points, double tolerance)
    {
        var array = new CurveArray();
        foreach (var curve in Loop(points, tolerance)) array.Append(curve);
        return array;
    }

    public static T Pick<T>(Document document, long? id, string? name, string what) where T : Element
    {
        if (id.HasValue || !string.IsNullOrWhiteSpace(name)) return ToolUtil.Resolve<T>(document, id, name, what);
        return new FilteredElementCollector(document).OfClass(typeof(T)).Cast<T>().FirstOrDefault()
            ?? throw new ToolException("NOT_FOUND", $"The project has no {what.ToLowerInvariant()}.");
    }

    public static ViewPlan FirstPlan(Document document, long? id)
    {
        if (id.HasValue) return document.GetElement(ToolUtil.Eid(id.Value)) as ViewPlan ?? throw new ToolException("NOT_FOUND", "The view is not a plan view.");
        return new FilteredElementCollector(document).OfClass(typeof(ViewPlan)).Cast<ViewPlan>().FirstOrDefault(v => !v.IsTemplate && v.ViewType == ViewType.FloorPlan)
            ?? throw new ToolException("NOT_FOUND", "The project has no floor plan view.");
    }
}

public sealed class CreateAdaptiveInstanceTool : WriteToolBase<CreateAdaptiveInstanceArguments>
{
    public override string Id => McpProtocol.CreateAdaptiveInstanceToolId;
    public override string Description => McpProtocol.CreateAdaptiveInstanceDescription;
    protected override string Summary => "Adaptive instance created.";
    protected override object Apply(Document document, CreateAdaptiveInstanceArguments a)
    {
        if (a.Points == null || a.Points.Count < 1) throw new ToolException("INVALID_ARGUMENT", "points must not be empty.");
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
        if (symbol == null) throw new ToolException("NOT_FOUND", "Family type was not found.");
        if (!AdaptiveComponentFamilyUtils.IsAdaptiveComponentFamily(symbol.Family)) throw new ToolException("INVALID_ARGUMENT", "The family is not an adaptive component family.");
        if (!symbol.IsActive) symbol.Activate();

        var instance = AdaptiveComponentInstanceUtils.CreateAdaptiveComponentInstance(document, symbol);
        var refIds = AdaptiveComponentInstanceUtils.GetInstancePlacementPointElementRefIds(instance);
        if (refIds.Count != a.Points.Count)
            throw new ToolException("INVALID_ARGUMENT", $"The family has {refIds.Count} placement point(s) but {a.Points.Count} were given.");
        var i = 0;
        foreach (var id in refIds)
        {
            var point = document.GetElement(id) as ReferencePoint ?? throw new ToolException("OPERATION_FAILED", "A placement point could not be read.");
            point.Position = SiteSupport.P(a.Points[i++]);
        }
        return new { instanceId = ToolUtil.L(instance.Id), family = symbol.FamilyName, type = symbol.Name, pointCount = refIds.Count };
    }
}

public sealed class CreateOpeningTool : WriteToolBase<CreateOpeningArguments>
{
    public override string Id => McpProtocol.CreateOpeningToolId;
    public override string Description => McpProtocol.CreateOpeningDescription;
    protected override string Summary => "Opening created.";
    protected override object Apply(Document document, CreateOpeningArguments a)
    {
        var tol = document.Application.ShortCurveTolerance;
        var kind = (a.Kind ?? "wall").Trim().ToLowerInvariant();
        Opening opening;
        switch (kind)
        {
            case "wall":
            {
                var wall = Host<Wall>(document, a.HostId, "wall");
                if (a.Corners == null || a.Corners.Count != 2) throw new ToolException("INVALID_ARGUMENT", "A wall opening needs exactly two corners.");
                opening = document.Create.NewOpening(wall, SiteSupport.P(a.Corners[0]), SiteSupport.P(a.Corners[1]));
                break;
            }
            case "floor":
            {
                if (!a.HostId.HasValue) throw new ToolException("INVALID_ARGUMENT", "hostId is required for a floor opening.");
                var host = document.GetElement(ToolUtil.Eid(a.HostId.Value)) ?? throw new ToolException("ELEMENT_NOT_FOUND", "Host element was not found.");
                var array = SiteSupport.Array(SiteSupport.Polygon(a.Profile, "profile"), tol);
                opening = document.Create.NewOpening(host, array, a.Perpendicular ?? true);
                break;
            }
            case "shaft":
            {
                var baseLevel = ToolUtil.ResolveLevel(document, a.BaseLevelId, a.BaseLevelName);
                var topLevel = ToolUtil.ResolveLevel(document, a.TopLevelId, a.TopLevelName);
                var array = SiteSupport.Array(SiteSupport.Polygon(a.Profile, "profile"), tol);
                opening = document.Create.NewOpening(baseLevel, topLevel, array);
                break;
            }
            default:
                throw new ToolException("INVALID_ARGUMENT", "kind must be wall, floor or shaft.");
        }
        return new { openingId = ToolUtil.L(opening.Id), kind };
    }

    private static T Host<T>(Document document, long? id, string what) where T : Element
    {
        if (!id.HasValue) throw new ToolException("INVALID_ARGUMENT", "hostId is required.");
        return document.GetElement(ToolUtil.Eid(id.Value)) as T ?? throw new ToolException("INVALID_ARGUMENT", $"hostId is not a {what}.");
    }
}

public sealed class CreateReferencePlaneTool : WriteToolBase<CreateReferencePlaneArguments>
{
    public override string Id => McpProtocol.CreateReferencePlaneToolId;
    public override string Description => McpProtocol.CreateReferencePlaneDescription;
    protected override string Summary => "Reference plane created.";
    protected override object Apply(Document document, CreateReferencePlaneArguments a)
    {
        var bubble = SiteSupport.P(a.BubbleEnd);
        var free = SiteSupport.P(a.FreeEnd);
        if (bubble.DistanceTo(free) < document.Application.ShortCurveTolerance) throw new ToolException("INVALID_ARGUMENT", "The two ends are too close together.");
        var cut = a.CutVector == null ? XYZ.BasisZ : new XYZ(a.CutVector.XMm, a.CutVector.YMm, a.CutVector.ZMm);
        if (cut.GetLength() < 1e-9) throw new ToolException("INVALID_ARGUMENT", "cutVector must not be zero.");
        var view = SiteSupport.FirstPlan(document, a.ViewId);
        var plane = document.Create.NewReferencePlane2(bubble, free, cut, view);
        if (!string.IsNullOrWhiteSpace(a.Name)) plane.Name = a.Name!;
        return new { referencePlaneId = ToolUtil.L(plane.Id), name = plane.Name, viewId = ToolUtil.L(view.Id) };
    }
}

public sealed class CreateModelLinesTool : WriteToolBase<CreateModelLinesArguments>
{
    public override string Id => McpProtocol.CreateModelLinesToolId;
    public override string Description => McpProtocol.CreateModelLinesDescription;
    protected override string Summary => "Model lines created.";
    protected override object Apply(Document document, CreateModelLinesArguments a)
    {
        if (a.Segments == null || a.Segments.Count == 0) throw new ToolException("INVALID_ARGUMENT", "segments must not be empty.");
        if (a.Segments.Count > 500) throw new ToolException("INVALID_ARGUMENT", "At most 500 segments per call.");
        var tol = document.Application.ShortCurveTolerance;
        var ids = new List<long>();
        foreach (var s in a.Segments)
        {
            var start = SiteSupport.P(s.Start);
            var end = SiteSupport.P(s.End);
            if (start.DistanceTo(end) < tol) throw new ToolException("INVALID_ARGUMENT", "A segment is too short.");
            Curve curve;
            XYZ normal;
            if (s.Mid == null)
            {
                curve = Line.CreateBound(start, end);
                var dir = (end - start).Normalize();
                if (Math.Abs(dir.Z) < 1e-9) normal = XYZ.BasisZ;
                else if (Math.Abs(dir.X) < 1e-9 && Math.Abs(dir.Y) < 1e-9) normal = XYZ.BasisX;
                else normal = dir.CrossProduct(XYZ.BasisZ).Normalize();
            }
            else
            {
                var arc = Arc.Create(start, end, SiteSupport.P(s.Mid));
                curve = arc;
                normal = arc.Normal;
            }
            var plane = Plane.CreateByNormalAndOrigin(normal, start);
            var sketch = SketchPlane.Create(document, plane);
            var line = document.Create.NewModelCurve(curve, sketch);
            ids.Add(ToolUtil.L(line.Id));
        }
        return new { count = ids.Count, modelLineIds = ids };
    }
}

public sealed class CreateWorkPlaneTool : WriteToolBase<CreateWorkPlaneArguments>
{
    public override string Id => McpProtocol.CreateWorkPlaneToolId;
    public override string Description => McpProtocol.CreateWorkPlaneDescription;
    protected override string Summary => "Work plane created.";
    protected override object Apply(Document document, CreateWorkPlaneArguments a)
    {
        var normal = a.Normal == null ? XYZ.BasisZ : new XYZ(a.Normal.XMm, a.Normal.YMm, a.Normal.ZMm);
        if (normal.GetLength() < 1e-9) throw new ToolException("INVALID_ARGUMENT", "normal must not be zero.");
        var plane = Plane.CreateByNormalAndOrigin(normal.Normalize(), SiteSupport.P(a.Origin));
        var sketch = SketchPlane.Create(document, plane);
        string? note = null;
        if (!string.IsNullOrWhiteSpace(a.Name))
        {
            try { sketch.Name = a.Name!; } catch (Exception) { note = "The plane was created but Revit did not accept the name."; }
        }
        return new { sketchPlaneId = ToolUtil.L(sketch.Id), name = sketch.Name, note };
    }
}

public sealed class CreateRoofTool : WriteToolBase<CreateRoofArguments>
{
    public override string Id => McpProtocol.CreateRoofToolId;
    public override string Description => McpProtocol.CreateRoofDescription;
    protected override string Summary => "Roof created.";
    protected override object Apply(Document document, CreateRoofArguments a)
    {
        if (a.Profile == null || a.Profile.Count < 3) throw new ToolException("INVALID_ARGUMENT", "profile needs at least 3 points.");
        if (a.SlopeDeg < 0 || a.SlopeDeg >= 85) throw new ToolException("INVALID_ARGUMENT", "slopeDeg must be between 0 and 85.");
        var level = ToolUtil.ResolveLevel(document, a.LevelId, a.LevelName);
        var type = SiteSupport.Pick<RoofType>(document, a.RoofTypeId, a.RoofTypeName, "Roof type");
        var z = level.Elevation;
        var points = a.Profile.Select(p => new XYZ(ToolUtil.Mm(p.XMm), ToolUtil.Mm(p.YMm), z)).ToList();
        var curves = SiteSupport.Array(points, document.Application.ShortCurveTolerance);
        var footprint = document.Create.NewFootPrintRoof(curves, level, type, out var modelCurves);
        if (a.SlopeDeg > 0)
        {
            var slope = Math.Tan(a.SlopeDeg * Math.PI / 180.0);
            foreach (ModelCurve curve in modelCurves)
            {
                footprint.set_DefinesSlope(curve, true);
                footprint.set_SlopeAngle(curve, slope);
            }
        }
        return new { roofId = ToolUtil.L(footprint.Id), type = type.Name, level = level.Name, slopeDeg = a.SlopeDeg, edges = modelCurves.Size };
    }
}

public sealed class CreateCeilingTool : WriteToolBase<CreateCeilingArguments>
{
    public override string Id => McpProtocol.CreateCeilingToolId;
    public override string Description => McpProtocol.CreateCeilingDescription;
    protected override string Summary => "Ceiling created.";
    protected override object Apply(Document document, CreateCeilingArguments a)
    {
        if (a.Profile == null || a.Profile.Count < 3) throw new ToolException("INVALID_ARGUMENT", "profile needs at least 3 points.");
        var level = ToolUtil.ResolveLevel(document, a.LevelId, a.LevelName);
        var type = SiteSupport.Pick<CeilingType>(document, a.CeilingTypeId, a.CeilingTypeName, "Ceiling type");
        var z = level.Elevation;
        var points = a.Profile.Select(p => new XYZ(ToolUtil.Mm(p.XMm), ToolUtil.Mm(p.YMm), z)).ToList();
        var loop = SiteSupport.Loop(points, document.Application.ShortCurveTolerance);
        var ceiling = Ceiling.Create(document, new List<CurveLoop> { loop }, type.Id, level.Id);
        ceiling.get_Parameter(BuiltInParameter.CEILING_HEIGHTABOVELEVEL_PARAM)?.Set(ToolUtil.Mm(a.HeightMm));
        return new { ceilingId = ToolUtil.L(ceiling.Id), type = type.Name, level = level.Name, heightMm = a.HeightMm };
    }
}

public sealed class CreateRailingTool : WriteToolBase<CreateRailingArguments>
{
    public override string Id => McpProtocol.CreateRailingToolId;
    public override string Description => McpProtocol.CreateRailingDescription;
    protected override string Summary => "Railing created.";
    protected override object Apply(Document document, CreateRailingArguments a)
    {
        var points = SiteSupport.Polygon(a.Path, "path", 2);
        var level = ToolUtil.ResolveLevel(document, a.LevelId, a.LevelName);
        var type = SiteSupport.Pick<RailingType>(document, a.RailingTypeId, a.RailingTypeName, "Railing type");
        var tol = document.Application.ShortCurveTolerance;
        var loop = new CurveLoop();
        for (var i = 0; i < points.Count - 1; i++)
        {
            if (points[i].DistanceTo(points[i + 1]) < tol) throw new ToolException("INVALID_ARGUMENT", "Two neighbouring path points are too close together.");
            loop.Append(Line.CreateBound(points[i], points[i + 1]));
        }
        var railing = Railing.Create(document, loop, type.Id, level.Id);
        return new { railingId = ToolUtil.L(railing.Id), type = type.Name, level = level.Name };
    }
}

public sealed class CreateTopographyTool : WriteToolBase<CreateTopographyArguments>
{
    public override string Id => McpProtocol.CreateTopographyToolId;
    public override string Description => McpProtocol.CreateTopographyDescription;
    protected override string Summary => "Topography surface created.";
    protected override object Apply(Document document, CreateTopographyArguments a)
    {
        var points = SiteSupport.Polygon(a.Points, "points");
        if (points.Count > 20000) throw new ToolException("INVALID_ARGUMENT", "At most 20000 points per call.");
#pragma warning disable CS0618 // Kept for projects that still use topography surfaces; create_toposolid is the current tool.
        var surface = TopographySurface.Create(document, points);
#pragma warning restore CS0618
        return new { topographyId = ToolUtil.L(surface.Id), pointCount = points.Count };
    }
}
