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

public sealed class GetChildrenTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.GetChildrenToolId;
    public string Description => McpProtocol.GetChildrenDescription;
    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = RevitInspectionTools.GetDocument(application, Id);
        if (document == null) return RevitInspectionTools.NoDocument(Id);
        var arguments = JsonSerializer.Deserialize<GetChildrenForElementsArguments>(request.ArgumentsJson, JsonOptions) ?? new GetChildrenForElementsArguments();
        var children = new List<object>();
        foreach (var element in RevitInspectionTools.ElementsByIds(document, arguments.ElementIds ?? Array.Empty<long>()))
        {
            var ids = element.GetDependentElements(null).Select(ElementIdCompat.ToInt64).ToArray();
            children.Add(new { elementId = ElementIdCompat.ToInt64(element.Id), childElementIds = ids, count = ids.Length });
        }
        return RevitInspectionTools.Success(Id, $"Returned dependent elements for {children.Count} element(s).", new { count = children.Count, elements = children });
    }
}
