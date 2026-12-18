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

public sealed class ResetViewIsolationTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.ResetViewIsolationToolId;
    public string Description => McpProtocol.ResetViewIsolationDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var uidocument = application.ActiveUIDocument;
        if (uidocument == null) return RevitInspectionTools.NoDocument(Id);
        var document = uidocument.Document;
        if (document.IsFamilyDocument) return BridgeResponse.Failure(Id, "ACTIVE_DOCUMENT_IS_FAMILY", "This tool works on the active project.");
        var args = JsonSerializer.Deserialize<ResetViewIsolationArguments>(string.IsNullOrWhiteSpace(request.ArgumentsJson) ? "{}" : request.ArgumentsJson, JsonOptions) ?? new ResetViewIsolationArguments();
        var view = ViewToolHelpers.ResolveView(uidocument, args.ViewId, out var failure, Id);
        if (view == null) return failure!;
        var was = view.IsInTemporaryViewMode(TemporaryViewMode.TemporaryHideIsolate);
        if (was)
        {
            using var transaction = new Transaction(document, McpContextRevisionTracker.TemporaryViewTransactionPrefix + "Reset isolate");
            transaction.Start();
            view.DisableTemporaryViewMode(TemporaryViewMode.TemporaryHideIsolate);
            transaction.Commit();
        }
        return RevitInspectionTools.Success(Id, was ? "Temporary hide/isolate was reset." : "The view was not in temporary hide/isolate mode.", new { view = ViewToolHelpers.ViewInfo(view), wasIsolated = was });
    }
}
