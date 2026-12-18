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

public sealed class HideElementsTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.HideElementsToolId;
    public string Description => McpProtocol.HideElementsDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var uidocument = application.ActiveUIDocument;
        if (uidocument == null) return RevitInspectionTools.NoDocument(Id);
        var document = uidocument.Document;
        if (document.IsFamilyDocument) return BridgeResponse.Failure(Id, "ACTIVE_DOCUMENT_IS_FAMILY", "This tool works on the active project.");
        var args = JsonSerializer.Deserialize<HideElementsArguments>(string.IsNullOrWhiteSpace(request.ArgumentsJson) ? "{}" : request.ArgumentsJson, JsonOptions) ?? new HideElementsArguments();
        var view = ViewToolHelpers.ResolveView(uidocument, args.ViewId, out var failure, Id);
        if (view == null) return failure!;
        var ids = ViewToolHelpers.ExistingIds(document, args.ElementIds);
        var notFound = new List<string>();
        var categories = ViewToolHelpers.FindCategories(document, args.Categories, notFound);
        if (ids.Count == 0 && categories.Count == 0) return BridgeResponse.Failure(Id, "ELEMENT_NOT_FOUND", "No valid element IDs or categories were provided.");
        var warnings = notFound.Select(n => $"Category '{n}' was not found.").ToList();
        int changed = 0, skipped = 0;
        using var transaction = new Transaction(document, "Modularis MCP - Hide");
        transaction.Start();
        try
        {
            var usable = ids.Where(id => document.GetElement(id)!.CanBeHidden(view)).ToList();
            skipped += ids.Count - usable.Count;
            if (usable.Count > 0) { view.HideElements(usable); changed += usable.Count; }
            foreach (var category in categories)
            {
                if (!view.CanCategoryBeHidden(category.Id)) { skipped++; warnings.Add($"Category '{category.Name}' cannot be hidden in this view."); continue; }
                view.SetCategoryHidden(category.Id, true);
                changed++;
            }
        }
        catch (Exception exception) { transaction.RollBack(); return BridgeResponse.Failure(Id, "VIEW_CHANGE_FAILED", exception.Message); }
        transaction.Commit();
        return RevitInspectionTools.Success(Id, $"Hid {changed} item(s) in view '{view.Name}'.", new { view = ViewToolHelpers.ViewInfo(view), changed, skipped }, warnings);
    }
}
