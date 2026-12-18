using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

public sealed class GetElementLocationsTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.GetElementLocationsToolId;
    public string Description => McpProtocol.GetElementLocationsDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = RevitInspectionTools.GetDocument(application, Id);
        if (document == null) return RevitInspectionTools.NoDocument(Id);
        var arguments = JsonSerializer.Deserialize<GetElementLocationsArguments>(request.ArgumentsJson, JsonOptions) ?? new GetElementLocationsArguments();
        var locations = RevitInspectionTools.ElementsByIds(document, arguments.ElementIds ?? Array.Empty<long>()).Select(element => DescribeLocation(document, element)).ToArray();
        return RevitInspectionTools.Success(Id, $"Returned {locations.Length} element location(s).", new { count = locations.Length, locations });
    }

    private static object DescribeLocation(Document document, Element element)
    {
        // Adaptive component instances have no Location; their position is the set of placement points.
        if (element is FamilyInstance instance && AdaptiveComponentInstanceUtils.IsAdaptiveComponentInstance(instance))
        {
            var points = AdaptiveComponentInstanceUtils.GetInstancePlacementPointElementRefIds(instance)
                .Select(id => document.GetElement(id) as ReferencePoint)
                .Where(point => point != null)
                .Select(point => RevitInspectionTools.Point(point!.Position))
                .ToArray();
            return new { elementId = ElementIdCompat.ToInt64(element.Id), type = "AdaptivePoints", points };
        }

        return element.Location switch
        {
            LocationPoint point => new { elementId = ElementIdCompat.ToInt64(element.Id), type = "Point", point = RevitInspectionTools.Point(point.Point), rotation = point.Rotation },
            LocationCurve curve => new { elementId = ElementIdCompat.ToInt64(element.Id), type = "Curve", start = RevitInspectionTools.Point(curve.Curve.GetEndPoint(0)), end = RevitInspectionTools.Point(curve.Curve.GetEndPoint(1)) },
            _ => new { elementId = ElementIdCompat.ToInt64(element.Id), type = "None" }
        };
    }

}
