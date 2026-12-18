using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Modularis.Revit.Mcp.Tools;

internal static class RoomOps
{
    public const double FtToM = 0.3048;
    public static double M2(double sqFt) => Math.Round(sqFt * ArchSupport.SqFtToM2, 3);

    public static List<Room> Rooms(Document document, IList<long>? ids, string? levelName)
    {
        IEnumerable<Room> rooms;
        if (ids != null && ids.Count > 0)
            rooms = ids.Select(i => document.GetElement(ToolUtil.Eid(i))).OfType<Room>();
        else
        {
            rooms = new FilteredElementCollector(document).OfCategory(BuiltInCategory.OST_Rooms).WhereElementIsNotElementType().OfType<Room>();
            if (!string.IsNullOrWhiteSpace(levelName))
            {
                var level = ToolUtil.ResolveLevel(document, null, levelName);
                rooms = rooms.Where(r => r.LevelId == level.Id);
            }
        }
        return rooms.Where(r => r.Location != null && r.Area > 0).OrderBy(r => SheetOps.Natural(r.Number)).ToList();
    }

    public static double OpeningArea(Document document, FamilyInstance opening)
    {
        double Dim(BuiltInParameter bip, string fallback)
        {
            var p = opening.get_Parameter(bip) ?? (document.GetElement(opening.GetTypeId()) as ElementType)?.get_Parameter(bip);
            if (p != null && p.HasValue && p.StorageType == StorageType.Double && p.AsDouble() > 0) return p.AsDouble();
            var q = opening.LookupParameter(fallback) ?? (document.GetElement(opening.GetTypeId()) as ElementType)?.LookupParameter(fallback);
            return q != null && q.HasValue && q.StorageType == StorageType.Double ? q.AsDouble() : 0;
        }
        var cat = opening.Category == null ? 0 : (int)ToolUtil.L(opening.Category.Id);
        var w = cat == (int)BuiltInCategory.OST_Doors ? Dim(BuiltInParameter.DOOR_WIDTH, "Width") : Dim(BuiltInParameter.WINDOW_WIDTH, "Width");
        var h = cat == (int)BuiltInCategory.OST_Doors ? Dim(BuiltInParameter.DOOR_HEIGHT, "Height") : Dim(BuiltInParameter.WINDOW_HEIGHT, "Height");
        if (w <= 0) w = Dim(BuiltInParameter.FAMILY_WIDTH_PARAM, "Width");
        if (h <= 0) h = Dim(BuiltInParameter.FAMILY_HEIGHT_PARAM, "Height");
        return w * h;
    }

    public static Dictionary<long, List<FamilyInstance>> OpeningsByRoom(Document document, ICollection<Room> rooms)
    {
        var wanted = new HashSet<long>(rooms.Select(r => ToolUtil.L(r.Id)));
        var map = new Dictionary<long, List<FamilyInstance>>();
        foreach (var bic in new[] { BuiltInCategory.OST_Doors, BuiltInCategory.OST_Windows })
        {
            foreach (var fi in new FilteredElementCollector(document).OfCategory(bic).WhereElementIsNotElementType().OfType<FamilyInstance>())
            {
                foreach (var room in new[] { fi.FromRoom, fi.ToRoom })
                {
                    if (room == null) continue;
                    var id = ToolUtil.L(room.Id);
                    if (!wanted.Contains(id)) continue;
                    if (!map.TryGetValue(id, out var list)) map[id] = list = new List<FamilyInstance>();
                    if (!list.Any(x => x.Id == fi.Id)) list.Add(fi);
                }
            }
        }
        return map;
    }
}

public sealed class CreateSpaceTool : WriteToolBase<CreateSpaceArguments>
{
    public override string Id => McpProtocol.CreateSpaceToolId;
    public override string Description => McpProtocol.CreateSpaceDescription;
    protected override string Summary => "Spaces created.";

    protected override object Apply(Document document, CreateSpaceArguments a)
    {
        var level = ToolUtil.ResolveLevel(document, a.LevelId, a.LevelName);
        var created = new List<object>();
        if (a.AllEnclosed)
        {
            var view = ArchSupport.PlanFor(document, level, a.ViewId);
            var made = document.Create.NewSpaces2(level, Phase(document), view);
            foreach (var id in made) created.Add(new { id = ToolUtil.L(id) });
        }
        if (a.Points != null)
        {
            if (a.Points.Count > 500) throw new ToolException("INVALID_ARGUMENT", "Too many points.");
            foreach (var p in a.Points)
            {
                var space = document.Create.NewSpace(level, new UV(ToolUtil.Mm(p.XMm), ToolUtil.Mm(p.YMm)));
                if (space == null) { created.Add(new { id = (long?)null, error = "No enclosed region at this point." }); continue; }
                if (!string.IsNullOrWhiteSpace(p.Name)) space.Name = p.Name!;
                if (!string.IsNullOrWhiteSpace(p.Number)) space.Number = p.Number!;
                created.Add(new { id = (long?)ToolUtil.L(space.Id), number = space.Number, name = space.Name });
            }
        }
        if (created.Count == 0) throw new ToolException("INVALID_ARGUMENT", "Give points or set allEnclosed.");
        return new { level = level.Name, count = created.Count, spaces = created };
    }

    private static Phase Phase(Document document)
    {
        var phases = document.Phases;
        return phases.get_Item(phases.Size - 1);
    }
}

public sealed class GetRoomOpeningsTool : DirectToolBase<GetRoomOpeningsArguments>
{
    public override string Id => McpProtocol.GetRoomOpeningsToolId;
    public override string Description => McpProtocol.GetRoomOpeningsDescription;

    protected override object Run(UIApplication application, Document document, GetRoomOpeningsArguments a, out string summary)
    {
        var rooms = RoomOps.Rooms(document, a.RoomIds, a.LevelName);
        var map = RoomOps.OpeningsByRoom(document, rooms);
        var rows = rooms.Take(Math.Clamp(a.MaxRooms, 1, 1000)).Select(r =>
        {
            map.TryGetValue(ToolUtil.L(r.Id), out var list);
            list ??= new List<FamilyInstance>();
            return new
            {
                roomId = ToolUtil.L(r.Id), number = r.Number, name = r.Name,
                doors = list.Count(x => x.Category != null && (int)ToolUtil.L(x.Category.Id) == (int)BuiltInCategory.OST_Doors),
                windows = list.Count(x => x.Category != null && (int)ToolUtil.L(x.Category.Id) == (int)BuiltInCategory.OST_Windows),
                openings = list.Select(x => new
                {
                    id = ToolUtil.L(x.Id), category = x.Category?.Name, family = x.Symbol?.FamilyName, type = x.Symbol?.Name,
                    mark = x.get_Parameter(BuiltInParameter.ALL_MODEL_MARK)?.AsString(),
                    areaM2 = RoomOps.M2(RoomOps.OpeningArea(document, x))
                }).ToList()
            };
        }).ToList();
        summary = $"{rows.Count} rooms.";
        return new { roomCount = rooms.Count, listed = rows.Count, rooms = rows };
    }
}

public sealed class ComputeRoomFinishesTool : DirectToolBase<ComputeRoomFinishesArguments>
{
    public override string Id => McpProtocol.ComputeRoomFinishesToolId;
    public override string Description => McpProtocol.ComputeRoomFinishesDescription;

    protected override object Run(UIApplication application, Document document, ComputeRoomFinishesArguments a, out string summary)
    {
        var rooms = RoomOps.Rooms(document, a.RoomIds, a.LevelName);
        var map = RoomOps.OpeningsByRoom(document, rooms);
        var options = new SpatialElementBoundaryOptions { SpatialElementBoundaryLocation = SpatialElementBoundaryLocation.Finish };
        string P(Element e, BuiltInParameter p) => e.get_Parameter(p) is Parameter x ? SheetOps.Text(x) : "";
        var rows = new List<object>();
        double floorTotal = 0, wallTotal = 0, ceilingTotal = 0;
        var byFinish = new Dictionary<string, double>();
        foreach (var r in rooms)
        {
            var perimeter = 0.0;
            var segments = r.GetBoundarySegments(options);
            if (segments != null)
                foreach (var loop in segments) foreach (var s in loop) perimeter += s.GetCurve().Length;
            var height = r.UnboundedHeight;
            map.TryGetValue(ToolUtil.L(r.Id), out var openings);
            var openingArea = (openings ?? new List<FamilyInstance>()).Sum(o => RoomOps.OpeningArea(document, o));
            var wall = Math.Max(0, perimeter * height - openingArea);
            floorTotal += r.Area; ceilingTotal += r.Area; wallTotal += wall;
            var wallFinish = P(r, BuiltInParameter.ROOM_FINISH_WALL);
            if (wallFinish.Length > 0) byFinish[wallFinish] = byFinish.GetValueOrDefault(wallFinish) + wall;
            var floorFinish = P(r, BuiltInParameter.ROOM_FINISH_FLOOR);
            if (floorFinish.Length > 0) byFinish[floorFinish] = byFinish.GetValueOrDefault(floorFinish) + r.Area;
            var ceilingFinish = P(r, BuiltInParameter.ROOM_FINISH_CEILING);
            if (ceilingFinish.Length > 0) byFinish[ceilingFinish] = byFinish.GetValueOrDefault(ceilingFinish) + r.Area;
            if (rows.Count < Math.Clamp(a.MaxRooms, 1, 1000))
                rows.Add(new
                {
                    roomId = ToolUtil.L(r.Id), number = r.Number, name = r.Name,
                    floorAreaM2 = RoomOps.M2(r.Area), ceilingAreaM2 = RoomOps.M2(r.Area),
                    wallAreaM2 = RoomOps.M2(wall), perimeterM = Math.Round(perimeter * RoomOps.FtToM, 3),
                    heightM = Math.Round(height * RoomOps.FtToM, 3), openingAreaM2 = RoomOps.M2(openingArea),
                    floorFinish, wallFinish, ceilingFinish
                });
        }
        summary = $"{rooms.Count} rooms, wall finish {RoomOps.M2(wallTotal)} m2.";
        return new
        {
            roomCount = rooms.Count,
            totals = new { floorM2 = RoomOps.M2(floorTotal), ceilingM2 = RoomOps.M2(ceilingTotal), wallM2 = RoomOps.M2(wallTotal) },
            byFinish = byFinish.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase).Select(k => new { finish = k.Key, areaM2 = RoomOps.M2(k.Value) }).ToList(),
            note = "Wall area is boundary length times unbounded room height minus door and window areas; partial-height walls and wall-less openings are not separated.",
            rooms = rows
        };
    }
}

public sealed class TagAllAreasTool : WriteToolBase<TagAllAreasArguments>
{
    public override string Id => McpProtocol.TagAllAreasToolId;
    public override string Description => McpProtocol.TagAllAreasDescription;
    protected override string Summary => "Areas tagged.";

    protected override object Apply(Document document, TagAllAreasArguments a)
    {
        var view = document.GetElement(ToolUtil.Eid(a.ViewId)) as ViewPlan ?? throw new ToolException("NOT_FOUND", "viewId is not a plan view.");
        if (view.ViewType != ViewType.AreaPlan) throw new ToolException("INVALID_ARGUMENT", "The view must be an area plan.");
        var tagged = new HashSet<long>();
        foreach (var t in new FilteredElementCollector(document, view.Id).OfCategory(BuiltInCategory.OST_AreaTags).WhereElementIsNotElementType().OfType<AreaTag>())
            tagged.Add(ToolUtil.L(t.Area?.Id ?? ElementId.InvalidElementId));
        int created = 0, skipped = 0;
        foreach (var area in new FilteredElementCollector(document, view.Id).OfCategory(BuiltInCategory.OST_Areas).WhereElementIsNotElementType().OfType<Area>())
        {
            if (area.Area <= 0 || tagged.Contains(ToolUtil.L(area.Id))) { skipped++; continue; }
            if (area.Location is not LocationPoint lp) { skipped++; continue; }
            var tag = document.Create.NewAreaTag(view, area, new UV(lp.Point.X, lp.Point.Y));
            if (tag != null) created++; else skipped++;
        }
        return new { view = view.Name, tagsCreated = created, skipped };
    }
}
