using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using Modularis.Revit.Mcp.Bridge;
using System.Globalization;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

public sealed class GetViewportsTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.GetViewportsToolId;
    public string Description => McpProtocol.GetViewportsDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var uidocument = application.ActiveUIDocument;
        var document = uidocument?.Document;
        if (document == null || uidocument == null) return RevitInspectionTools.NoDocument(Id);
        var arguments = JsonSerializer.Deserialize<GetViewportsArguments>(request.ArgumentsJson, JsonOptions) ?? new GetViewportsArguments();
        var sheets = arguments.SheetIds.Length == 0
            ? new FilteredElementCollector(document).OfClass(typeof(ViewSheet)).Cast<ViewSheet>()
            : RevitInspectionTools.ElementsByIds(document, arguments.SheetIds).OfType<ViewSheet>();
        var viewports = sheets.SelectMany(sheet => sheet.GetAllViewports().Select(viewportId => document.GetElement(viewportId)).OfType<Viewport>().Select(viewport => new
        {
            id = ElementIdCompat.ToInt64(viewport.Id),
            sheetId = ElementIdCompat.ToInt64(sheet.Id),
            sheetNumber = sheet.SheetNumber,
            viewId = ElementIdCompat.ToInt64(viewport.ViewId),
            viewName = document.GetElement(viewport.ViewId)?.Name,
            center = new { x = viewport.GetBoxCenter().X, y = viewport.GetBoxCenter().Y }
        })).ToArray();
        return McpToolResponse.Success(Id, $"Returned {viewports.Length} viewport(s).", new { count = viewports.Length, viewports });
    }

}
