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

public sealed class GetViewFiltersTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.GetViewFiltersToolId;
    public string Description => McpProtocol.GetViewFiltersDescription;
    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = RevitInspectionTools.GetDocument(application, Id);
        var activeView = application.ActiveUIDocument?.ActiveView;
        if (document == null || activeView == null) return RevitInspectionTools.NoDocument(Id);
        var arguments = JsonSerializer.Deserialize<GetViewFiltersArguments>(request.ArgumentsJson, JsonOptions) ?? new GetViewFiltersArguments();
        var views = arguments.ViewIds != null && arguments.ViewIds.Length > 0
            ? arguments.ViewIds.Select(id => document.GetElement(ElementIdCompat.FromInt64(id))).OfType<View>()
            : new[] { activeView };
        var result = views.Select(view => new { viewId = ElementIdCompat.ToInt64(view.Id), viewName = view.Name, filters = view.GetFilters().Select(id => new { id = ElementIdCompat.ToInt64(id), name = document.GetElement(id)?.Name, visible = view.GetFilterVisibility(id) }).ToArray() }).ToArray();
        return RevitInspectionTools.Success(Id, $"Returned filters for {result.Length} view(s).", new { count = result.Length, views = result });
    }
}
