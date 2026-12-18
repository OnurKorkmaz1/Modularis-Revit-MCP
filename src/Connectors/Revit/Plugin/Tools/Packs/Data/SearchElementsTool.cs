using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Linq;
using System.Diagnostics;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

public sealed class SearchElementsTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.SearchElementsToolId; public string Description => McpProtocol.SearchElementsDescription;
    public BridgeResponse Execute(UIApplication app, BridgeRequest request) { var doc = RevitInspectionTools.GetDocument(app, Id); if (doc == null) return RevitInspectionTools.NoDocument(Id); var a = JsonSerializer.Deserialize<SearchElementsArguments>(request.ArgumentsJson, Options) ?? new SearchElementsArguments(); if (string.IsNullOrWhiteSpace(a.Query)) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "query is required."); var results = new FilteredElementCollector(doc).WhereElementIsNotElementType().Where(e => string.IsNullOrWhiteSpace(a.Category) || string.Equals(e.Category?.Name, a.Category, StringComparison.OrdinalIgnoreCase)).Where(e => Match(e, a.Query)).Take(RevitInspectionTools.Limit(a.Limit)).Select(e => RevitModelToolHelpers.DescribeElement(doc, e)).ToArray(); return RevitInspectionTools.Success(Id, $"Returned {results.Length} matching element(s).", new { count = results.Length, elements = results }); }
    private static bool Match(Element e, string q) => new[] { e.Name, RevitModelToolHelpers.GetFamilyName(e), RevitModelToolHelpers.GetParameterDisplayValue(e, "Mark"), RevitModelToolHelpers.GetParameterDisplayValue(e, "Comments") }.Any(v => v?.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0);
}
