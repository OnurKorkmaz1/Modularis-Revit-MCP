namespace Modularis.MCP.Observability;

public sealed class OperationEvent
{
    public int SchemaVersion { get; init; } = 1;
    public string EventId { get; init; } = Guid.NewGuid().ToString("N");
    public DateTimeOffset TimestampUtc { get; init; } = DateTimeOffset.UtcNow;
    public string OperationId { get; init; } = string.Empty;
    public string Connector { get; init; } = string.Empty;
    public string ToolId { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public bool Success { get; init; }
    public long DurationMilliseconds { get; init; }
    public string ErrorCode { get; init; } = string.Empty;
    public string ArgumentsSha256 { get; init; } = string.Empty;
    public int ArgumentsByteCount { get; init; }
    public int? HostProcessId { get; init; }
    public string ValidationStatus { get; init; } = string.Empty;
    public string ValidationLevel { get; init; } = string.Empty;
    public bool? ObservedDocumentChange { get; init; }
    public string DocumentId { get; init; } = string.Empty;
    public long? BeforeRevision { get; init; }
    public long? AfterRevision { get; init; }
    public int? AddedCount { get; init; }
    public int? ModifiedCount { get; init; }
    public int? DeletedCount { get; init; }
    /// <summary>Bounded lists of element IDs (at most 100 per list); counts above are exact.</summary>
    public IReadOnlyList<long>? AddedIds { get; init; }
    public IReadOnlyList<long>? ModifiedIds { get; init; }
    public IReadOnlyList<long>? DeletedIds { get; init; }
}
