using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

public sealed class GetInterferenceCandidatesTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.GetInterferenceCandidatesToolId;
    public string Description => McpProtocol.GetInterferenceCandidatesDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = RevitInspectionTools.GetDocument(application, Id);
        if (document == null) return RevitInspectionTools.NoDocument(Id);
        var arguments = JsonSerializer.Deserialize<GetInterferenceCandidatesArguments>(request.ArgumentsJson, JsonOptions) ?? new GetInterferenceCandidatesArguments();
        var limit = RevitInspectionTools.Limit(arguments.Limit);
        var elements = new FilteredElementCollector(document).WhereElementIsNotElementType()
            .Where(element => string.IsNullOrWhiteSpace(arguments.Category) || string.Equals(element.Category?.Name, arguments.Category, StringComparison.OrdinalIgnoreCase))
            .Select(element => new { element, box = element.get_BoundingBox(null) })
            .Where(item => item.box != null).Take(500).ToArray();
        var candidates = elements.SelectMany((left, index) => elements.Skip(index + 1)
                .Where(right => Intersects(left.box!, right.box!))
                .Select(right => new { first = RevitModelToolHelpers.DescribeElement(document, left.element), second = RevitModelToolHelpers.DescribeElement(document, right.element) }))
            .Take(limit).ToArray();
        return RevitInspectionTools.Success(Id, $"Returned {candidates.Length} interference candidate(s).", new { count = candidates.Length, limit, truncated = candidates.Length >= limit, candidates });
    }

    private static bool Intersects(BoundingBoxXYZ left, BoundingBoxXYZ right) =>
        left.Min.X <= right.Max.X && left.Max.X >= right.Min.X &&
        left.Min.Y <= right.Max.Y && left.Max.Y >= right.Min.Y &&
        left.Min.Z <= right.Max.Z && left.Max.Z >= right.Min.Z;

}
