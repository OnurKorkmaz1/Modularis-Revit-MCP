using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Linq;
using System.Diagnostics;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

public sealed class GetElementCountTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.GetElementCountToolId; public string Description => McpProtocol.GetElementCountDescription;
    public BridgeResponse Execute(UIApplication app, BridgeRequest request) { var doc = RevitInspectionTools.GetDocument(app, Id); if (doc == null) return RevitInspectionTools.NoDocument(Id); var a = JsonSerializer.Deserialize<GetElementCountArguments>(request.ArgumentsJson, Options) ?? new GetElementCountArguments(); var count = new FilteredElementCollector(doc).WhereElementIsNotElementType().Count(e => string.IsNullOrWhiteSpace(a.Category) || string.Equals(e.Category?.Name, a.Category, StringComparison.OrdinalIgnoreCase)); return RevitInspectionTools.Success(Id, $"Counted {count} element(s).", new { count, category = a.Category }); }
}
