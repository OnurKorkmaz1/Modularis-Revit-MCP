using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Context;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Execution;
using System;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

/// <summary>Returns what the journal recorded for an operation, so a client that timed out can learn the real outcome.</summary>
public sealed class GetOperationResultTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.GetOperationResultToolId;
    public string Description => McpProtocol.GetOperationResultDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var arguments = JsonSerializer.Deserialize<GetOperationResultArguments>(request.ArgumentsJson, JsonOptions) ?? new GetOperationResultArguments();
        var document = application.ActiveUIDocument?.Document;
        var key = document == null ? string.Empty : McpDocumentIdentity.Create(document);
        var journal = McpOperationJournal.Current;

        McpOperationJournal.Entry? entry = !string.IsNullOrWhiteSpace(arguments.OperationId)
            ? journal.Find(arguments.OperationId!)
            : journal.Latest(arguments.Tool, key);
        if (entry == null)
            return BridgeResponse.Failure(Id, "OPERATION_NOT_FOUND", "No committed model change with that id (or tool) is in this Revit session's journal. Dry runs, failures and rolled-back operations are not recorded.");

        var revision = document == null ? 0 : McpContextRevisionTracker.Current.GetRevision(document);
        var data = new
        {
            operationId = entry.OperationId,
            tool = entry.Tool,
            status = entry.Status,
            committedAt = entry.CommittedAt,
            beforeRevision = entry.BeforeRevision,
            afterRevision = entry.AfterRevision,
            currentRevision = revision,
            modelUnchangedSince = revision == entry.AfterRevision,
            changes = entry.Changes
        };
        return RevitInspectionTools.Success(Id, $"Operation '{entry.Tool}' is {entry.Status}.", data);
    }
}
