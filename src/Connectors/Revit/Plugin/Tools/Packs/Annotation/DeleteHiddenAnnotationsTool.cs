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

public sealed class DeleteHiddenAnnotationsTool : IMcpRevitTool, IMcpRevitStatefulSemanticValidator
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.DeleteHiddenAnnotationsToolId; public string Description => McpProtocol.DeleteHiddenAnnotationsDescription;
    public BridgeResponse Execute(UIApplication app, BridgeRequest request)
    {
        var doc = app.ActiveUIDocument?.Document; var uidoc = app.ActiveUIDocument; if (doc == null || uidoc == null) return RevitInspectionTools.NoDocument(Id);
        var args = JsonSerializer.Deserialize<DeleteHiddenAnnotationsArguments>(request.ArgumentsJson, Options) ?? new DeleteHiddenAnnotationsArguments(); var view = args.ViewId.HasValue ? doc.GetElement(ElementIdCompat.FromInt64(args.ViewId.Value)) as View : uidoc.ActiveView;
        if (view == null) return BridgeResponse.Failure(Id, "VIEW_NOT_FOUND", "The requested view was not found.");
        var hidden = new FilteredElementCollector(doc)
            .WhereElementIsNotElementType()
            .Where(element => element.OwnerViewId == view.Id &&
                              element.IsHidden(view) &&
                              element is Dimension or IndependentTag or TextNote or DetailCurve)
            .Select(element => element.Id)
            .ToArray();
        if (args.DryRun) return RevitInspectionTools.Success(Id, "Hidden annotation deletion previewed.", new { count = hidden.Length, dryRun = true });
        using var transaction = new Transaction(doc, "Modularis MCP - Delete Hidden Annotations"); transaction.Start(); doc.Delete(hidden); transaction.Commit();
        return RevitInspectionTools.Success(Id, $"Deleted {hidden.Length} hidden annotation(s).", new { count = hidden.Length, dryRun = false });
    }
    public object? CaptureBefore(UIApplication app, BridgeRequest request) { var doc = app.ActiveUIDocument?.Document; var uidoc = app.ActiveUIDocument; if (doc == null || uidoc == null) return Array.Empty<long>(); var a = JsonSerializer.Deserialize<DeleteHiddenAnnotationsArguments>(request.ArgumentsJson, Options) ?? new DeleteHiddenAnnotationsArguments(); var view = a.ViewId.HasValue ? doc.GetElement(ElementIdCompat.FromInt64(a.ViewId.Value)) as View : uidoc.ActiveView; return view == null ? Array.Empty<long>() : RevitElementPostconditions.CaptureIds(new FilteredElementCollector(doc).WhereElementIsNotElementType().Where(element => element.OwnerViewId == view.Id && element.IsHidden(view) && element is Dimension or IndependentTag or TextNote or DetailCurve).Select(element => element.Id)); }
    public IReadOnlyList<ValidationCheckResult> ValidateAfter(UIApplication app, BridgeRequest request, BridgeResponse response, object? beforeState) => RevitElementPostconditions.DeletedElements(app.ActiveUIDocument?.Document, beforeState);
}
