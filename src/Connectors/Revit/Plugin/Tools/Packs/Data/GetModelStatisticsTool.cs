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

public sealed class GetModelStatisticsTool : IMcpRevitTool
{
    public string Id => McpProtocol.GetModelStatisticsToolId;
    public string Description => McpProtocol.GetModelStatisticsDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = RevitInspectionTools.GetDocument(application, Id);
        if (document == null) return RevitInspectionTools.NoDocument(Id);
        var elements = new FilteredElementCollector(document).WhereElementIsNotElementType().ToElements();
        var byCategory = elements.GroupBy(element => element.Category?.Name ?? "<No Category>")
            .OrderByDescending(group => group.Count())
            .Select(group => new { category = group.Key, count = group.Count() }).ToArray();
        var views = new FilteredElementCollector(document).OfClass(typeof(View)).GetElementCount();
        var families = new FilteredElementCollector(document).OfClass(typeof(Family)).GetElementCount();
        var sheets = new FilteredElementCollector(document).OfClass(typeof(ViewSheet)).GetElementCount();
        return RevitInspectionTools.Success(Id, "Model statistics returned.", new { elementCount = elements.Count, categoryCount = byCategory.Length, viewCount = views, familyCount = families, sheetCount = sheets, warningCount = document.GetWarnings().Count, byCategory });
    }
}
