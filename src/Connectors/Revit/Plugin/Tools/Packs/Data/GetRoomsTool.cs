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

public sealed class GetRoomsTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.GetRoomsToolId;
    public string Description => McpProtocol.GetRoomsDescription;
    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = RevitInspectionTools.GetDocument(application, Id);
        if (document == null) return RevitInspectionTools.NoDocument(Id);
        var arguments = JsonSerializer.Deserialize<GetRoomsArguments>(request.ArgumentsJson, JsonOptions) ?? new GetRoomsArguments();
        var limit = RevitInspectionTools.Limit(arguments.Limit);
        var rooms = new FilteredElementCollector(document).OfCategory(BuiltInCategory.OST_Rooms).WhereElementIsNotElementType().Cast<Room>()
            .Where(room => !arguments.LevelId.HasValue || ElementIdCompat.ToInt64(room.LevelId) == arguments.LevelId.Value).Take(limit)
            .Select(room => new { id = ElementIdCompat.ToInt64(room.Id), number = room.Number, name = room.Name, area = room.Area, levelId = ElementIdCompat.ToInt64(room.LevelId), location = room.Location is LocationPoint point ? RevitInspectionTools.Point(point.Point) : null }).ToArray();
        return RevitInspectionTools.Success(Id, $"Returned {rooms.Length} room(s).", new { count = rooms.Length, limit, truncated = rooms.Length >= limit, rooms });
    }
}
