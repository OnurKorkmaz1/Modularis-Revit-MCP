using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

public sealed class GetSheetsTool : IMcpRevitTool
{
    public string Id => McpProtocol.GetSheetsToolId;
    public string Description => McpProtocol.GetSheetsDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = RevitInspectionTools.GetDocument(application, Id);
        if (document == null) return RevitInspectionTools.NoDocument(Id);
        var sheets = new FilteredElementCollector(document).OfClass(typeof(ViewSheet)).Cast<ViewSheet>()
            .OrderBy(sheet => sheet.SheetNumber)
            .Select(sheet => new
            {
                id = ElementIdCompat.ToInt64(sheet.Id),
                number = sheet.SheetNumber,
                name = sheet.Name,
                isPlaceholder = sheet.IsPlaceholder,
                viewports = new FilteredElementCollector(document, sheet.Id).OfClass(typeof(Viewport)).Cast<Viewport>()
                    .Select(viewport => new { id = ElementIdCompat.ToInt64(viewport.Id), viewId = ElementIdCompat.ToInt64(viewport.ViewId), name = viewport.Name }).ToArray(),
                schedules = new FilteredElementCollector(document, sheet.Id).OfClass(typeof(ScheduleSheetInstance)).Cast<ScheduleSheetInstance>()
                    .Select(schedule => new { id = ElementIdCompat.ToInt64(schedule.Id), scheduleId = ElementIdCompat.ToInt64(schedule.ScheduleId) }).ToArray()
            }).ToArray();
        return RevitInspectionTools.Success(Id, $"Returned {sheets.Length} sheets.", new { count = sheets.Length, sheets });
    }
}
