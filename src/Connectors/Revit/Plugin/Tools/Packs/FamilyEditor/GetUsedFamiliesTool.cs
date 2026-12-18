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

public sealed class GetUsedFamiliesTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.GetUsedFamiliesToolId;
    public string Description => McpProtocol.GetUsedFamiliesDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = RevitInspectionTools.GetDocument(application, Id);
        if (document == null) return RevitInspectionTools.NoDocument(Id);
        var arguments = JsonSerializer.Deserialize<GetUsedFamiliesByCategoryArguments>(request.ArgumentsJson, JsonOptions) ?? new GetUsedFamiliesByCategoryArguments();
        if (string.IsNullOrWhiteSpace(arguments.Category)) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "category is required.");
        var limit = RevitInspectionTools.Limit(arguments.Limit);
        var families = new FilteredElementCollector(document).WhereElementIsNotElementType()
            .Where(element => string.Equals(element.Category?.Name, arguments.Category, StringComparison.OrdinalIgnoreCase))
            .Select(element => RevitModelToolHelpers.GetFamilyName(element))
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .GroupBy(name => name!, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(group => group.Count()).Take(limit)
            .Select(group => new { familyName = group.Key, instanceCount = group.Count() }).ToArray();
        return RevitInspectionTools.Success(Id, $"Returned {families.Length} used families in {arguments.Category}.", new { category = arguments.Category, count = families.Length, families });
    }

}
