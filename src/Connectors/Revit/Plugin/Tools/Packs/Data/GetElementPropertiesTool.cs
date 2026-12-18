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

public sealed class GetElementPropertiesTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.GetElementPropertiesToolId;
    public string Description => McpProtocol.GetElementPropertiesDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = application.ActiveUIDocument?.Document;
        if (document == null) return BridgeResponse.Failure(Id, "NO_ACTIVE_DOCUMENT", "There is no active Revit document.");

        var arguments = JsonSerializer.Deserialize<GetElementPropertiesArguments>(request.ArgumentsJson, JsonOptions) ?? new GetElementPropertiesArguments();
        if (arguments.ElementIds == null || arguments.ElementIds.Length == 0)
            return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "elementIds must contain at least one Revit element ID.");

        var elements = new List<object>();
        var warnings = new List<string>();
        foreach (var elementId in arguments.ElementIds.Distinct())
        {
            var element = document.GetElement(ElementIdCompat.FromInt64(elementId));
            if (element == null)
            {
                warnings.Add($"Element {elementId} was not found.");
                continue;
            }

            var parameters = element.Parameters.Cast<Parameter>()
                .Where(parameter => parameter.Definition != null)
                .Select(RevitModelToolHelpers.DescribeParameter)
                .ToArray();
            elements.Add(new { element = RevitModelToolHelpers.DescribeElement(document, element), parameters });
        }

        return new BridgeResponse { Success = true, Tool = Id, Summary = $"Returned properties for {elements.Count} element(s).", Data = new { count = elements.Count, elements }, Warnings = warnings };
    }

}
