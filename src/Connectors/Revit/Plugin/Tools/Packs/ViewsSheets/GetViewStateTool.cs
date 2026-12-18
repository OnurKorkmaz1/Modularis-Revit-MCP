using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Compatibility;
using Modularis.Revit.Mcp.Contracts;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

public sealed class GetViewStateTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.GetViewStateToolId;
    public string Description => McpProtocol.GetViewStateDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var uidocument = application.ActiveUIDocument;
        if (uidocument == null) return RevitInspectionTools.NoDocument(Id);
        var document = uidocument.Document;
        if (document.IsFamilyDocument) return BridgeResponse.Failure(Id, "ACTIVE_DOCUMENT_IS_FAMILY", "This tool works on the active project.");
        var args = JsonSerializer.Deserialize<GetViewStateArguments>(string.IsNullOrWhiteSpace(request.ArgumentsJson) ? "{}" : request.ArgumentsJson, JsonOptions) ?? new GetViewStateArguments();
        var view = ViewToolHelpers.ResolveView(uidocument, args.ViewId, out var failure, Id);
        if (view == null) return failure!;
        var hiddenCategories = new List<string>();
        foreach (Category category in document.Settings.Categories)
        {
            try { if (view.CanCategoryBeHidden(category.Id) && view.GetCategoryHidden(category.Id)) hiddenCategories.Add(category.Name); }
            catch (Exception) { /* category does not take visibility control in this view */ }
        }
        object? sectionBox = null;
        if (view is View3D view3D)
        {
            var box = view3D.GetSectionBox();
            sectionBox = new
            {
                active = view3D.IsSectionBoxActive,
                minMm = new[] { box.Min.X * ViewToolHelpers.FeetToMm, box.Min.Y * ViewToolHelpers.FeetToMm, box.Min.Z * ViewToolHelpers.FeetToMm },
                maxMm = new[] { box.Max.X * ViewToolHelpers.FeetToMm, box.Max.Y * ViewToolHelpers.FeetToMm, box.Max.Z * ViewToolHelpers.FeetToMm }
            };
        }
        return RevitInspectionTools.Success(Id, $"State of view '{view.Name}'.", new
        {
            view = ViewToolHelpers.ViewInfo(view),
            displayStyle = view.DisplayStyle.ToString(),
            detailLevel = view.DetailLevel.ToString(),
            scale = view.Scale,
            templateViewId = ElementIdCompat.ToInt64(view.ViewTemplateId),
            temporaryIsolate = view.IsInTemporaryViewMode(TemporaryViewMode.TemporaryHideIsolate),
            cropBoxActive = view.CropBoxActive,
            sectionBox,
            filterCount = view.GetFilters().Count,
            hiddenCategories
        });
    }
}
