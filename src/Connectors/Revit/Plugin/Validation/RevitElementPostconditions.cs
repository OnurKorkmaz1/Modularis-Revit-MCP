using Autodesk.Revit.DB;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using Modularis.MCP.Validation;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Validation;

public static class RevitElementPostconditions
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static IReadOnlyList<ValidationCheckResult> CreatedElements(
        Document? document,
        BridgeResponse response,
        Type expectedType,
        long? expectedOwnerViewId = null,
        string? expectedName = null)
    {
        var ids = ExtractElementIds(response.Data);
        var elements = document == null
            ? Array.Empty<Element>()
            : ids.Select(id => document.GetElement(ElementIdCompat.FromInt64(id))).Where(element => element != null).Cast<Element>().ToArray();
        var allExist = ids.Count > 0 && elements.Length == ids.Count;
        var correctType = allExist && elements.All(expectedType.IsInstanceOfType);
        var correctView = !expectedOwnerViewId.HasValue || allExist && elements.All(element =>
            element.OwnerViewId != ElementId.InvalidElementId && ElementIdCompat.ToInt64(element.OwnerViewId) == expectedOwnerViewId.Value);
        var correctName = string.IsNullOrWhiteSpace(expectedName) || allExist && elements.All(element => string.Equals(element.Name, expectedName, StringComparison.OrdinalIgnoreCase));
        return new[]
        {
            Check("created_elements_exist", allExist, allExist ? $"All {ids.Count} created element(s) exist." : "One or more returned element IDs do not exist."),
            Check("created_elements_type", correctType, correctType ? $"Created elements are {expectedType.Name}." : $"One or more created elements are not {expectedType.Name}."),
            Check("created_elements_owner_view", correctView, correctView ? "Created elements belong to the expected view." : "One or more created elements do not belong to the expected view."),
            Check("created_elements_name", correctName, correctName ? "Created element names match the request." : "One or more created element names do not match the request.")
        };
    }

    public static IReadOnlyList<ValidationCheckResult> DeletedElements(Document? document, object? beforeState)
    {
        var ids = beforeState as long[] ?? Array.Empty<long>();
        var deleted = document != null && ids.All(id => document.GetElement(ElementIdCompat.FromInt64(id)) == null);
        return new[]
        {
            Check("target_elements_deleted", deleted,
                deleted ? $"All {ids.Length} captured target element(s) were deleted." : "One or more captured target elements still exist.")
        };
    }

    public static long[] CaptureIds(IEnumerable<ElementId> ids) => ids.Select(ElementIdCompat.ToInt64).Distinct().ToArray();

    private static List<long> ExtractElementIds(object data)
    {
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(data, JsonOptions));
        var ids = new List<long>();
        Collect(json.RootElement, ids);
        return ids.Distinct().ToList();
    }

    private static void Collect(JsonElement element, ICollection<long> ids)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject())
            {
                if ((property.NameEquals("id") || property.NameEquals("tagId") || property.NameEquals("dimensionId")) && property.Value.TryGetInt64(out var id)) ids.Add(id);
                else if ((property.NameEquals("elementIds") || property.NameEquals("tagIds")) && property.Value.ValueKind == JsonValueKind.Array)
                    foreach (var item in property.Value.EnumerateArray()) if (item.TryGetInt64(out var itemId)) ids.Add(itemId);
                else Collect(property.Value, ids);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
            foreach (var item in element.EnumerateArray()) Collect(item, ids);
    }

    private static ValidationCheckResult Check(string code, bool passed, string message) => new()
    {
        Code = code,
        Status = passed ? ValidationStatuses.Passed : ValidationStatuses.Failed,
        Message = message
    };
}
