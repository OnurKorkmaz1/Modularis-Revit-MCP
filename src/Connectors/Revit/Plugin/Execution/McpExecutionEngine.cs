using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Tools;
using Modularis.Revit.Mcp.Context;
using Modularis.MCP.Validation;
using Modularis.Revit.Mcp.Validation;
using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.Linq;

namespace Modularis.Revit.Mcp.Execution;

public sealed class McpExecutionEngine
{
    public McpApprovalStore Approvals { get; } = new();

    public BridgeResponse Execute(UIApplication application, IMcpRevitTool tool, BridgeRequest request)
    {
        var options = McpExecutionOptionReader.Read(request);
        request.Execution = options;
        var plan = CreatePlan(tool, options.OperationId);
        var document = application.ActiveUIDocument?.Document;
        var beforeRevision = document == null ? 0 : McpContextRevisionTracker.Current.GetRevision(document);
        var documentId = document == null ? string.Empty : McpDocumentIdentity.Create(document);

        if (options.PlanOnly)
            return Planned(tool.Id, plan, options, beforeRevision, "Execution plan created; no Revit changes were made.");

        if (options.DryRun && !tool.SupportsDryRun)
            return Planned(tool.Id, plan, options, beforeRevision, "This tool has no detailed dry-run implementation; a safe execution plan was returned instead.");

        if (plan.ModifiesModel && !options.DryRun)
        {
            var guardFailure = McpWriteGuard.Evaluate(options, plan.ModifiesModel, document != null, documentId, beforeRevision);
            if (guardFailure != null)
            {
                var response = BridgeResponse.Failure(tool.Id, guardFailure.Code, guardFailure.Message);
                response.Execution = Result(options, plan, "Rejected", false, 0, NotRun(options.OperationId, guardFailure.Message), documentId, beforeRevision, beforeRevision);
                return response;
            }
        }

        // A real run of an approval-gated tool needs the person's answer in Revit; a dry run changes nothing and needs none.
        if (tool.RequiresApproval && !options.DryRun && !Approvals.Consume(options.ApprovalToken, request)
            && !McpApprovalPrompt.Ask(application, tool, request, document))
        {
            var denied = BridgeResponse.Failure(tool.Id, "APPROVAL_DENIED", "The person in Revit did not approve this operation. Nothing was changed.");
            denied.Execution = Result(options, plan, "Rejected", false, 0, NotRun(options.OperationId, "The operation was not approved."), documentId, beforeRevision, beforeRevision);
            return denied;
        }

        var stopwatch = Stopwatch.StartNew();
        TransactionGroup? group = null;
        if (plan.ModifiesModel && !options.DryRun && document != null) McpContextRevisionTracker.Current.BeginCapture(document);
        try
        {
            if (tool.RequiresTransaction && !options.DryRun)
            {
                if (document == null)
                    return Complete(BridgeResponse.Failure(tool.Id, "NO_ACTIVE_DOCUMENT", "There is no active Revit document."), options, plan, "Failed", false, stopwatch, document, beforeRevision);
                if (document.IsModifiable)
                    return Complete(BridgeResponse.Failure(tool.Id, "DOCUMENT_BUSY", "The Revit document is already in a modifiable state."), options, plan, "Failed", false, stopwatch, document, beforeRevision);

                group = new TransactionGroup(document, $"Modularis MCP - {tool.Id}");
                if (group.Start() != TransactionStatus.Started)
                    return Complete(BridgeResponse.Failure(tool.Id, "TRANSACTION_GROUP_FAILED", "Revit could not start the operation transaction group."), options, plan, "Failed", false, stopwatch, document, beforeRevision);
            }

            var semanticBeforeState = !options.DryRun && tool is IMcpRevitStatefulSemanticValidator statefulValidator
                ? statefulValidator.CaptureBefore(application, request)
                : null;
            var response = tool.Execute(application, request);
            if (!response.Success)
            {
                RollBack(group);
                return Complete(response, options, plan, "RolledBack", group != null, stopwatch, document, beforeRevision);
            }

            if (group != null && group.Assimilate() != TransactionStatus.Committed)
            {
                RollBack(group);
                return Complete(BridgeResponse.Failure(tool.Id, "TRANSACTION_COMMIT_FAILED", "Revit could not commit the operation transaction group."), options, plan, "RolledBack", true, stopwatch, document, beforeRevision);
            }

            if (!options.DryRun && plan.ModifiesModel && group != null) Modularis.Revit.Mcp.Agent.AgentUndo.NotifyCommitted(tool.Id);

            IReadOnlyList<ValidationCheckResult>? semanticChecks = null;
            if (!options.DryRun && tool is IMcpRevitStatefulSemanticValidator stateful)
                semanticChecks = stateful.ValidateAfter(application, request, response, semanticBeforeState);
            else if (!options.DryRun && tool is IMcpRevitSemanticValidator semanticValidator)
                semanticChecks = semanticValidator.Validate(application, request, response);
            return Complete(response, options, plan, options.DryRun ? "Previewed" : "Committed", false, stopwatch, document, beforeRevision, semanticChecks);
        }
        catch (Exception exception)
        {
            RollBack(group);
            return Complete(BridgeResponse.Failure(tool.Id, "TOOL_EXECUTION_FAILED", exception.Message), options, plan, group == null ? "Failed" : "RolledBack", group != null, stopwatch, document, beforeRevision);
        }
        finally
        {
            McpContextRevisionTracker.Current.EndCapture();
            group?.Dispose();
        }
    }

    private static McpExecutionPlan CreatePlan(IMcpRevitTool tool, string operationId) => new()
    {
        OperationId = operationId,
        Tool = tool.Id,
        Risk = tool.Risk.ToString(),
        ModifiesModel = tool.Risk is McpToolRisk.ModelModify or McpToolRisk.Destructive,
        RequiresTransaction = tool.RequiresTransaction,
        RequiresApproval = tool.RequiresApproval,
        SupportsDryRun = tool.SupportsDryRun,
        ChangeOptional = tool is IMcpRevitOptionalChange
    };

    private static BridgeResponse Planned(string toolId, McpExecutionPlan plan, McpExecutionOptions options, long revision, string summary) => new()
    {
        Success = true,
        Tool = toolId,
        Summary = summary,
        Data = plan,
        Execution = Result(options, plan, "Planned", false, 0, OperationValidationEvaluator.Evaluate(new OperationValidationInput
        {
            OperationId = options.OperationId,
            ExecutionSucceeded = true,
            ExpectedDocumentChange = false,
            SuppressDocumentChange = true,
            BeforeRevision = revision,
            AfterRevision = revision
        }))
    };

    private static BridgeResponse Complete(BridgeResponse response, McpExecutionOptions options, McpExecutionPlan plan, string status, bool rolledBack, Stopwatch stopwatch, Document? document, long beforeRevision, IReadOnlyList<ValidationCheckResult>? semanticChecks = null)
    {
        stopwatch.Stop();
        var afterRevision = document == null ? beforeRevision : McpContextRevisionTracker.Current.GetRevision(document);
        var validation = OperationValidationEvaluator.Evaluate(new OperationValidationInput
        {
            OperationId = options.OperationId,
            ExecutionSucceeded = response.Success,
            ExpectedDocumentChange = plan.ModifiesModel,
            ChangeOptional = plan.ChangeOptional,
            SuppressDocumentChange = options.DryRun,
            RolledBack = rolledBack,
            BeforeRevision = beforeRevision,
            AfterRevision = afterRevision
        });
        if (semanticChecks is { Count: > 0 })
        {
            validation.Level = "semantic";
            validation.Checks.AddRange(semanticChecks);
            if (semanticChecks.Any(check => check.Status == ValidationStatuses.Failed))
                validation.Status = ValidationStatuses.Failed;
            else if (validation.Status == ValidationStatuses.Passed && semanticChecks.Any(check => check.Status == ValidationStatuses.Inconclusive))
                validation.Status = ValidationStatuses.Inconclusive;
        }
        response.Execution = Result(options, plan, status, rolledBack, stopwatch.ElapsedMilliseconds, validation,
            document == null ? string.Empty : McpDocumentIdentity.Create(document), beforeRevision, afterRevision);
        // A rolled-back or failed operation leaves the model untouched, so its change list would be misleading.
        var changes = McpContextRevisionTracker.Current.EndCapture();
        if (changes != null && !rolledBack && response.Success) response.Execution.Changes = changes;
        if (!options.DryRun && plan.ModifiesModel && response.Success && !rolledBack && document != null
            && afterRevision != beforeRevision && plan.Tool != McpProtocol.UndoLastToolId)
            McpOperationJournal.Current.Record(options.OperationId, plan.Tool, McpDocumentIdentity.Create(document), beforeRevision, afterRevision, changes);
        return response;
    }

    private static McpExecutionResult Result(McpExecutionOptions options, McpExecutionPlan plan, string status, bool rolledBack, long duration, OperationValidationResult? validation = null, string documentId = "", long beforeRevision = 0, long afterRevision = 0) => new()
    {
        OperationId = options.OperationId,
        Status = status,
        DryRun = options.DryRun,
        RolledBack = rolledBack,
        DurationMilliseconds = duration,
        Plan = plan,
        Validation = validation,
        DocumentId = documentId,
        BeforeRevision = beforeRevision,
        AfterRevision = afterRevision
    };

    private static OperationValidationResult NotRun(string operationId, string message) => new()
    {
        OperationId = operationId,
        Status = ValidationStatuses.NotRun,
        Checks = new List<ValidationCheckResult>
        {
            new() { Code = "execution_pending", Status = ValidationStatuses.NotRun, Message = message }
        }
    };

    private static void RollBack(TransactionGroup? group)
    {
        try
        {
            if (group?.GetStatus() == TransactionStatus.Started) group.RollBack();
        }
        catch
        {
            // Preserve the original tool failure. Revit will dispose an uncommitted group.
        }
    }
}
