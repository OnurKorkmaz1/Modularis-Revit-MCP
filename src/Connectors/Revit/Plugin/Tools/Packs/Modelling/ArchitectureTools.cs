using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Modularis.Revit.Mcp.Tools;

internal static class ArchSupport
{
    public const double SqFtToM2 = 0.09290304;

    public static FamilySymbol Symbol(Document document, long? id, string? family, string? type, params BuiltInCategory[] categories)
    {
        FamilySymbol? symbol;
        if (id.HasValue) symbol = document.GetElement(ToolUtil.Eid(id.Value)) as FamilySymbol;
        else
        {
            if (string.IsNullOrWhiteSpace(family)) throw new ToolException("INVALID_ARGUMENT", "Give symbolId or familyName.");
            var candidates = new FilteredElementCollector(document).OfClass(typeof(FamilySymbol)).Cast<FamilySymbol>()
                .Where(s => string.Equals(s.FamilyName, family, StringComparison.OrdinalIgnoreCase)).ToList();
            symbol = string.IsNullOrWhiteSpace(type)
                ? (candidates.Count == 1 ? candidates[0] : null)
                : candidates.FirstOrDefault(s => string.Equals(s.Name, type, StringComparison.OrdinalIgnoreCase));
            if (symbol == null && string.IsNullOrWhiteSpace(type) && candidates.Count > 1) throw new ToolException("INVALID_ARGUMENT", $"Family '{family}' has several types. Give typeName.");
        }
        if (symbol == null) throw new ToolException("NOT_FOUND", $"Family type '{family} {type}' was not found. Load the family into the project first.");
        var category = symbol.Category == null ? 0 : (int)ToolUtil.L(symbol.Category.Id);
        if (categories.Length > 0 && !categories.Any(c => (int)c == category))
            throw new ToolException("INVALID_ARGUMENT", $"'{symbol.FamilyName}' is in category {symbol.Category?.Name}, which this tool does not place.");
        if (!symbol.IsActive) { symbol.Activate(); document.Regenerate(); }
        return symbol;
    }

    public static ViewPlan PlanFor(Document document, Level level, long? viewId)
    {
        if (viewId.HasValue)
            return document.GetElement(ToolUtil.Eid(viewId.Value)) as ViewPlan ?? throw new ToolException("NOT_FOUND", "viewId is not a plan view.");
        var view = new FilteredElementCollector(document).OfClass(typeof(ViewPlan)).Cast<ViewPlan>()
            .FirstOrDefault(v => !v.IsTemplate && v.ViewType == ViewType.FloorPlan && v.GenLevel != null && v.GenLevel.Id == level.Id);
        return view ?? throw new ToolException("NOT_FOUND", $"Level '{level.Name}' has no floor plan. Create one or give viewId.");
    }

    public static SketchPlane Plane(Document document, double z) =>
        SketchPlane.Create(document, Autodesk.Revit.DB.Plane.CreateByNormalAndOrigin(XYZ.BasisZ, new XYZ(0, 0, z)));

    public static IList<XYZ> Polygon(IList<PlanPointArguments>? points, double z, string what, int max = 1000)
    {
        if (points == null || points.Count < 3) throw new ToolException("INVALID_ARGUMENT", $"{what} needs at least 3 points.");
        if (points.Count > max) throw new ToolException("INVALID_ARGUMENT", $"{what} has too many points.");
        return points.Select(p => new XYZ(ToolUtil.Mm(p.XMm), ToolUtil.Mm(p.YMm), z)).ToList();
    }

    public static List<Line> Edges(IList<XYZ> polygon, Document document)
    {
        var tolerance = document.Application.ShortCurveTolerance;
        var lines = new List<Line>();
        for (var i = 0; i < polygon.Count; i++)
        {
            var a = polygon[i]; var b = polygon[(i + 1) % polygon.Count];
            if (a.DistanceTo(b) < tolerance * 1.01) throw new ToolException("INVALID_ARGUMENT", "A polygon edge is too short.");
            lines.Add(Line.CreateBound(a, b));
        }
        return lines;
    }

    /// <summary>A point inside the polygon: the centroid when it lies inside, otherwise the middle of the first scanline interval.</summary>
    public static UV InteriorPoint(IList<XYZ> polygon)
    {
        double a = 0, cx = 0, cy = 0;
        for (var i = 0; i < polygon.Count; i++)
        {
            var p = polygon[i]; var q = polygon[(i + 1) % polygon.Count];
            var cross = p.X * q.Y - q.X * p.Y;
            a += cross; cx += (p.X + q.X) * cross; cy += (p.Y + q.Y) * cross;
        }
        if (Math.Abs(a) > 1e-12)
        {
            cx /= 3 * a; cy /= 3 * a;
            if (Inside(polygon, cx, cy)) return new UV(cx, cy);
        }
        var minY = polygon.Min(p => p.Y); var maxY = polygon.Max(p => p.Y);
        foreach (var fraction in new[] { 0.5, 0.35, 0.65, 0.2, 0.8, 0.1, 0.9 })
        {
            var y = minY + (maxY - minY) * fraction;
            var xs = new List<double>();
            for (var i = 0; i < polygon.Count; i++)
            {
                var p = polygon[i]; var q = polygon[(i + 1) % polygon.Count];
                if ((p.Y <= y && q.Y > y) || (q.Y <= y && p.Y > y)) xs.Add(p.X + (y - p.Y) / (q.Y - p.Y) * (q.X - p.X));
            }
            xs.Sort();
            for (var i = 0; i + 1 < xs.Count; i += 2) if (xs[i + 1] - xs[i] > 1e-6) return new UV((xs[i] + xs[i + 1]) / 2, y);
        }
        throw new ToolException("INVALID_ARGUMENT", "The polygon has no interior; check that it is a simple closed shape.");
    }

    private static bool Inside(IList<XYZ> polygon, double x, double y)
    {
        var inside = false;
        for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
        {
            var pi = polygon[i]; var pj = polygon[j];
            if ((pi.Y > y) != (pj.Y > y) && x < (pj.X - pi.X) * (y - pi.Y) / (pj.Y - pi.Y) + pi.X) inside = !inside;
        }
        return inside;
    }

    public static XYZ? Where(Element element)
    {
        if (element.Location is LocationPoint lp) return lp.Point;
        if (element.Location is LocationCurve lc) return lc.Curve.Evaluate(0.5, true);
        return null;
    }

    /// <summary>Orders elements: x (left to right, then bottom to top), y (bottom to top, then left to right) or clockwise from north around the centre of the set.</summary>
    public static List<T> Sort<T>(IList<T> items, Func<T, XYZ?> where, string? order) where T : class
    {
        var located = items.Select(i => (Item: i, P: where(i))).Where(t => t.P != null).Select(t => (t.Item, P: t.P!)).ToList();
        var mode = (order ?? "x").Trim().ToLowerInvariant();
        const double snap = 0.05; // ~15 mm: points that line up count as one row
        IEnumerable<(T Item, XYZ P)> sorted;
        switch (mode)
        {
            case "x": sorted = located.OrderBy(t => Math.Round(t.P.X / snap)).ThenBy(t => t.P.Y); break;
            case "y": sorted = located.OrderBy(t => Math.Round(t.P.Y / snap)).ThenBy(t => t.P.X); break;
            case "clockwise":
                var cx = located.Count == 0 ? 0 : located.Average(t => t.P.X);
                var cy = located.Count == 0 ? 0 : located.Average(t => t.P.Y);
                sorted = located.OrderBy(t => { var angle = Math.Atan2(t.P.X - cx, t.P.Y - cy); return angle < 0 ? angle + 2 * Math.PI : angle; }); break;
            default: throw new ToolException("INVALID_ARGUMENT", "order must be x, y, clockwise or room.");
        }
        return sorted.Select(t => t.Item).ToList();
    }

    public static string Pad(string? prefix, int number, int digits) => (prefix ?? "") + number.ToString("D" + Math.Max(1, digits), CultureInfo.InvariantCulture);

    public static string ParamText(Element element, BuiltInParameter? builtIn, string? name)
    {
        var p = name != null && !string.Equals(name, "Mark", StringComparison.OrdinalIgnoreCase) ? element.LookupParameter(name) : element.get_Parameter(builtIn ?? BuiltInParameter.ALL_MODEL_MARK);
        return p?.AsString() ?? "";
    }

    public static void SetParamText(Element element, BuiltInParameter? builtIn, string? name, string value)
    {
        var p = name != null && !string.Equals(name, "Mark", StringComparison.OrdinalIgnoreCase) ? element.LookupParameter(name) : element.get_Parameter(builtIn ?? BuiltInParameter.ALL_MODEL_MARK);
        if (p == null) throw new ToolException("NOT_FOUND", $"Parameter '{name ?? "Mark"}' was not found on element {ToolUtil.L(element.Id)}.");
        if (p.IsReadOnly) throw new ToolException("INVALID_ARGUMENT", $"Parameter '{p.Definition.Name}' is read-only.");
        if (!p.Set(value)) throw new ToolException("OPERATION_FAILED", $"Could not set '{p.Definition.Name}' on element {ToolUtil.L(element.Id)}.");
    }
}

public sealed class PlaceDoorsWindowsTool : WriteToolBase<PlaceDoorsWindowsArguments>
{
    public override string Id => McpProtocol.PlaceDoorsWindowsToolId;
    public override string Description => McpProtocol.PlaceDoorsWindowsDescription;
    protected override string Summary => "Doors and windows placed.";

    protected override object Apply(Document document, PlaceDoorsWindowsArguments a)
    {
        if (a.Items == null || a.Items.Count == 0) throw new ToolException("INVALID_ARGUMENT", "items must not be empty.");
        if (a.Items.Count > 500) throw new ToolException("INVALID_ARGUMENT", "At most 500 items per call.");
        var placed = new List<object>();
        var symbols = new Dictionary<string, FamilySymbol>();
        for (var index = 0; index < a.Items.Count; index++)
        {
            var item = a.Items[index];
            var wall = document.GetElement(ToolUtil.Eid(item.HostWallId)) as Wall ?? throw new ToolException("NOT_FOUND", $"Item {index}: host wall {item.HostWallId} was not found.");
            if (wall.Location is not LocationCurve location) throw new ToolException("INVALID_ARGUMENT", $"Item {index}: wall {item.HostWallId} has no location line.");
            var key = $"{item.SymbolId}|{item.FamilyName}|{item.TypeName}";
            if (!symbols.TryGetValue(key, out var symbol))
            {
                symbol = ArchSupport.Symbol(document, item.SymbolId, item.FamilyName, item.TypeName, BuiltInCategory.OST_Doors, BuiltInCategory.OST_Windows);
                symbols[key] = symbol;
            }
            var curve = location.Curve;
            var length = curve.Length;
            double t;
            if (item.DistanceMm.HasValue)
            {
                var d = ToolUtil.Mm(item.DistanceMm.Value);
                if (d < 0 || d > length + 1e-9) throw new ToolException("INVALID_ARGUMENT", $"Item {index}: distanceMm is outside the wall (length {Math.Round(UnitCompat.FromInternalLengthToMillimeters(length))} mm).");
                t = d / length;
            }
            else
            {
                t = item.Fraction ?? 0.5;
                if (t < 0 || t > 1) throw new ToolException("INVALID_ARGUMENT", $"Item {index}: fraction must be between 0 and 1.");
            }
            var level = document.GetElement(wall.LevelId) as Level ?? throw new ToolException("INVALID_ARGUMENT", $"Item {index}: the wall has no base level.");
            var point = curve.Evaluate(t, true);
            point = new XYZ(point.X, point.Y, level.Elevation);
            var instance = document.Create.NewFamilyInstance(point, symbol, wall, level, Autodesk.Revit.DB.Structure.StructuralType.NonStructural);
            if (item.SillHeightMm.HasValue) instance.get_Parameter(BuiltInParameter.INSTANCE_SILL_HEIGHT_PARAM)?.Set(ToolUtil.Mm(item.SillHeightMm.Value));
            if (!string.IsNullOrWhiteSpace(item.Mark)) instance.get_Parameter(BuiltInParameter.ALL_MODEL_MARK)?.Set(item.Mark);
            var flips = new List<string>();
            if (item.FlipHand) { if (instance.CanFlipHand) { instance.flipHand(); } else flips.Add("hand cannot be flipped"); }
            if (item.FlipFacing) { if (instance.CanFlipFacing) { instance.flipFacing(); } else flips.Add("facing cannot be flipped"); }
            placed.Add(new
            {
                elementId = ToolUtil.L(instance.Id), hostWallId = item.HostWallId, family = symbol.FamilyName, type = symbol.Name,
                distanceMm = Math.Round(UnitCompat.FromInternalLengthToMillimeters(t * length), 1), level = level.Name,
                notes = flips.Count == 0 ? null : flips
            });
        }
        return new { count = placed.Count, placed };
    }
}

public sealed class FlipDoorsWindowsTool : WriteToolBase<FlipDoorsWindowsArguments>
{
    public override string Id => McpProtocol.FlipDoorsWindowsToolId;
    public override string Description => McpProtocol.FlipDoorsWindowsDescription;
    protected override string Summary => "Doors and windows flipped.";

    protected override object Apply(Document document, FlipDoorsWindowsArguments a)
    {
        if (!a.FlipHand && !a.FlipFacing) throw new ToolException("INVALID_ARGUMENT", "Set flipHand and/or flipFacing.");
        var flipped = new List<long>();
        var skipped = new List<object>();
        foreach (var element in ToolUtil.Elements(document, a.ElementIds))
        {
            if (element is not FamilyInstance fi) { skipped.Add(new { elementId = ToolUtil.L(element.Id), reason = "not a family instance" }); continue; }
            var done = false;
            if (a.FlipHand)
            {
                if (fi.CanFlipHand) { fi.flipHand(); done = true; } else skipped.Add(new { elementId = ToolUtil.L(fi.Id), reason = "hand cannot be flipped" });
            }
            if (a.FlipFacing)
            {
                if (fi.CanFlipFacing) { fi.flipFacing(); done = true; } else skipped.Add(new { elementId = ToolUtil.L(fi.Id), reason = "facing cannot be flipped" });
            }
            if (done) flipped.Add(ToolUtil.L(fi.Id));
        }
        return new { flippedCount = flipped.Count, flipped, skipped };
    }
}

public sealed class NumberDoorsWindowsTool : WriteToolBase<NumberDoorsWindowsArguments>
{
    public override string Id => McpProtocol.NumberDoorsWindowsToolId;
    public override string Description => McpProtocol.NumberDoorsWindowsDescription;
    protected override string Summary => "Doors and windows numbered.";

    protected override object Apply(Document document, NumberDoorsWindowsArguments a)
    {
        var categories = new List<BuiltInCategory>();
        var scope = (a.Category ?? "Both").Trim().ToLowerInvariant();
        if (scope is "both" or "doors" or "door") categories.Add(BuiltInCategory.OST_Doors);
        if (scope is "both" or "windows" or "window") categories.Add(BuiltInCategory.OST_Windows);
        if (categories.Count == 0) throw new ToolException("INVALID_ARGUMENT", "category must be Doors, Windows or Both.");
        var parameterName = string.IsNullOrWhiteSpace(a.ParameterName) ? null : a.ParameterName;
        var byRoom = string.Equals(a.Order, "room", StringComparison.OrdinalIgnoreCase);

        var all = new List<FamilyInstance>();
        foreach (var category in categories)
            all.AddRange(new FilteredElementCollector(document).OfCategory(category).WhereElementIsNotElementType().OfType<FamilyInstance>());

        List<FamilyInstance> targets;
        if (a.ElementIds != null && a.ElementIds.Count > 0)
        {
            var wanted = new HashSet<long>(a.ElementIds);
            targets = all.Where(f => wanted.Contains(ToolUtil.L(f.Id))).ToList();
            if (targets.Count != wanted.Count) throw new ToolException("INVALID_ARGUMENT", "Some elementIds are not doors or windows of the chosen category.");
        }
        else
        {
            targets = all;
            if (a.LevelId.HasValue || !string.IsNullOrWhiteSpace(a.LevelName))
            {
                var level = ToolUtil.ResolveLevel(document, a.LevelId, a.LevelName);
                targets = targets.Where(f => f.LevelId == level.Id).ToList();
            }
        }
        if (a.OnlyEmpty) targets = targets.Where(f => string.IsNullOrEmpty(ArchSupport.ParamText(f, BuiltInParameter.ALL_MODEL_MARK, parameterName))).ToList();
        if (targets.Count == 0) throw new ToolException("NOT_FOUND", "No doors or windows matched.");
        if (targets.Count > 5000) throw new ToolException("INVALID_ARGUMENT", "At most 5000 elements per call.");

        var targetIds = new HashSet<long>(targets.Select(t => ToolUtil.L(t.Id)));
        var used = new HashSet<string>(all.Where(f => !targetIds.Contains(ToolUtil.L(f.Id))).Select(f => ArchSupport.ParamText(f, BuiltInParameter.ALL_MODEL_MARK, parameterName)).Where(s => s.Length > 0), StringComparer.OrdinalIgnoreCase);

        var assignments = new List<(FamilyInstance Element, string Value)>();
        var unplaced = new List<long>();
        if (byRoom)
        {
            var groups = new Dictionary<string, List<FamilyInstance>>();
            foreach (var f in targets)
            {
                var room = f.ToRoom ?? f.FromRoom;
                var key = room?.Number ?? "";
                if (!groups.TryGetValue(key, out var list)) groups[key] = list = new List<FamilyInstance>();
                list.Add(f);
            }
            var fallback = a.StartNumber;
            foreach (var group in groups.OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase))
            {
                var sorted = ArchSupport.Sort(group.Value, ArchSupport.Where, "x");
                var letter = 0;
                foreach (var f in sorted)
                {
                    string value;
                    do
                    {
                        if (group.Key.Length == 0) value = ArchSupport.Pad(a.Prefix, fallback++, a.Digits);
                        else value = (a.Prefix ?? "") + group.Key + (letter < 26 ? ((char)('A' + letter)).ToString() : "-" + (letter + 1));
                        if (group.Key.Length > 0) letter++;
                    } while (used.Contains(value));
                    used.Add(value);
                    assignments.Add((f, value));
                }
            }
        }
        else
        {
            var sorted = ArchSupport.Sort(targets, ArchSupport.Where, a.Order);
            unplaced = targets.Where(t => !sorted.Contains(t)).Select(t => ToolUtil.L(t.Id)).ToList();
            var number = a.StartNumber;
            foreach (var f in sorted)
            {
                string value;
                do value = ArchSupport.Pad(a.Prefix, number++, a.Digits); while (used.Contains(value));
                used.Add(value);
                assignments.Add((f, value));
            }
        }

        // two phases so that no value is ever held by two elements at once
        foreach (var (element, _) in assignments) ArchSupport.SetParamText(element, BuiltInParameter.ALL_MODEL_MARK, parameterName, "~tmp" + ToolUtil.L(element.Id));
        foreach (var (element, value) in assignments) ArchSupport.SetParamText(element, BuiltInParameter.ALL_MODEL_MARK, parameterName, value);

        return new
        {
            numberedCount = assignments.Count,
            first = assignments.Count == 0 ? null : assignments[0].Value,
            last = assignments.Count == 0 ? null : assignments[^1].Value,
            sample = assignments.Take(12).Select(t => new { elementId = ToolUtil.L(t.Element.Id), value = t.Value }).ToList(),
            skippedWithoutLocation = unplaced
        };
    }
}

public sealed class CreateRoomSeparationLinesTool : WriteToolBase<CreateRoomSeparationLinesArguments>
{
    public override string Id => McpProtocol.CreateRoomSeparationLinesToolId;
    public override string Description => McpProtocol.CreateRoomSeparationLinesDescription;
    protected override string Summary => "Room separation lines created.";

    protected override object Apply(Document document, CreateRoomSeparationLinesArguments a)
    {
        var level = ToolUtil.ResolveLevel(document, a.LevelId, a.LevelName);
        var view = ArchSupport.PlanFor(document, level, a.ViewId);
        var z = level.Elevation;
        var tolerance = document.Application.ShortCurveTolerance;
        var curves = new CurveArray();
        foreach (var s in a.Segments ?? new List<RoomSeparationSegmentArguments>())
        {
            var p = new XYZ(ToolUtil.Mm(s.StartXMm), ToolUtil.Mm(s.StartYMm), z);
            var q = new XYZ(ToolUtil.Mm(s.EndXMm), ToolUtil.Mm(s.EndYMm), z);
            if (p.DistanceTo(q) < tolerance * 1.01) throw new ToolException("INVALID_ARGUMENT", "A separation line is too short.");
            curves.Append(Line.CreateBound(p, q));
        }
        if (a.Polygon != null && a.Polygon.Count > 0)
            foreach (var line in ArchSupport.Edges(ArchSupport.Polygon(a.Polygon, z, "polygon"), document)) curves.Append(line);
        if (curves.Size == 0) throw new ToolException("INVALID_ARGUMENT", "Give segments or a polygon.");
        if (curves.Size > 2000) throw new ToolException("INVALID_ARGUMENT", "At most 2000 lines per call.");
        var created = document.Create.NewRoomBoundaryLines(ArchSupport.Plane(document, z), curves, view);
        var ids = new List<long>();
        foreach (ModelCurve c in created) ids.Add(ToolUtil.L(c.Id));
        return new { count = ids.Count, lineIds = ids, level = level.Name, view = view.Name };
    }
}

public sealed class NumberRoomsTool : WriteToolBase<NumberRoomsArguments>
{
    public override string Id => McpProtocol.NumberRoomsToolId;
    public override string Description => McpProtocol.NumberRoomsDescription;
    protected override string Summary => "Rooms numbered.";

    protected override object Apply(Document document, NumberRoomsArguments a)
    {
        var all = new FilteredElementCollector(document).OfCategory(BuiltInCategory.OST_Rooms).WhereElementIsNotElementType().OfType<Room>().ToList();
        List<Room> targets;
        if (a.ElementIds != null && a.ElementIds.Count > 0)
        {
            var wanted = new HashSet<long>(a.ElementIds);
            targets = all.Where(r => wanted.Contains(ToolUtil.L(r.Id))).ToList();
            if (targets.Count != wanted.Count) throw new ToolException("INVALID_ARGUMENT", "Some elementIds are not rooms.");
        }
        else
        {
            targets = all;
            if (a.LevelId.HasValue || !string.IsNullOrWhiteSpace(a.LevelName))
            {
                var level = ToolUtil.ResolveLevel(document, a.LevelId, a.LevelName);
                targets = targets.Where(r => r.LevelId == level.Id).ToList();
            }
        }
        targets = targets.Where(r => r.Location != null && r.Area > 0).ToList();
        if (a.OnlyEmpty) targets = targets.Where(r => string.IsNullOrEmpty(r.Number)).ToList();
        if (targets.Count == 0) throw new ToolException("NOT_FOUND", "No placed, enclosed rooms matched.");
        var ids = new HashSet<long>(targets.Select(t => ToolUtil.L(t.Id)));
        var used = new HashSet<string>(all.Where(r => !ids.Contains(ToolUtil.L(r.Id))).Select(r => r.Number ?? "").Where(s => s.Length > 0), StringComparer.OrdinalIgnoreCase);

        var sorted = ArchSupport.Sort(targets, r => ArchSupport.Where(r), a.Order);
        var number = a.StartNumber;
        var assignments = new List<(Room Room, string Value)>();
        foreach (var room in sorted)
        {
            string value;
            do value = ArchSupport.Pad(a.Prefix, number++, a.Digits); while (used.Contains(value));
            used.Add(value);
            assignments.Add((room, value));
        }
        foreach (var (room, _) in assignments) room.Number = "~tmp" + ToolUtil.L(room.Id);
        foreach (var (room, value) in assignments) room.Number = value;
        return new
        {
            numberedCount = assignments.Count,
            first = assignments[0].Value, last = assignments[^1].Value,
            sample = assignments.Take(12).Select(t => new { roomId = ToolUtil.L(t.Room.Id), name = t.Room.Name, number = t.Value }).ToList()
        };
    }
}

public sealed class CreateAreasTool : WriteToolBase<CreateAreasArguments>
{
    public override string Id => McpProtocol.CreateAreasToolId;
    public override string Description => McpProtocol.CreateAreasDescription;
    protected override string Summary => "Areas created.";

    protected override object Apply(Document document, CreateAreasArguments a)
    {
        if (a.Areas == null || a.Areas.Count == 0) throw new ToolException("INVALID_ARGUMENT", "areas must not be empty.");
        if (a.Areas.Count > 200) throw new ToolException("INVALID_ARGUMENT", "At most 200 areas per call.");
        var level = ToolUtil.ResolveLevel(document, a.LevelId, a.LevelName);
        var scheme = AreaSupport.Scheme(document, a.AreaSchemeId, a.AreaSchemeName);
        var view = new FilteredElementCollector(document).OfClass(typeof(ViewPlan)).Cast<ViewPlan>()
            .FirstOrDefault(v => !v.IsTemplate && v.ViewType == ViewType.AreaPlan && v.GenLevel != null && v.GenLevel.Id == level.Id && v.AreaScheme != null && v.AreaScheme.Id == scheme.Id);
        var createdView = false;
        if (view == null)
        {
            view = ViewPlan.CreateAreaPlan(document, scheme.Id, level.Id);
            createdView = true;
        }
        var plane = ArchSupport.Plane(document, level.Elevation);
        var result = new List<object>();
        foreach (var item in a.Areas)
        {
            var polygon = ArchSupport.Polygon(item.Boundary, level.Elevation, "boundary");
            if (item.DrawBoundaryLines)
                foreach (var line in ArchSupport.Edges(polygon, document)) document.Create.NewAreaBoundaryLine(plane, line, view);
            document.Regenerate();
            var interior = ArchSupport.InteriorPoint(polygon);
            var area = document.Create.NewArea(view, interior);
            if (area == null) throw new ToolException("OPERATION_FAILED", "Revit did not create the area. Check that the boundary is closed and does not overlap existing boundaries.");
            if (!string.IsNullOrWhiteSpace(item.Number)) area.Number = item.Number!;
            if (!string.IsNullOrWhiteSpace(item.Name)) area.Name = item.Name!;
            var m2 = Math.Round(area.Area * ArchSupport.SqFtToM2, 3);
            result.Add(new { areaId = ToolUtil.L(area.Id), number = area.Number, name = area.Name, areaM2 = m2, enclosed = area.Area > 1e-9 });
        }
        return new { count = result.Count, scheme = scheme.Name, level = level.Name, areaPlanId = ToolUtil.L(view.Id), areaPlanCreated = createdView, areas = result };
    }
}

internal static class AreaSupport
{
    public static AreaScheme Scheme(Document document, long? id, string? name)
    {
        if (id.HasValue) return document.GetElement(ToolUtil.Eid(id.Value)) as AreaScheme ?? throw new ToolException("NOT_FOUND", "Area scheme was not found.");
        var schemes = new FilteredElementCollector(document).OfClass(typeof(AreaScheme)).Cast<AreaScheme>().ToList();
        if (!string.IsNullOrWhiteSpace(name))
            return schemes.FirstOrDefault(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase)) ?? throw new ToolException("NOT_FOUND", $"Area scheme '{name}' was not found. Available: {string.Join(", ", schemes.Select(s => s.Name))}.");
        return schemes.FirstOrDefault() ?? throw new ToolException("NOT_FOUND", "The project has no area scheme.");
    }
}

public sealed class GetAreasTool : DirectToolBase<GetAreasArguments>
{
    public override string Id => McpProtocol.GetAreasToolId;
    public override string Description => McpProtocol.GetAreasDescription;

    protected override object Run(Autodesk.Revit.UI.UIApplication application, Document document, GetAreasArguments a, out string summary)
    {
        Level? level = (a.LevelId.HasValue || !string.IsNullOrWhiteSpace(a.LevelName)) ? ToolUtil.ResolveLevel(document, a.LevelId, a.LevelName) : null;
        AreaScheme? scheme = (a.AreaSchemeId.HasValue || !string.IsNullOrWhiteSpace(a.AreaSchemeName)) ? AreaSupport.Scheme(document, a.AreaSchemeId, a.AreaSchemeName) : null;
        var areas = new FilteredElementCollector(document).OfCategory(BuiltInCategory.OST_Areas).WhereElementIsNotElementType().OfType<Area>()
            .Where(x => level == null || x.LevelId == level.Id)
            .Where(x => scheme == null || (x.AreaScheme != null && x.AreaScheme.Id == scheme.Id)).ToList();
        var rows = areas.Select(x => new
        {
            id = ToolUtil.L(x.Id), number = x.Number, name = x.Name,
            level = (document.GetElement(x.LevelId) as Level)?.Name, scheme = x.AreaScheme?.Name,
            areaM2 = Math.Round(x.Area * ArchSupport.SqFtToM2, 3),
            perimeterM = Math.Round(UnitCompat.FromInternalLengthToMillimeters(x.Perimeter) / 1000.0, 3),
            status = x.Location == null ? "not placed" : (x.Area < 1e-9 ? "not enclosed" : "ok")
        }).ToList();
        var totals = rows.GroupBy(r => new { r.scheme, r.level }).Select(g => new
        {
            g.Key.scheme, g.Key.level, count = g.Count(), totalAreaM2 = Math.Round(g.Sum(r => r.areaM2), 3),
            problems = g.Count(r => r.status != "ok")
        }).OrderBy(t => t.scheme).ThenBy(t => t.level).ToList();
        summary = $"{rows.Count} areas.";
        var max = Math.Max(1, a.MaxItems);
        return new { count = rows.Count, totalAreaM2 = Math.Round(rows.Sum(r => r.areaM2), 3), totals, areas = rows.Take(max).ToList(), truncated = rows.Count > max };
    }
}
