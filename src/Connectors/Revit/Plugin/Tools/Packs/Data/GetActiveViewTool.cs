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

public sealed class GetActiveViewTool : IMcpRevitTool
{
    public string Id => McpProtocol.GetActiveViewToolId;
    public string Description => McpProtocol.GetActiveViewDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = application.ActiveUIDocument?.Document;
        var view = application.ActiveUIDocument?.ActiveView;
        if (document == null || view == null) return BridgeResponse.Failure(Id, "NO_ACTIVE_DOCUMENT", "There is no active Revit view.");

        return new BridgeResponse
        {
            Success = true,
            Tool = Id,
            Summary = $"Active view is '{view.Name}'.",
            Data = new
            {
                id = ElementIdCompat.ToInt64(view.Id),
                uniqueId = view.UniqueId,
                name = view.Name,
                viewType = view.ViewType.ToString(),
                isTemplate = view.IsTemplate,
                levelId = RevitModelToolHelpers.GetLevelId(view),
                detailLevel = view.DetailLevel.ToString(),
                discipline = view.Discipline.ToString()
            }
        };
    }
}
