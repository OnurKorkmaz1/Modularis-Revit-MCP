namespace Modularis.MCP.Validation;

public static class OperationValidationEvaluator
{
    public static OperationValidationResult Evaluate(OperationValidationInput input)
    {
        var observed = input.AfterRevision > input.BeforeRevision;
        var result = new OperationValidationResult
        {
            OperationId = input.OperationId,
            ExpectedDocumentChange = input.ExpectedDocumentChange && !input.SuppressDocumentChange,
            ObservedDocumentChange = observed,
            BeforeRevision = input.BeforeRevision,
            AfterRevision = input.AfterRevision
        };

        if (!input.ExecutionSucceeded)
        {
            result.Status = ValidationStatuses.Failed;
            result.Checks.Add(Check("execution_succeeded", ValidationStatuses.Failed, "The tool did not complete successfully."));
            return result;
        }

        if (input.RolledBack)
        {
            result.Status = ValidationStatuses.Inconclusive;
            result.Checks.Add(Check("rollback_completed", ValidationStatuses.Inconclusive,
                "The operation rolled back; semantic model state requires a tool-specific validator."));
            return result;
        }

        var expected = input.ExpectedDocumentChange && !input.SuppressDocumentChange;
        var passed = expected == observed || (input.ChangeOptional && expected);
        result.Status = passed ? ValidationStatuses.Passed : ValidationStatuses.Failed;
        result.Checks.Add(Check(
            "document_change_expectation",
            result.Status,
            expected
                ? observed ? "A Revit document change was observed." : input.ChangeOptional ? "No Revit document change was observed; this tool may legitimately leave the model unchanged." : "The tool reported success but no Revit document change was observed."
                : observed ? "An unexpected Revit document change was observed." : "No Revit document change was observed, as expected."));
        return result;
    }

    private static ValidationCheckResult Check(string code, string status, string message) => new()
    {
        Code = code,
        Status = status,
        Message = message
    };
}
