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

public sealed class FindMatchingTypesTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.FindMatchingTypesToolId;
    public string Description => McpProtocol.FindMatchingTypesDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = RevitInspectionTools.GetDocument(application, Id);
        if (document == null) return RevitInspectionTools.NoDocument(Id);
        var arguments = JsonSerializer.Deserialize<FindMatchingTypesArguments>(request.ArgumentsJson, JsonOptions) ?? new FindMatchingTypesArguments();
        if (string.IsNullOrWhiteSpace(arguments.Category)) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "category is required.");
        var category = RevitGeometryHelper.FindCategory(document, arguments.Category);
        if (category == null) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", $"Category '{arguments.Category}' was not found.");

        var filters = arguments.Parameters ?? Array.Empty<TypeParameterFilterArguments>();
        var limit = Math.Clamp(arguments.Limit ?? 50, 1, 500);
        var matches = new List<object>();
        var total = 0;
        foreach (var type in new FilteredElementCollector(document).OfCategoryId(category.Id).WhereElementIsElementType().Cast<ElementType>())
        {
            if (!string.IsNullOrWhiteSpace(arguments.FamilyName) && type.FamilyName?.IndexOf(arguments.FamilyName, StringComparison.OrdinalIgnoreCase) < 0) continue;
            if (!string.IsNullOrWhiteSpace(arguments.NameContains) && type.Name.IndexOf(arguments.NameContains, StringComparison.OrdinalIgnoreCase) < 0) continue;
            if (!filters.All(filter => Satisfies(document, type, filter))) continue;
            total++;
            if (matches.Count < limit)
                matches.Add(new { id = ElementIdCompat.ToInt64(type.Id), name = type.Name, familyName = type.FamilyName, category = type.Category?.Name });
        }
        return RevitInspectionTools.Success(Id, $"Found {total} matching type(s) in '{category.Name}'.", new { category = category.Name, count = total, limit, truncated = total > matches.Count, types = matches });
    }

    private static bool Satisfies(Document document, ElementType type, TypeParameterFilterArguments filter)
    {
        if (string.IsNullOrWhiteSpace(filter.Name)) return true;
        var parameter = type.Parameters.Cast<Parameter>().FirstOrDefault(p => string.Equals(p.Definition?.Name, filter.Name, StringComparison.OrdinalIgnoreCase));
        if (parameter == null) return false;
        var tolerance = filter.Tolerance ?? 1.0;
        var hasNumber = double.TryParse(filter.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var expected);
        switch (parameter.StorageType)
        {
            case StorageType.Double:
                if (hasNumber)
                {
                    var isLength = parameter.Definition.GetDataType() == SpecTypeId.Length;
                    var actual = isLength ? parameter.AsDouble() * RevitGeometryHelper.FeetToMillimeters : parameter.AsDouble();
                    return Math.Abs(actual - expected) <= tolerance;
                }
                return Contains(parameter.AsValueString(), filter.Value);
            case StorageType.Integer:
                return hasNumber ? parameter.AsInteger() == (int)Math.Round(expected) || Contains(parameter.AsValueString(), filter.Value) : Contains(parameter.AsValueString(), filter.Value);
            case StorageType.String:
                return Contains(parameter.AsString(), filter.Value);
            case StorageType.ElementId:
                return Contains(document.GetElement(parameter.AsElementId())?.Name ?? parameter.AsValueString(), filter.Value);
            default:
                return false;
        }
    }

    private static bool Contains(string? value, string search) => value != null && value.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;
}
