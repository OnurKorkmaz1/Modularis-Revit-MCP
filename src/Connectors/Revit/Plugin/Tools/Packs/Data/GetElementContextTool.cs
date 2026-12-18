using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

public sealed class GetElementContextTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.GetElementContextToolId;
    public string Description => McpProtocol.GetElementContextDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var arguments = JsonSerializer.Deserialize<GetElementContextArguments>(request.ArgumentsJson, JsonOptions) ?? new GetElementContextArguments();
        if (arguments.ElementId <= 0)
            return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "elementId must be a positive Revit element ID.");

        var elementIdsJson = JsonSerializer.Serialize(new { elementIds = new[] { arguments.ElementId } }, JsonOptions);
        var nestedRequest = new BridgeRequest { ArgumentsJson = elementIdsJson };
        var responses = new Dictionary<string, BridgeResponse>
        {
            ["properties"] = new GetElementPropertiesTool().Execute(application, nestedRequest),
            ["location"] = new GetElementLocationsTool().Execute(application, nestedRequest),
            ["boundingBox"] = new GetBoundingBoxesTool().Execute(application, nestedRequest),
            ["hosts"] = new GetHostsTool().Execute(application, nestedRequest),
            ["children"] = new GetChildrenTool().Execute(application, nestedRequest),
            ["materialLayers"] = new GetMaterialLayersTool().Execute(application, nestedRequest)
        };

        if (!responses["properties"].Success)
            return BridgeResponse.Failure(Id, "ELEMENT_NOT_FOUND", "The requested Revit element was not found.");

        var warnings = responses.Where(item => !item.Value.Success)
            .Select(item => $"{item.Key}: {item.Value.Summary}")
            .ToList();
        var data = new
        {
            schemaVersion = 1,
            capturedUtc = DateTime.UtcNow,
            elementId = arguments.ElementId,
            properties = responses["properties"].Data,
            location = responses["location"].Data,
            boundingBox = responses["boundingBox"].Data,
            hosts = responses["hosts"].Data,
            children = responses["children"].Data,
            materialLayers = responses["materialLayers"].Data
        };

        return RevitInspectionTools.Success(Id, $"Captured context for element {arguments.ElementId}.", data, warnings);
    }

}
