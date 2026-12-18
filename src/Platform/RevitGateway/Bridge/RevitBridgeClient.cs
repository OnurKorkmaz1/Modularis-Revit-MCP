using System.IO.Pipes;
using System.Text.Json;
using Modularis.Revit.Mcp.Contracts;
using Modularis.MCP.Observability;
using System.Diagnostics;
using Modularis.Revit.Mcp.Gateway.Execution;

namespace Modularis.Revit.Mcp.Gateway.Bridge;

public sealed class RevitBridgeClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly BridgeClientOptions _options;
    private readonly IOperationEventSink _eventSink;
    private readonly OperationStateStore _operationStore;

    public RevitBridgeClient(BridgeClientOptions options, IOperationEventSink eventSink, OperationStateStore operationStore)
    {
        _options = options;
        _eventSink = eventSink;
        _operationStore = operationStore;
    }

    public async Task<BridgeResponse> InvokeAsync(string toolId, string argumentsJson, CancellationToken cancellationToken)
    {
        var operationId = Guid.NewGuid().ToString("N");
        var executionOptions = ReadExecutionOptions(argumentsJson, operationId);
        operationId = executionOptions.OperationId;
        var start = _operationStore.Start(operationId, toolId, executionOptions.IdempotencyKey, argumentsJson, _options.RevitProcessId ?? 0);
        if (start.Kind == OperationStartKind.Replay && start.Record.Response != null)
        {
            if (start.Record.Response.Execution != null) start.Record.Response.Execution.Replayed = true;
            return start.Record.Response;
        }
        if (start.Kind == OperationStartKind.Conflict)
            return BridgeResponse.Failure(toolId, "IDEMPOTENCY_CONFLICT", "The idempotency key was already used with a different tool or payload.");
        if (start.Kind == OperationStartKind.InProgress)
            return BridgeResponse.Failure(toolId, "OPERATION_IN_PROGRESS", $"Operation '{start.Record.OperationId}' is still running.");
        if (start.Kind == OperationStartKind.Unknown)
            return BridgeResponse.Failure(toolId, "OPERATION_OUTCOME_UNKNOWN", $"Operation '{start.Record.OperationId}' has an unknown outcome and will not be retried automatically.");
        var stopwatch = Stopwatch.StartNew();
        var response = await InvokeCoreAsync(toolId, argumentsJson, executionOptions, cancellationToken).ConfigureAwait(false);
        stopwatch.Stop();
        var errorCode = response.Errors.FirstOrDefault()?.Code ?? string.Empty;
        var outcomeKnown = errorCode is not "REQUEST_TIMEOUT" and not "OPERATION_CANCELLED" and not "BRIDGE_DISCONNECTED" and not "REVIT_NOT_RUNNING";
        _operationStore.Complete(start.Record, response, outcomeKnown);

        try
        {
            await _eventSink.WriteAsync(new OperationEvent
            {
                OperationId = operationId,
                Connector = "revit",
                ToolId = toolId,
                Status = response.Success ? "succeeded" : "failed",
                Success = response.Success,
                DurationMilliseconds = stopwatch.ElapsedMilliseconds,
                ErrorCode = errorCode,
                ArgumentsSha256 = OperationFingerprint.Sha256(argumentsJson),
                ArgumentsByteCount = OperationFingerprint.Utf8ByteCount(argumentsJson),
                HostProcessId = _options.RevitProcessId,
                ValidationStatus = response.Execution?.Validation?.Status ?? string.Empty,
                ValidationLevel = response.Execution?.Validation?.Level ?? string.Empty,
                ObservedDocumentChange = response.Execution?.Validation?.ObservedDocumentChange,
                DocumentId = response.Execution?.DocumentId ?? string.Empty,
                BeforeRevision = response.Execution?.BeforeRevision,
                AfterRevision = response.Execution?.AfterRevision,
                AddedCount = response.Execution?.Changes?.AddedCount,
                ModifiedCount = response.Execution?.Changes?.ModifiedCount,
                DeletedCount = response.Execution?.Changes?.DeletedCount,
                AddedIds = response.Execution?.Changes?.AddedIds,
                ModifiedIds = response.Execution?.Changes?.ModifiedIds,
                DeletedIds = response.Execution?.Changes?.DeletedIds
            }, CancellationToken.None).ConfigureAwait(false);
        }
        catch
        {
            // Observability must never change an MCP tool outcome.
        }

        return response;
    }

    private async Task<BridgeResponse> InvokeCoreAsync(
        string toolId,
        string argumentsJson,
        McpExecutionOptions executionOptions,
        CancellationToken cancellationToken)
    {
        BridgeSessionInfo session;
        try
        {
            session = LoadSession();
        }
        catch (BridgeUnavailableException exception)
        {
            return BridgeResponse.Failure(toolId, exception.Code, exception.Message);
        }

        try
        {
            // CurrentUserOnly is enforced by the server. Passing it to the client stream is rejected on Windows.
            using var pipe = new NamedPipeClientStream(".", session.PipeName, PipeDirection.InOut,
                PipeOptions.Asynchronous);
            await pipe.ConnectAsync(5000, cancellationToken).ConfigureAwait(false);

            using var writer = new StreamWriter(pipe, leaveOpen: true) { AutoFlush = true };
            using var reader = new StreamReader(pipe, leaveOpen: true);
            var request = new BridgeRequest
            {
                SessionToken = session.SessionToken,
                ClientName = _options.ClientName,
                ToolId = toolId,
                ArgumentsJson = argumentsJson,
                Execution = executionOptions
            };

            await writer.WriteLineAsync(JsonSerializer.Serialize(request, JsonOptions)).ConfigureAwait(false);
            var responseLine = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
            return string.IsNullOrWhiteSpace(responseLine)
                ? BridgeResponse.Failure(toolId, "BRIDGE_DISCONNECTED", "The Revit bridge closed without a response.")
                : JsonSerializer.Deserialize<BridgeResponse>(responseLine, JsonOptions)
                  ?? BridgeResponse.Failure(toolId, "INVALID_RESPONSE", "The Revit bridge returned an invalid response.");
        }
        catch (OperationCanceledException)
        {
            return BridgeResponse.Failure(toolId, "OPERATION_CANCELLED", "The request was cancelled.");
        }
        catch (TimeoutException)
        {
            return BridgeResponse.Failure(toolId, "REQUEST_TIMEOUT", "The Revit bridge did not respond in time.");
        }
        catch (Exception exception)
        {
            return BridgeResponse.Failure(toolId, "REVIT_NOT_RUNNING", $"Cannot connect to the Revit bridge: {exception.Message}");
        }
    }

    private static McpExecutionOptions ReadExecutionOptions(string argumentsJson, string operationId)
    {
        var options = new McpExecutionOptions { OperationId = operationId };
        try
        {
            using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(argumentsJson) ? "{}" : argumentsJson);
            if (!document.RootElement.TryGetProperty("execution", out var execution) || execution.ValueKind != JsonValueKind.Object) return options;
            if (execution.TryGetProperty("operationId", out var operation) && operation.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(operation.GetString())) options.OperationId = operation.GetString()!;
            if (execution.TryGetProperty("idempotencyKey", out var key) && key.ValueKind == JsonValueKind.String) options.IdempotencyKey = key.GetString() ?? string.Empty;
            if (execution.TryGetProperty("expectedDocumentId", out var documentId) && documentId.ValueKind == JsonValueKind.String) options.ExpectedDocumentId = documentId.GetString() ?? string.Empty;
            if (execution.TryGetProperty("expectedRevision", out var revision) && revision.TryGetInt64(out var revisionValue)) options.ExpectedRevision = revisionValue;
            if (execution.TryGetProperty("dryRun", out var dryRun) && dryRun.ValueKind is JsonValueKind.True or JsonValueKind.False) options.DryRun = dryRun.GetBoolean();
            if (execution.TryGetProperty("planOnly", out var planOnly) && planOnly.ValueKind is JsonValueKind.True or JsonValueKind.False) options.PlanOnly = planOnly.GetBoolean();
            if (execution.TryGetProperty("approvalToken", out var approval) && approval.ValueKind == JsonValueKind.String) options.ApprovalToken = approval.GetString() ?? string.Empty;
        }
        catch (JsonException) { }
        return options;
    }

    private BridgeSessionInfo LoadSession()
    {
        var sessionsDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Modularis", "MCP", "sessions");

        var files = _options.RevitProcessId.HasValue
            ? new[] { Path.Combine(sessionsDirectory, $"revit-{_options.RevitProcessId.Value}.json") }
            : Directory.Exists(sessionsDirectory)
                ? Directory.GetFiles(sessionsDirectory, "revit-*.json")
                : Array.Empty<string>();

        var sessions = files.Where(File.Exists)
            .Select(TryReadSession)
            .Where(session => session != null && IsProcessRunning(session.ProcessId))
            .Cast<BridgeSessionInfo>()
            .ToList();

        if (sessions.Count == 0)
            throw new BridgeUnavailableException("REVIT_NOT_RUNNING", "No active Modularis Revit bridge was found.");
        if (sessions.Count > 1)
            throw new BridgeUnavailableException("MULTIPLE_REVIT_SESSIONS", "Multiple Revit sessions are active. Configure the client with --revit-pid.");

        return sessions[0];
    }

    private static BridgeSessionInfo? TryReadSession(string path)
    {
        try
        {
            return JsonSerializer.Deserialize<BridgeSessionInfo>(File.ReadAllText(path), JsonOptions);
        }
        catch
        {
            return null;
        }
    }

    private static bool IsProcessRunning(int processId)
    {
        try
        {
            return !System.Diagnostics.Process.GetProcessById(processId).HasExited;
        }
        catch
        {
            return false;
        }
    }

    private sealed class BridgeUnavailableException : Exception
    {
        public BridgeUnavailableException(string code, string message) : base(message) => Code = code;
        public string Code { get; }
    }
}
