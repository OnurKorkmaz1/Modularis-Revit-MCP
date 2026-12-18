using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

public sealed class QueryElementsTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.QueryElementsToolId;
    public string Description => McpProtocol.QueryElementsDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = application.ActiveUIDocument?.Document;
        if (document == null) return BridgeResponse.Failure(Id, "NO_ACTIVE_DOCUMENT", "There is no active Revit document.");

        var arguments = JsonSerializer.Deserialize<QueryElementsArguments>(request.ArgumentsJson, JsonOptions) ?? new QueryElementsArguments();
        var limit = Math.Clamp(arguments.Limit ?? 100, 1, 500);
        var collector = new FilteredElementCollector(document).WhereElementIsNotElementType();
        var results = new List<object>(limit);

        foreach (var element in collector)
        {
            if (arguments.LevelId.HasValue && RevitModelToolHelpers.GetLevelId(element) != arguments.LevelId) continue;
            if (!RevitModelToolHelpers.Matches(element, arguments.Category, arguments.Family, arguments.Type,
                    arguments.ParameterName, arguments.ParameterValue, arguments.Name)) continue;

            results.Add(RevitModelToolHelpers.DescribeElement(document, element));
            if (results.Count >= limit) break;
        }

        return new BridgeResponse
        {
            Success = true,
            Tool = Id,
            Summary = $"Returned {results.Count} element(s).",
            Data = new { count = results.Count, limit, truncated = results.Count >= limit, elements = results }
        };
    }

}
