using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Modularis.MCP.Validation;
using Modularis.Revit.Mcp.Validation;

namespace Modularis.Revit.Mcp.Tools;

public sealed class FindUntaggedElementsTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.FindUntaggedElementsToolId; public string Description => McpProtocol.FindUntaggedElementsDescription;
    public BridgeResponse Execute(UIApplication app, BridgeRequest request) { var doc = app.ActiveUIDocument?.Document; var uidoc = app.ActiveUIDocument; if (doc == null || uidoc == null) return RevitInspectionTools.NoDocument(Id); var a = JsonSerializer.Deserialize<FindUntaggedElementsArguments>(request.ArgumentsJson, Options) ?? new FindUntaggedElementsArguments(); var view = a.ViewId.HasValue ? doc.GetElement(ElementIdCompat.FromInt64(a.ViewId.Value)) as View : uidoc.ActiveView; if (view == null) return BridgeResponse.Failure(Id, "VIEW_NOT_FOUND", "The requested view was not found."); var tagged = new FilteredElementCollector(doc, view.Id).OfClass(typeof(IndependentTag)).Cast<IndependentTag>().SelectMany(tag => tag.GetTaggedLocalElementIds()).ToHashSet(); var elements = new FilteredElementCollector(doc, view.Id).WhereElementIsNotElementType().Where(e => a.Categories.Length == 0 || a.Categories.Any(c => string.Equals(c, e.Category?.Name, StringComparison.OrdinalIgnoreCase))).Where(e => e.Category != null && e is not IndependentTag && !tagged.Contains(e.Id)).Take(RevitInspectionTools.Limit(a.Limit)).Select(e => RevitModelToolHelpers.DescribeElement(doc, e)).ToArray(); return RevitInspectionTools.Success(Id, $"Returned {elements.Length} untagged element(s).", new { viewId = ElementIdCompat.ToInt64(view.Id), count = elements.Length, elements }); }
}
