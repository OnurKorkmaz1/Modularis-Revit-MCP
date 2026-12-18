using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

public sealed class GetTypePropertiesTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private const int MaxTypes = 100;
    public string Id => McpProtocol.GetTypePropertiesToolId;
    public string Description => McpProtocol.GetTypePropertiesDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = RevitInspectionTools.GetDocument(application, Id);
        if (document == null) return RevitInspectionTools.NoDocument(Id);
        var arguments = JsonSerializer.Deserialize<GetTypePropertiesArguments>(request.ArgumentsJson, JsonOptions) ?? new GetTypePropertiesArguments();

        var types = new List<ElementType>();
        foreach (var id in arguments.TypeIds ?? Array.Empty<long>())
            if (document.GetElement(ElementIdCompat.FromInt64(id)) is ElementType type) types.Add(type);
        foreach (var element in RevitInspectionTools.ElementsByIds(document, arguments.ElementIds ?? Array.Empty<long>()))
            if (document.GetElement(element.GetTypeId()) is ElementType type) types.Add(type);
        types = types.DistinctBy(t => ElementIdCompat.ToInt64(t.Id)).ToList();
        if (types.Count == 0) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "Provide typeIds or elementIds that resolve to element types.");

        var warnings = new List<string>();
        if (types.Count > MaxTypes)
        {
            warnings.Add($"Only the first {MaxTypes} types are returned.");
            types = types.Take(MaxTypes).ToList();
        }

        Dictionary<long, int>? counts = null;
        if (arguments.IncludeInstanceCount)
        {
            var wanted = new HashSet<long>(types.Select(t => ElementIdCompat.ToInt64(t.Id)));
            counts = new Dictionary<long, int>();
            foreach (var element in new FilteredElementCollector(document).WhereElementIsNotElementType())
            {
                var typeId = ElementIdCompat.ToInt64(element.GetTypeId());
                if (wanted.Contains(typeId)) counts[typeId] = counts.TryGetValue(typeId, out var n) ? n + 1 : 1;
            }
        }

        var result = types.Select(type =>
        {
            var typeId = ElementIdCompat.ToInt64(type.Id);
            return new
            {
                id = typeId,
                name = type.Name,
                category = type.Category?.Name,
                familyName = type.FamilyName,
                instanceCount = counts == null ? (int?)null : (counts.TryGetValue(typeId, out var count) ? count : 0),
                parameters = arguments.IncludeParameters
                    ? type.Parameters.Cast<Parameter>().Where(p => p.Definition != null).OrderBy(p => p.Definition.Name).Select(RevitModelToolHelpers.DescribeParameter).ToArray()
                    : null
            };
        }).ToArray();
        return RevitInspectionTools.Success(Id, $"Returned properties of {result.Length} type(s).", new { count = result.Length, types = result }, warnings);
    }
}
