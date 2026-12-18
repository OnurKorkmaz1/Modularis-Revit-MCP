using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Compatibility;
using Modularis.Revit.Mcp.Context;
using Modularis.Revit.Mcp.Contracts;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

public sealed class IsolateElementsTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.IsolateElementsToolId;
    public string Description => McpProtocol.IsolateElementsDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var uidocument = application.ActiveUIDocument;
        if (uidocument == null) return RevitInspectionTools.NoDocument(Id);
        var document = uidocument.Document;
        if (document.IsFamilyDocument) return BridgeResponse.Failure(Id, "ACTIVE_DOCUMENT_IS_FAMILY", "This tool works on the active project.");
        var args = JsonSerializer.Deserialize<IsolateElementsArguments>(string.IsNullOrWhiteSpace(request.ArgumentsJson) ? "{}" : request.ArgumentsJson, JsonOptions) ?? new IsolateElementsArguments();
        var view = ViewToolHelpers.ResolveView(uidocument, args.ViewId, out var failure, Id);
        if (view == null) return failure!;
        if (!view.CanUseTemporaryVisibilityModes()) return BridgeResponse.Failure(Id, "VIEW_NOT_SUPPORTED", "This view does not support temporary hide/isolate.");
        var ids = ViewToolHelpers.ExistingIds(document, args.ElementIds);
        var notFound = new List<string>();
        var categories = ViewToolHelpers.FindCategories(document, args.Categories, notFound);
        if (ids.Count == 0 && categories.Count == 0) return BridgeResponse.Failure(Id, "ELEMENT_NOT_FOUND", "No valid element IDs or categories were provided.");
        using var transaction = new Transaction(document, McpContextRevisionTracker.TemporaryViewTransactionPrefix + "Isolate");
        transaction.Start();
        try
        {
            if (ids.Count > 0) view.IsolateElementsTemporary(ids);
            else view.IsolateCategoriesTemporary(categories.Select(c => c.Id).ToList());
        }
        catch (Exception exception) { transaction.RollBack(); return BridgeResponse.Failure(Id, "ISOLATE_FAILED", exception.Message); }
        transaction.Commit();
        var warnings = notFound.Select(n => $"Category '{n}' was not found.").ToList();
        if (ids.Count > 0 && categories.Count > 0) warnings.Add("Both elementIds and categories were given; only elementIds were isolated.");
        return RevitInspectionTools.Success(Id, "Isolated in the view (temporary mode).", new { view = ViewToolHelpers.ViewInfo(view), isolatedElements = ids.Count, isolatedCategories = ids.Count > 0 ? 0 : categories.Count }, warnings);
    }
}
