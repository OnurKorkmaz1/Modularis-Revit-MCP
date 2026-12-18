using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Context;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Execution;
using System;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

/// <summary>
/// Undoes the newest model-changing operation of this session through Revit's own Undo command.
/// Refused unless the model has not changed since that operation. Revit runs the posted command after this call returns,
/// so the result is confirmed with get_operation_result.
/// </summary>
public sealed class UndoLastTool : IMcpRevitTool, IMcpRevitOptionalChange, IMcpRevitApprovalDescriber
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.UndoLastToolId;
    public string Description => McpProtocol.UndoLastDescription;

    public string DescribeForApproval(UIApplication application, BridgeRequest request)
    {
        var document = application.ActiveUIDocument?.Document;
        if (document == null) return "There is no active document.";
        var entry = McpOperationJournal.Current.NextUndoable(McpDocumentIdentity.Create(document));
        return entry == null
            ? "Nothing in this session can be undone."
            : $"Undo the operation '{entry.Tool}' ({entry.OperationId}) committed at {entry.CommittedAt:HH:mm:ss}.";
    }

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = RevitInspectionTools.GetDocument(application, Id);
        if (document == null) return RevitInspectionTools.NoDocument(Id);
        var arguments = JsonSerializer.Deserialize<UndoLastArguments>(request.ArgumentsJson, JsonOptions) ?? new UndoLastArguments();
        var key = McpDocumentIdentity.Create(document);
        var journal = McpOperationJournal.Current;

        var entry = journal.NextUndoable(key);
        if (entry == null)
            return BridgeResponse.Failure(Id, "NOTHING_TO_UNDO", "No committed operation of this session is left to undo for this document (or an undo is already pending).");
        if (!string.IsNullOrWhiteSpace(arguments.OperationId) && !string.Equals(arguments.OperationId, entry.OperationId, StringComparison.Ordinal))
            return BridgeResponse.Failure(Id, "NOT_LAST_OPERATION", $"Only the newest operation can be undone. It is '{entry.Tool}' ({entry.OperationId}).");

        var revision = McpContextRevisionTracker.Current.GetRevision(document);
        if (revision != entry.AfterRevision)
            return BridgeResponse.Failure(Id, "MODEL_CHANGED_SINCE", "The model changed after that operation (revision " + revision + " instead of " + entry.AfterRevision + "), so Revit's undo stack no longer starts with it. Nothing was undone.");

        var data = new { operationId = entry.OperationId, tool = entry.Tool, committedAt = entry.CommittedAt, changes = entry.Changes, dryRun = arguments.DryRun };
        if (arguments.DryRun) return RevitInspectionTools.Success(Id, $"Would undo '{entry.Tool}'.", data);

        if (!application.CanPostCommand(RevitCommandId.LookupPostableCommandId(PostableCommand.Undo)))
            return BridgeResponse.Failure(Id, "UNDO_NOT_AVAILABLE", "Revit cannot run Undo right now (a modal dialog or an active edit mode may be open).");
        journal.MarkUndoRequested(entry);
        application.PostCommand(RevitCommandId.LookupPostableCommandId(PostableCommand.Undo));
        return RevitInspectionTools.Success(Id, $"Undo of '{entry.Tool}' was requested. Revit runs it when it is idle; confirm with get_operation_result.", data);
    }
}
