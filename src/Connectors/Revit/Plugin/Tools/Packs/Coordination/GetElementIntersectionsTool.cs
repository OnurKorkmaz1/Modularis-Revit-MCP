using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

public sealed class GetElementIntersectionsTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private const int VolumeLimit = 20;
    public string Id => McpProtocol.GetElementIntersectionsToolId;
    public string Description => McpProtocol.GetElementIntersectionsDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = RevitInspectionTools.GetDocument(application, Id);
        if (document == null) return RevitInspectionTools.NoDocument(Id);
        var arguments = JsonSerializer.Deserialize<GetElementIntersectionsArguments>(request.ArgumentsJson, JsonOptions) ?? new GetElementIntersectionsArguments();
        var element = arguments.ElementId > 0 ? document.GetElement(ElementIdCompat.FromInt64(arguments.ElementId)) : null;
        if (element == null) return BridgeResponse.Failure(Id, "ELEMENT_NOT_FOUND", $"Element {arguments.ElementId} was not found.");

        List<Element> hits;
        try
        {
            var filter = new ElementIntersectsElementFilter(element);
            hits = new FilteredElementCollector(document)
                .WhereElementIsNotElementType()
                .Excluding(new List<ElementId> { element.Id })
                .WherePasses(filter)
                .Where(e => string.IsNullOrWhiteSpace(arguments.Category) || string.Equals(e.Category?.Name, arguments.Category, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }
        catch (Exception ex)
        {
            return BridgeResponse.Failure(Id, "UNSUPPORTED", $"Element {arguments.ElementId} cannot be used for an intersection test: {ex.Message}");
        }

        var limit = RevitInspectionTools.Limit(arguments.Limit);
        var warnings = new List<string>();
        List<Solid>? sourceSolids = arguments.IncludeVolume ? RevitGeometryHelper.Read(element).Solids : null;
        var listed = hits.Take(limit).Select((hit, index) =>
        {
            double? volume = null;
            if (sourceSolids != null && index < VolumeLimit && sourceSolids.Count > 0)
                volume = RevitGeometryHelper.IntersectionVolume(sourceSolids, RevitGeometryHelper.Read(hit).Solids) * RevitGeometryHelper.CubicFeetToCubicMeters;
            return new { element = RevitModelToolHelpers.DescribeElement(document, hit), intersectionVolumeM3 = volume };
        }).ToArray();
        if (arguments.IncludeVolume && hits.Count > VolumeLimit) warnings.Add($"Intersection volume is computed for the first {VolumeLimit} results only.");

        var data = new
        {
            elementId = arguments.ElementId,
            count = hits.Count,
            limit,
            truncated = hits.Count > limit,
            byCategory = hits.GroupBy(h => h.Category?.Name ?? "(none)").OrderByDescending(g => g.Count()).Select(g => new { category = g.Key, count = g.Count() }).ToArray(),
            intersections = listed
        };
        return RevitInspectionTools.Success(Id, $"Found {hits.Count} element(s) intersecting element {arguments.ElementId}.", data, warnings);
    }
}
