using System.Collections.Generic;

namespace Modularis.MCP.Validation;

public static class ValidationStatuses
{
    public const string Passed = "Passed";
    public const string Failed = "Failed";
    public const string Inconclusive = "Inconclusive";
    public const string NotRun = "NotRun";
}

public sealed class OperationValidationResult
{
    public int SchemaVersion { get; set; } = 1;
    public string OperationId { get; set; } = string.Empty;
    public string Status { get; set; } = ValidationStatuses.NotRun;
    public string Level { get; set; } = "execution";
    public bool ExpectedDocumentChange { get; set; }
    public bool ObservedDocumentChange { get; set; }
    public long BeforeRevision { get; set; }
    public long AfterRevision { get; set; }
    public List<ValidationCheckResult> Checks { get; set; } = new();
}

public sealed class ValidationCheckResult
{
    public string Code { get; set; } = string.Empty;
    public string Status { get; set; } = ValidationStatuses.NotRun;
    public string Message { get; set; } = string.Empty;
}

public sealed class OperationValidationInput
{
    public string OperationId { get; set; } = string.Empty;
    public bool ExecutionSucceeded { get; set; }
    public bool ExpectedDocumentChange { get; set; }
    public bool SuppressDocumentChange { get; set; }
    /// <summary>The operation may legitimately leave the model unchanged; an unobserved change is not a failure.</summary>
    public bool ChangeOptional { get; set; }
    public bool RolledBack { get; set; }
    public long BeforeRevision { get; set; }
    public long AfterRevision { get; set; }
}
