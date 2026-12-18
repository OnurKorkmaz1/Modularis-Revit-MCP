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

public sealed class GetSpacesTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.GetSpacesToolId;
    public string Description => McpProtocol.GetSpacesDescription;
    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = RevitInspectionTools.GetDocument(application, Id);
        if (document == null) return RevitInspectionTools.NoDocument(Id);
        var arguments = JsonSerializer.Deserialize<GetSpacesArguments>(request.ArgumentsJson, JsonOptions) ?? new GetSpacesArguments();
        var limit = RevitInspectionTools.Limit(arguments.Limit);
        var spaces = new FilteredElementCollector(document).OfCategory(BuiltInCategory.OST_MEPSpaces).WhereElementIsNotElementType().Cast<Space>()
            .Where(space => !arguments.LevelId.HasValue || ElementIdCompat.ToInt64(space.LevelId) == arguments.LevelId.Value).Take(limit)
            .Select(space => new { id = ElementIdCompat.ToInt64(space.Id), number = space.Number, name = space.Name, area = space.Area, levelId = ElementIdCompat.ToInt64(space.LevelId), location = space.Location is LocationPoint point ? RevitInspectionTools.Point(point.Point) : null }).ToArray();
        return RevitInspectionTools.Success(Id, $"Returned {spaces.Length} space(s).", new { count = spaces.Length, limit, truncated = spaces.Length >= limit, spaces });
    }
}
