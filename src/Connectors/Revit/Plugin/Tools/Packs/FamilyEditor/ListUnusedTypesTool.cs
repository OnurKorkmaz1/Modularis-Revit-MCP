using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

public sealed class ListUnusedTypesTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.ListUnusedTypesToolId;
    public string Description => McpProtocol.ListUnusedTypesDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = RevitInspectionTools.GetDocument(application, Id);
        if (document == null) return RevitInspectionTools.NoDocument(Id);
        var arguments = JsonSerializer.Deserialize<ListUnusedTypesArguments>(request.ArgumentsJson, JsonOptions) ?? new ListUnusedTypesArguments();
        if (string.IsNullOrWhiteSpace(arguments.Category)) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "category is required.");
        var category = RevitGeometryHelper.FindCategory(document, arguments.Category);
        if (category == null) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", $"Category '{arguments.Category}' was not found.");

        var used = new HashSet<long>();
        foreach (var instance in new FilteredElementCollector(document).OfCategoryId(category.Id).WhereElementIsNotElementType())
        {
            used.Add(ElementIdCompat.ToInt64(instance.GetTypeId()));
            if (instance is Wall wall && wall.IsStackedWall)
            {
                foreach (var memberId in wall.GetStackedWallMemberIds())
                    if (document.GetElement(memberId) is Wall member) used.Add(ElementIdCompat.ToInt64(member.GetTypeId()));
            }
        }

        var types = new FilteredElementCollector(document).OfCategoryId(category.Id).WhereElementIsElementType().Cast<ElementType>().ToList();
        var unused = types.Where(type => !used.Contains(ElementIdCompat.ToInt64(type.Id))).OrderBy(type => type.FamilyName).ThenBy(type => type.Name).ToList();
        var limit = RevitInspectionTools.Limit(arguments.Limit);
        var data = new
        {
            category = category.Name,
            totalTypes = types.Count,
            usedTypes = types.Count - unused.Count,
            unusedCount = unused.Count,
            limit,
            truncated = unused.Count > limit,
            unusedTypes = unused.Take(limit).Select(type => new { id = ElementIdCompat.ToInt64(type.Id), name = type.Name, familyName = type.FamilyName }).ToArray()
        };
        var warnings = new List<string> { "Unused means no placed instance references the type in this document. Types referenced only by other types or by tools outside the model are not detected." };
        return RevitInspectionTools.Success(Id, $"{unused.Count} of {types.Count} type(s) in '{category.Name}' have no placed instances.", data, warnings);
    }
}
