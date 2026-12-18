using System.Text.Json;
using System.Text.Json.Nodes;
using Modularis.Revit.Mcp.Contracts;
using Modularis.MCP.Observability;

namespace Modularis.Revit.Mcp.Gateway.Execution;

public enum OperationStartKind { Started, Replay, Conflict, InProgress, Unknown }

public sealed record OperationStartResult(OperationStartKind Kind, McpOperationRecord Record);

public sealed class OperationStateStore
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    private readonly object _sync = new();
    private readonly string _root;

    public OperationStateStore() : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Modularis", "MCP", "operations"))
    {
    }

    public OperationStateStore(string root)
    {
        _root = Path.GetFullPath(root);
        Directory.CreateDirectory(_root);
    }

    public OperationStartResult Start(string operationId, string toolId, string idempotencyKey, string argumentsJson, int hostProcessId)
    {
        lock (_sync)
        {
            var fingerprint = CreateRequestFingerprint(toolId, argumentsJson);
            var existingById = Read(PathFor(operationId));
            if (existingById != null)
            {
                if (!existingById.RequestFingerprint.Equals(fingerprint, StringComparison.Ordinal))
                    return new(OperationStartKind.Conflict, existingById);
                if (existingById.Status is "Completed" or "Failed") return new(OperationStartKind.Replay, existingById);
                if (existingById.Status == "Unknown") return new(OperationStartKind.Unknown, existingById);
                return new(OperationStartKind.InProgress, existingById);
            }
            if (!string.IsNullOrWhiteSpace(idempotencyKey))
            {
                var existing = ReadAll().FirstOrDefault(record => record.IdempotencyKey.Equals(idempotencyKey, StringComparison.Ordinal));
                if (existing != null)
                {
                    if (!existing.RequestFingerprint.Equals(fingerprint, StringComparison.Ordinal))
                        return new(OperationStartKind.Conflict, existing);
                    if (existing.Status.Equals("Completed", StringComparison.OrdinalIgnoreCase) || existing.Status.Equals("Failed", StringComparison.OrdinalIgnoreCase))
                        return new(OperationStartKind.Replay, existing);
                    if (existing.Status.Equals("Unknown", StringComparison.OrdinalIgnoreCase))
                        return new(OperationStartKind.Unknown, existing);
                    return new(OperationStartKind.InProgress, existing);
                }
            }

            var now = DateTime.UtcNow;
            var record = new McpOperationRecord
            {
                OperationId = operationId,
                IdempotencyKey = idempotencyKey,
                RequestFingerprint = fingerprint,
                ToolId = toolId,
                Status = "Running",
                HostProcessId = hostProcessId,
                CreatedUtc = now,
                UpdatedUtc = now
            };
            Write(record);
            return new(OperationStartKind.Started, record);
        }
    }

    public void Complete(McpOperationRecord record, BridgeResponse response, bool outcomeKnown)
    {
        lock (_sync)
        {
            record.Status = outcomeKnown ? response.Success ? "Completed" : "Failed" : "Unknown";
            record.Response = response;
            record.UpdatedUtc = DateTime.UtcNow;
            Write(record);
        }
    }

    public McpOperationRecord? Get(string operationId)
    {
        lock (_sync) return Read(PathFor(operationId));
    }

    private IEnumerable<McpOperationRecord> ReadAll() => Directory.EnumerateFiles(_root, "*.json").Select(Read).Where(record => record != null).Cast<McpOperationRecord>();

    private McpOperationRecord? Read(string path)
    {
        try { return File.Exists(path) ? JsonSerializer.Deserialize<McpOperationRecord>(File.ReadAllText(path), JsonOptions) : null; }
        catch { return null; }
    }

    private void Write(McpOperationRecord record)
    {
        var path = PathFor(record.OperationId);
        var temporary = path + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(record, JsonOptions));
        File.Move(temporary, path, true);
    }

    private string PathFor(string operationId)
    {
        if (string.IsNullOrWhiteSpace(operationId)) throw new ArgumentException("Operation ID is invalid.", nameof(operationId));
        return Path.Combine(_root, OperationFingerprint.Sha256(operationId) + ".json");
    }

    private static string CreateRequestFingerprint(string toolId, string argumentsJson)
    {
        try
        {
            var root = JsonNode.Parse(string.IsNullOrWhiteSpace(argumentsJson) ? "{}" : argumentsJson);
            if (root?["execution"] is JsonObject execution)
            {
                execution.Remove("operationId");
                execution.Remove("approvalToken");
            }
            return OperationFingerprint.Sha256(toolId + "\n" + Canonicalize(root).ToJsonString());
        }
        catch (JsonException)
        {
            return OperationFingerprint.Sha256(toolId + "\n" + argumentsJson);
        }
    }

    private static JsonNode Canonicalize(JsonNode? node)
    {
        if (node is JsonObject obj)
        {
            var canonical = new JsonObject();
            foreach (var property in obj.OrderBy(property => property.Key, StringComparer.Ordinal))
                canonical[property.Key] = Canonicalize(property.Value);
            return canonical;
        }

        if (node is JsonArray array)
        {
            var canonical = new JsonArray();
            foreach (var item in array) canonical.Add(Canonicalize(item));
            return canonical;
        }

        return node?.DeepClone() ?? JsonValue.Create((string?)null)!;
    }
}
