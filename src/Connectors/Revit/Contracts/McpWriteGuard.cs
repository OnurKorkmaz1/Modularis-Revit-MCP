using System;

namespace Modularis.Revit.Mcp.Contracts;

public sealed class McpWriteGuardFailure
{
    public string Code { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
}

public static class McpWriteGuard
{
    public static McpWriteGuardFailure? Evaluate(McpExecutionOptions options, bool modifiesModel, bool hasDocument, string currentDocumentId, long currentRevision)
    {
        if (!modifiesModel || options.DryRun || options.PlanOnly) return null;
        if (!hasDocument) return Failure("NO_ACTIVE_DOCUMENT", "There is no active Revit document.");
        if (string.IsNullOrWhiteSpace(options.ExpectedDocumentId)) return Failure("DOCUMENT_GUARD_REQUIRED", "Model-changing operations require execution.expectedDocumentId from a fresh project context.");
        if (!options.ExpectedDocumentId.Equals(currentDocumentId, StringComparison.Ordinal)) return Failure("DOCUMENT_MISMATCH", "The active Revit document does not match execution.expectedDocumentId.");
        if (!options.ExpectedRevision.HasValue) return Failure("REVISION_GUARD_REQUIRED", "Model-changing operations require execution.expectedRevision from a fresh project context.");
        if (options.ExpectedRevision.Value != currentRevision) return Failure("STALE_CONTEXT", $"The model revision changed from {options.ExpectedRevision.Value} to {currentRevision}; refresh context before writing.");
        if (string.IsNullOrWhiteSpace(options.IdempotencyKey)) return Failure("IDEMPOTENCY_KEY_REQUIRED", "Model-changing operations require a non-empty execution.idempotencyKey.");
        return null;
    }

    private static McpWriteGuardFailure Failure(string code, string message) => new() { Code = code, Message = message };
}
