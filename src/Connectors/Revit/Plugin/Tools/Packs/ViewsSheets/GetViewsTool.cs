using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

public sealed class GetViewsTool : IMcpRevitTool
{
    public string Id => McpProtocol.GetViewsToolId;
    public string Description => McpProtocol.GetViewsDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = RevitInspectionTools.GetDocument(application, Id);
        if (document == null) return RevitInspectionTools.NoDocument(Id);
        var views = new FilteredElementCollector(document).OfClass(typeof(View)).Cast<View>()
            .Where(view => !view.IsTemplate)
            .OrderBy(view => view.Name)
            .Select(view => new
            {
                id = ElementIdCompat.ToInt64(view.Id),
                uniqueId = view.UniqueId,
                name = view.Name,
                viewType = view.ViewType.ToString(),
                levelId = RevitModelToolHelpers.GetLevelId(view),
                isDependent = view.GetPrimaryViewId() != ElementId.InvalidElementId,
                scale = view.Scale
            }).ToArray();
        return RevitInspectionTools.Success(Id, $"Returned {views.Length} views.", new { count = views.Length, views });
    }
}
