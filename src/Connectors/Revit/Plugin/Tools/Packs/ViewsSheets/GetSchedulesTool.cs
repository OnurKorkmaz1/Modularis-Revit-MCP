using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

public sealed class GetSchedulesTool : IMcpRevitTool
{
    public string Id => McpProtocol.GetSchedulesToolId;
    public string Description => McpProtocol.GetSchedulesDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = RevitInspectionTools.GetDocument(application, Id);
        if (document == null) return RevitInspectionTools.NoDocument(Id);
        var schedules = new FilteredElementCollector(document).OfClass(typeof(ViewSchedule)).Cast<ViewSchedule>()
            .Where(schedule => !schedule.IsTemplate)
            .OrderBy(schedule => schedule.Name)
            .Select(schedule => new
            {
                id = ElementIdCompat.ToInt64(schedule.Id),
                name = schedule.Name,
                isKeySchedule = schedule.Definition.IsKeySchedule,
                isMaterialTakeoff = schedule.Definition.IsMaterialTakeoff,
                fields = Enumerable.Range(0, schedule.Definition.GetFieldCount())
                    .Select(index => schedule.Definition.GetField(index))
                    .Where(field => !field.IsHidden)
                    .Select(field => new { fieldId = field.FieldId.IntegerValue, name = field.GetName(), parameterId = ElementIdCompat.ToInt64(field.ParameterId) })
                    .ToArray()
            }).ToArray();
        return RevitInspectionTools.Success(Id, $"Returned {schedules.Length} schedules.", new { count = schedules.Length, schedules });
    }
}
