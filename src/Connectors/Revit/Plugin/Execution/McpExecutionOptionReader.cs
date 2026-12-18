using Modularis.Revit.Mcp.Contracts;
using System;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Execution;

internal static class McpExecutionOptionReader
{
    public static McpExecutionOptions Read(BridgeRequest request)
    {
        var options = request.Execution ?? new McpExecutionOptions();
        if (string.IsNullOrWhiteSpace(options.OperationId)) options.OperationId = Guid.NewGuid().ToString("N");

        try
        {
            using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(request.ArgumentsJson) ? "{}" : request.ArgumentsJson);
            if (document.RootElement.ValueKind != JsonValueKind.Object) return options;

            ReadBoolean(document.RootElement, "dryRun", value => options.DryRun = value);
            ReadBoolean(document.RootElement, "planOnly", value => options.PlanOnly = value);

            if (document.RootElement.TryGetProperty("execution", out var execution) && execution.ValueKind == JsonValueKind.Object)
            {
                ReadBoolean(execution, "dryRun", value => options.DryRun = value);
                ReadBoolean(execution, "planOnly", value => options.PlanOnly = value);
                if (execution.TryGetProperty("operationId", out var operationId) && operationId.ValueKind == JsonValueKind.String)
                    options.OperationId = operationId.GetString() ?? options.OperationId;
                ReadString(execution, "expectedDocumentId", value => options.ExpectedDocumentId = value);
                ReadString(execution, "idempotencyKey", value => options.IdempotencyKey = value);
                if (execution.TryGetProperty("expectedRevision", out var revision) && revision.TryGetInt64(out var revisionValue))
                    options.ExpectedRevision = revisionValue;
            }
        }
        catch (JsonException)
        {
            // Tool argument validation owns malformed JSON reporting. Execution defaults remain safe.
        }

        return options;
    }

    private static void ReadBoolean(JsonElement element, string name, Action<bool> setter)
    {
        if (element.TryGetProperty(name, out var property) && property.ValueKind is JsonValueKind.True or JsonValueKind.False)
            setter(property.GetBoolean());
    }

    private static void ReadString(JsonElement element, string name, Action<string> setter)
    {
        if (element.TryGetProperty(name, out var property) && property.ValueKind == JsonValueKind.String)
            setter(property.GetString() ?? string.Empty);
    }

}
