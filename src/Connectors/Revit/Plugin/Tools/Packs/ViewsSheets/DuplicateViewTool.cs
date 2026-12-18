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

public sealed class DuplicateViewTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.DuplicateViewToolId;
    public string Description => McpProtocol.DuplicateViewDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var uidocument = application.ActiveUIDocument;
        if (uidocument == null) return RevitInspectionTools.NoDocument(Id);
        var document = uidocument.Document;
        if (document.IsFamilyDocument) return BridgeResponse.Failure(Id, "ACTIVE_DOCUMENT_IS_FAMILY", "This tool works on the active project.");
        var args = JsonSerializer.Deserialize<DuplicateViewArguments>(string.IsNullOrWhiteSpace(request.ArgumentsJson) ? "{}" : request.ArgumentsJson, JsonOptions) ?? new DuplicateViewArguments();
        var view = ViewToolHelpers.ResolveView(uidocument, args.ViewId, out var failure, Id);
        if (view == null) return failure!;
        ViewDuplicateOption? option = (args.Mode ?? "duplicate").Trim().ToLowerInvariant() switch
        {
            "duplicate" => ViewDuplicateOption.Duplicate,
            "withdetailing" => ViewDuplicateOption.WithDetailing,
            "asdependent" => ViewDuplicateOption.AsDependent,
            _ => null
        };
        if (option == null) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "mode must be duplicate, withDetailing or asDependent.");
        if (!view.CanViewBeDuplicated(option.Value)) return BridgeResponse.Failure(Id, "VIEW_NOT_SUPPORTED", $"This view cannot be duplicated with mode '{args.Mode ?? "duplicate"}'.");
        using var transaction = new Transaction(document, "Modularis MCP - Duplicate view");
        transaction.Start();
        try
        {
            var copy = (View)document.GetElement(view.Duplicate(option.Value));
            if (!string.IsNullOrWhiteSpace(args.Name)) copy.Name = ViewToolHelpers.UniqueViewName(document, args.Name!.Trim());
            transaction.Commit();
            return RevitInspectionTools.Success(Id, $"Created view '{copy.Name}'. Open it with open_view.", new { source = ViewToolHelpers.ViewInfo(view), view = ViewToolHelpers.ViewInfo(copy) });
        }
        catch (Exception exception) { transaction.RollBack(); return BridgeResponse.Failure(Id, "VIEW_CREATE_FAILED", exception.Message); }
    }
}
