using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

public sealed class GetElementsInViewTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.GetElementsInViewToolId;
    public string Description => McpProtocol.GetElementsInViewDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = RevitInspectionTools.GetDocument(application, Id);
        var activeView = application.ActiveUIDocument?.ActiveView;
        if (document == null || activeView == null) return RevitInspectionTools.NoDocument(Id);
        var arguments = JsonSerializer.Deserialize<GetElementsInViewArguments>(request.ArgumentsJson, JsonOptions) ?? new GetElementsInViewArguments();
        var view = arguments.ViewId.HasValue ? document.GetElement(ElementIdCompat.FromInt64(arguments.ViewId.Value)) as View : activeView;
        if (view == null) return BridgeResponse.Failure(Id, "ELEMENT_NOT_FOUND", "The requested view was not found.");
        var limit = RevitInspectionTools.Limit(arguments.Limit);
        var elements = new FilteredElementCollector(document, view.Id).WhereElementIsNotElementType().Take(limit)
            .Select(element => RevitModelToolHelpers.DescribeElement(document, element)).ToArray();
        return RevitInspectionTools.Success(Id, $"Returned {elements.Length} element(s) from view '{view.Name}'.", new { viewId = ElementIdCompat.ToInt64(view.Id), viewName = view.Name, count = elements.Length, limit, truncated = elements.Length >= limit, elements });
    }

}
