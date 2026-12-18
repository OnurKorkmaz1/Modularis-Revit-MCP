using Autodesk.Revit.DB;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Modularis.Revit.Mcp.Tools;

public sealed class CreateLevelTool : WriteToolBase<CreateLevelArguments>
{
    public override string Id => McpProtocol.CreateLevelToolId;
    public override string Description => McpProtocol.CreateLevelDescription;
    protected override string Summary => "Level created.";
    protected override object Apply(Document document, CreateLevelArguments a)
    {
        var level = Level.Create(document, ToolUtil.Mm(a.ElevationMm));
        if (!string.IsNullOrWhiteSpace(a.Name)) level.Name = a.Name!;
        long? viewId = null;
        if (a.CreatePlanView)
        {
            var type = new FilteredElementCollector(document).OfClass(typeof(ViewFamilyType)).Cast<ViewFamilyType>().FirstOrDefault(t => t.ViewFamily == ViewFamily.FloorPlan);
            if (type != null) viewId = ToolUtil.L(ViewPlan.Create(document, type.Id, level.Id).Id);
        }
        return new { levelId = ToolUtil.L(level.Id), name = level.Name, elevationMm = a.ElevationMm, planViewId = viewId };
    }
}

public sealed class CreateGridTool : WriteToolBase<CreateGridArguments>
{
    public override string Id => McpProtocol.CreateGridToolId;
    public override string Description => McpProtocol.CreateGridDescription;
    protected override string Summary => "Grids created.";
    protected override object Apply(Document document, CreateGridArguments a)
    {
        if (a.Grids == null || a.Grids.Count == 0) throw new ToolException("INVALID_ARGUMENT", "grids must not be empty.");
        if (a.Grids.Count > 200) throw new ToolException("INVALID_ARGUMENT", "At most 200 grids per call.");
        var created = new List<object>();
        foreach (var g in a.Grids)
        {
            var start = new XYZ(ToolUtil.Mm(g.StartXMm), ToolUtil.Mm(g.StartYMm), 0);
            var end = new XYZ(ToolUtil.Mm(g.EndXMm), ToolUtil.Mm(g.EndYMm), 0);
            if (start.DistanceTo(end) < document.Application.ShortCurveTolerance) throw new ToolException("INVALID_ARGUMENT", "A grid line is too short.");
            var grid = Grid.Create(document, Line.CreateBound(start, end));
            if (!string.IsNullOrWhiteSpace(g.Name)) grid.Name = g.Name!;
            created.Add(new { gridId = ToolUtil.L(grid.Id), name = grid.Name });
        }
        return new { count = created.Count, grids = created };
    }
}

public sealed class CreateFloorTool : WriteToolBase<CreateFloorArguments>
{
    public override string Id => McpProtocol.CreateFloorToolId;
    public override string Description => McpProtocol.CreateFloorDescription;
    protected override string Summary => "Floor created.";
    protected override object Apply(Document document, CreateFloorArguments a)
    {
        if (a.Profile == null || a.Profile.Count < 3) throw new ToolException("INVALID_ARGUMENT", "profile needs at least 3 points.");
        var level = ToolUtil.ResolveLevel(document, a.LevelId, a.LevelName);
        var type = ToolUtil.Resolve<FloorType>(document, a.FloorTypeId, a.FloorTypeName, "Floor type");
        var z = level.Elevation;
        var points = a.Profile.Select(p => new XYZ(ToolUtil.Mm(p.XMm), ToolUtil.Mm(p.YMm), z)).ToList();
        var loop = new CurveLoop();
        for (var i = 0; i < points.Count; i++)
        {
            var next = points[(i + 1) % points.Count];
            var p = a.Profile[i];
            if (p.ArcMidXMm.HasValue && p.ArcMidYMm.HasValue)
            {
                try { loop.Append(Arc.Create(points[i], next, new XYZ(ToolUtil.Mm(p.ArcMidXMm.Value), ToolUtil.Mm(p.ArcMidYMm.Value), z))); }
                catch (Exception exception) { throw new ToolException("INVALID_ARGUMENT", $"Profile point {i}: the arc is invalid (start, mid and end must not be collinear): " + exception.Message); }
            }
            else loop.Append(Line.CreateBound(points[i], next));
        }
        var floor = Floor.Create(document, new List<CurveLoop> { loop }, type.Id, level.Id);
        if (a.OffsetMm != 0) floor.get_Parameter(BuiltInParameter.FLOOR_HEIGHTABOVELEVEL_PARAM)?.Set(ToolUtil.Mm(a.OffsetMm));
        if (a.Structural) floor.get_Parameter(BuiltInParameter.FLOOR_PARAM_IS_STRUCTURAL)?.Set(1);
        return new { floorId = ToolUtil.L(floor.Id), type = type.Name, level = level.Name, areaM2 = Math.Round(floor.get_Parameter(BuiltInParameter.HOST_AREA_COMPUTED)?.AsDouble() * 0.09290304 ?? 0, 3) };
    }
}

public sealed class CreateRoomsTool : WriteToolBase<CreateRoomsArguments>
{
    public override string Id => McpProtocol.CreateRoomsToolId;
    public override string Description => McpProtocol.CreateRoomsDescription;
    protected override string Summary => "Rooms created.";
    protected override object Apply(Document document, CreateRoomsArguments a)
    {
        var level = ToolUtil.ResolveLevel(document, a.LevelId, a.LevelName);
        var ids = document.Create.NewRooms2(level);
        return new { count = ids.Count, roomIds = ids.Select(ToolUtil.L).ToList(), level = level.Name };
    }
}

public sealed class CreateRoomsAtPointsTool : WriteToolBase<CreateRoomsAtPointsArguments>
{
    public override string Id => McpProtocol.CreateRoomsAtPointsToolId;
    public override string Description => McpProtocol.CreateRoomsAtPointsDescription;
    protected override string Summary => "Rooms placed.";
    protected override object Apply(Document document, CreateRoomsAtPointsArguments a)
    {
        if (a.Rooms == null || a.Rooms.Count == 0) throw new ToolException("INVALID_ARGUMENT", "rooms must contain at least one point.");
        if (a.Rooms.Count > 500) throw new ToolException("INVALID_ARGUMENT", "At most 500 rooms per call.");
        var level = ToolUtil.ResolveLevel(document, a.LevelId, a.LevelName);
        var created = new List<object>();
        var failed = new List<object>();
        for (var i = 0; i < a.Rooms.Count; i++)
        {
            var point = a.Rooms[i];
            using var sub = new SubTransaction(document);
            sub.Start();
            try
            {
                var room = document.Create.NewRoom(level, new UV(ToolUtil.Mm(point.XMm), ToolUtil.Mm(point.YMm)));
                if (!string.IsNullOrWhiteSpace(point.Name)) room.Name = point.Name!;
                if (!string.IsNullOrWhiteSpace(point.Number)) room.Number = point.Number!;
                sub.Commit();
                var areaM2 = Math.Round(room.Area * 0.09290304, 2);
                created.Add(new { index = i, roomId = ToolUtil.L(room.Id), name = point.Name, number = point.Number, areaM2, enclosed = areaM2 > 0 });
            }
            catch (Exception exception)
            {
                if (sub.HasStarted()) sub.RollBack();
                failed.Add(new { index = i, name = point.Name, xMm = point.XMm, yMm = point.YMm, error = exception.Message });
            }
        }
        return new { level = level.Name, createdCount = created.Count, failedCount = failed.Count, created, failed };
    }
}

public sealed class MirrorElementsTool : WriteToolBase<MirrorElementsArguments>
{
    public override string Id => McpProtocol.MirrorElementsToolId;
    public override string Description => McpProtocol.MirrorElementsDescription;
    protected override string Summary => "Elements mirrored.";
    protected override object Apply(Document document, MirrorElementsArguments a)
    {
        var elements = ToolUtil.Elements(document, a.ElementIds);
        var p1 = new XYZ(ToolUtil.Mm(a.AxisStartXMm), ToolUtil.Mm(a.AxisStartYMm), 0);
        var p2 = new XYZ(ToolUtil.Mm(a.AxisEndXMm), ToolUtil.Mm(a.AxisEndYMm), 0);
        if (p1.DistanceTo(p2) < ToolUtil.Mm(10)) throw new ToolException("INVALID_ARGUMENT", "The mirror axis is too short.");
        var normal = (p2 - p1).Normalize().CrossProduct(XYZ.BasisZ);
        var plane = Plane.CreateByNormalAndOrigin(normal, p1);
        var ids = elements.Select(e => e.Id).ToList();
        if (a.Copy)
        {
            var created = ElementTransformUtils.MirrorElements(document, ids, plane, true);
            return new { createdCount = created.Count, elementIds = created.Select(ToolUtil.L).ToList() };
        }
        ElementTransformUtils.MirrorElements(document, ids, plane, false);
        return new { mirrored = ids.Count };
    }
}

public sealed class GroupElementsTool : WriteToolBase<GroupElementsArguments>
{
    public override string Id => McpProtocol.GroupElementsToolId;
    public override string Description => McpProtocol.GroupElementsDescription;
    protected override string Summary => "Group created.";
    protected override object Apply(Document document, GroupElementsArguments a)
    {
        var elements = ToolUtil.Elements(document, a.ElementIds);
        var group = document.Create.NewGroup(elements.Select(e => e.Id).ToList());
        if (!string.IsNullOrWhiteSpace(a.Name)) group.GroupType.Name = a.Name!;
        return new { groupId = ToolUtil.L(group.Id), name = group.GroupType.Name, memberCount = elements.Count };
    }
}
