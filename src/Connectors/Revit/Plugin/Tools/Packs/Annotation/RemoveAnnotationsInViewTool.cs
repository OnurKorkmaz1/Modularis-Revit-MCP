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

public sealed class RemoveAnnotationsInViewTool : IMcpRevitTool, IMcpRevitStatefulSemanticValidator
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.RemoveAnnotationsInViewToolId; public string Description => McpProtocol.RemoveAnnotationsInViewDescription;
    public BridgeResponse Execute(UIApplication app, BridgeRequest request) { var doc = app.ActiveUIDocument?.Document; var uidoc = app.ActiveUIDocument; if (doc == null || uidoc == null) return RevitInspectionTools.NoDocument(Id); var a = JsonSerializer.Deserialize<RemoveAnnotationsInViewArguments>(request.ArgumentsJson, Options) ?? new RemoveAnnotationsInViewArguments(); var view = a.ViewId.HasValue ? doc.GetElement(ElementIdCompat.FromInt64(a.ViewId.Value)) as View : uidoc.ActiveView; if (view == null) return BridgeResponse.Failure(Id, "VIEW_NOT_FOUND", "The requested view was not found."); var ids = new FilteredElementCollector(doc, view.Id).WhereElementIsNotElementType().Where(e => e is Dimension or IndependentTag or TextNote).Select(e => e.Id).ToArray(); if (a.DryRun) return RevitInspectionTools.Success(Id, "Annotation removal previewed.", new { count = ids.Length, dryRun = true }); using var transaction = new Transaction(doc, "Modularis MCP - Remove View Annotations"); transaction.Start(); doc.Delete(ids); transaction.Commit(); return RevitInspectionTools.Success(Id, $"Removed {ids.Length} annotation(s).", new { count = ids.Length, dryRun = false }); }
    public object? CaptureBefore(UIApplication app, BridgeRequest request) { var doc = app.ActiveUIDocument?.Document; var uidoc = app.ActiveUIDocument; if (doc == null || uidoc == null) return Array.Empty<long>(); var a = JsonSerializer.Deserialize<RemoveAnnotationsInViewArguments>(request.ArgumentsJson, Options) ?? new RemoveAnnotationsInViewArguments(); var view = a.ViewId.HasValue ? doc.GetElement(ElementIdCompat.FromInt64(a.ViewId.Value)) as View : uidoc.ActiveView; return view == null ? Array.Empty<long>() : RevitElementPostconditions.CaptureIds(new FilteredElementCollector(doc, view.Id).WhereElementIsNotElementType().Where(element => element is Dimension or IndependentTag or TextNote).Select(element => element.Id)); }
    public IReadOnlyList<ValidationCheckResult> ValidateAfter(UIApplication app, BridgeRequest request, BridgeResponse response, object? beforeState) => RevitElementPostconditions.DeletedElements(app.ActiveUIDocument?.Document, beforeState);
}
