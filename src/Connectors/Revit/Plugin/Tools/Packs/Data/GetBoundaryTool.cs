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

public sealed class GetBoundaryTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.GetBoundaryToolId;
    public string Description => McpProtocol.GetBoundaryDescription;
    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = RevitInspectionTools.GetDocument(application, Id);
        if (document == null) return RevitInspectionTools.NoDocument(Id);
        var arguments = JsonSerializer.Deserialize<GetBoundaryLinesArguments>(request.ArgumentsJson, JsonOptions) ?? new GetBoundaryLinesArguments();
        var options = new SpatialElementBoundaryOptions();
        var boundaries = new List<object>();
        foreach (var element in RevitInspectionTools.ElementsByIds(document, arguments.ElementIds ?? Array.Empty<long>()).OfType<SpatialElement>())
        {
            var loops = element.GetBoundarySegments(options) ?? new List<IList<BoundarySegment>>();
            boundaries.Add(new { elementId = ElementIdCompat.ToInt64(element.Id), loops = loops.Select(loop => loop.Select(segment => new { start = RevitInspectionTools.Point(segment.GetCurve().GetEndPoint(0)), end = RevitInspectionTools.Point(segment.GetCurve().GetEndPoint(1)), elementId = ElementIdCompat.ToInt64(segment.ElementId) }).ToArray()).ToArray() });
        }
        return RevitInspectionTools.Success(Id, $"Returned boundaries for {boundaries.Count} spatial element(s).", new { count = boundaries.Count, boundaries });
    }
}
