using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;
using Autodesk.Revit.DB.Mechanical;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

public sealed class GetElementsInRoomTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.GetElementsInRoomToolId;
    public string Description => McpProtocol.GetElementsInRoomDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = RevitInspectionTools.GetDocument(application, Id);
        if (document == null) return RevitInspectionTools.NoDocument(Id);
        var arguments = JsonSerializer.Deserialize<GetElementsInRoomArguments>(request.ArgumentsJson, JsonOptions) ?? new GetElementsInRoomArguments();

        SpatialElement? room = null;
        if (arguments.RoomId.HasValue) room = document.GetElement(ElementIdCompat.FromInt64(arguments.RoomId.Value)) as SpatialElement;
        else if (!string.IsNullOrWhiteSpace(arguments.RoomNumber))
            room = new FilteredElementCollector(document).OfCategory(BuiltInCategory.OST_Rooms).WhereElementIsNotElementType().Cast<Room>()
                .FirstOrDefault(r => string.Equals(r.Number, arguments.RoomNumber, StringComparison.OrdinalIgnoreCase));
        if (room == null) return BridgeResponse.Failure(Id, "ELEMENT_NOT_FOUND", "The room or space was not found. Provide roomId or roomNumber.");
        var box = room.get_BoundingBox(null);
        if (box == null || room.Area <= 0) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "The room or space is not placed or has no area.");

        var limit = RevitInspectionTools.Limit(arguments.Limit);
        var outline = new Outline(box.Min, box.Max);
        var candidates = new FilteredElementCollector(document).WhereElementIsNotElementType().WherePasses(new BoundingBoxIntersectsFilter(outline)).ToList();

        var found = new List<(Element Element, string Relation)>();
        foreach (var candidate in candidates)
        {
            if (candidate.Id == room.Id || candidate.Category == null) continue;
            if (!string.IsNullOrWhiteSpace(arguments.Category) && !string.Equals(candidate.Category.Name, arguments.Category, StringComparison.OrdinalIgnoreCase)) continue;
            var categoryId = ElementIdCompat.ToInt64(candidate.Category.Id);
            if (categoryId == (long)BuiltInCategory.OST_Rooms || categoryId == (long)BuiltInCategory.OST_MEPSpaces || categoryId == (long)BuiltInCategory.OST_Levels || categoryId == (long)BuiltInCategory.OST_Grids) continue;

            string? relation = null;
            if (candidate is FamilyInstance instance)
            {
                try
                {
                    if (instance.FromRoom != null && instance.FromRoom.Id == room.Id) relation = "fromRoom";
                    else if (instance.ToRoom != null && instance.ToRoom.Id == room.Id) relation = "toRoom";
                }
                catch (Exception)
                {
                    // FromRoom/ToRoom are only valid for hosted instances.
                }
            }
            if (relation == null)
            {
                XYZ? point = (candidate.Location as LocationPoint)?.Point;
                if (point == null && candidate.get_BoundingBox(null) is { } candidateBox) point = (candidateBox.Min + candidateBox.Max) / 2;
                if (point != null && Contains(room, point)) relation = "contained";
            }
            if (relation != null) found.Add((candidate, relation));
        }

        var data = new
        {
            roomId = ElementIdCompat.ToInt64(room.Id),
            roomName = room.Name,
            count = found.Count,
            limit,
            truncated = found.Count > limit,
            byCategory = found.GroupBy(f => f.Element.Category!.Name).OrderByDescending(g => g.Count()).Select(g => new { category = g.Key, count = g.Count() }).ToArray(),
            elements = found.Take(limit).Select(f => new { relation = f.Relation, element = RevitModelToolHelpers.DescribeElement(document, f.Element) }).ToArray()
        };
        var warnings = new List<string> { "Elements that bound the room (walls, floors) are not listed as contents; use get_boundary for the room boundary." };
        return RevitInspectionTools.Success(Id, $"Found {found.Count} element(s) in '{room.Name}'.", data, warnings);
    }

    private static bool Contains(SpatialElement room, XYZ point)
    {
        try
        {
            return room switch
            {
                Room r => r.IsPointInRoom(point),
                Space s => s.IsPointInSpace(point),
                _ => false
            };
        }
        catch (Exception)
        {
            return false;
        }
    }
}
