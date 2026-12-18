using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

public sealed class GetBoundingBoxesTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.GetBoundingBoxesToolId;
    public string Description => McpProtocol.GetBoundingBoxesDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = RevitInspectionTools.GetDocument(application, Id);
        if (document == null) return RevitInspectionTools.NoDocument(Id);
        var arguments = JsonSerializer.Deserialize<GetBoundingBoxesArguments>(request.ArgumentsJson, JsonOptions) ?? new GetBoundingBoxesArguments();
        var boxes = RevitInspectionTools.ElementsByIds(document, arguments.ElementIds ?? Array.Empty<long>()).Select(element => new { elementId = ElementIdCompat.ToInt64(element.Id), boundingBox = RevitInspectionTools.BoundingBox(element.get_BoundingBox(null)) }).ToArray();
        return RevitInspectionTools.Success(Id, $"Returned {boxes.Length} bounding box(es).", new { count = boxes.Length, boxes });
    }

}
