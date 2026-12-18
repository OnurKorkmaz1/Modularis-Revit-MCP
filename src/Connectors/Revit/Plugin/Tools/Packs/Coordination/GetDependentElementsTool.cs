using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

public sealed class GetDependentElementsTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.GetDependentElementsToolId;
    public string Description => McpProtocol.GetDependentElementsDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = RevitInspectionTools.GetDocument(application, Id);
        if (document == null) return RevitInspectionTools.NoDocument(Id);
        var arguments = JsonSerializer.Deserialize<GetDependentElementsArguments>(request.ArgumentsJson, JsonOptions) ?? new GetDependentElementsArguments();
        var ids = arguments.ElementIds ?? Array.Empty<long>();
        if (ids.Length == 0) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "Provide at least one element ID.");
        var limit = Math.Clamp(arguments.Limit ?? 100, 1, 1000);

        var results = new List<object>();
        foreach (var element in RevitInspectionTools.ElementsByIds(document, ids.Take(200).ToArray()))
        {
            List<Element> dependents;
            try
            {
                dependents = element.GetDependentElements(null)
                    .Where(id => id != element.Id)
                    .Select(id => document.GetElement(id))
                    .Where(e => e != null)
                    .Where(e => string.IsNullOrWhiteSpace(arguments.Category) || string.Equals(e.Category?.Name, arguments.Category, StringComparison.OrdinalIgnoreCase))
                    .ToList();
            }
            catch (Exception)
            {
                dependents = new List<Element>();
            }
            results.Add(new
            {
                elementId = ElementIdCompat.ToInt64(element.Id),
                count = dependents.Count,
                truncated = dependents.Count > limit,
                byCategory = dependents.GroupBy(d => d.Category?.Name ?? "(none)").OrderByDescending(g => g.Count()).Select(g => new { category = g.Key, count = g.Count() }).ToArray(),
                dependents = dependents.Take(limit).Select(d => RevitModelToolHelpers.DescribeElement(document, d)).ToArray()
            });
        }
        return RevitInspectionTools.Success(Id, $"Returned dependents for {results.Count} element(s).", new { count = results.Count, elements = results });
    }
}
