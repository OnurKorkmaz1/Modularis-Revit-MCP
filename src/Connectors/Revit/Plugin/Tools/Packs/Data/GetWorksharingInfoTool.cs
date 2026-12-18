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

public sealed class GetWorksharingInfoTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.GetWorksharingInfoToolId;
    public string Description => McpProtocol.GetWorksharingInfoDescription;
    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = RevitInspectionTools.GetDocument(application, Id);
        if (document == null) return RevitInspectionTools.NoDocument(Id);
        if (!document.IsWorkshared) return RevitInspectionTools.Success(Id, "The document is not workshared.", new { isWorkshared = false, elements = Array.Empty<object>() });
        var arguments = JsonSerializer.Deserialize<GetWorksharingInformationArguments>(request.ArgumentsJson, JsonOptions) ?? new GetWorksharingInformationArguments();
        var results = new List<object>();
        foreach (var element in RevitInspectionTools.ElementsByIds(document, arguments.ElementIds ?? Array.Empty<long>()))
        {
            try
            {
                var info = WorksharingUtils.GetWorksharingTooltipInfo(document, element.Id);
                results.Add(new { elementId = ElementIdCompat.ToInt64(element.Id), creator = info.Creator, owner = info.Owner, lastChangedBy = info.LastChangedBy });
            }
            catch (Exception exception) { results.Add(new { elementId = ElementIdCompat.ToInt64(element.Id), error = exception.Message }); }
        }
        return RevitInspectionTools.Success(Id, $"Returned worksharing information for {results.Count} element(s).", new { isWorkshared = true, count = results.Count, elements = results });
    }
}
