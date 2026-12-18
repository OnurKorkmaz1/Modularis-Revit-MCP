using System.ComponentModel;
using ModelContextProtocol.Server;
using Modularis.Revit.Mcp.Gateway.Execution;

namespace Modularis.Revit.Mcp.Gateway.Tools;

[McpServerToolType]
public sealed class OperationTools
{
    private readonly OperationStateStore _store;

    public OperationTools(OperationStateStore store) => _store = store;

    [McpServerTool(Name = "get_operation_status", ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true)]
    [Description("Returns the persisted state of one Modularis MCP operation without replaying it.")]
    public object GetOperationStatus(string operationId)
    {
        var record = _store.Get(operationId);
        return record == null
            ? new { success = false, code = "OPERATION_NOT_FOUND", operationId, status = "NotFound", createdUtc = (DateTime?)null, updatedUtc = (DateTime?)null }
            : new { success = true, record.OperationId, record.ToolId, record.Status, record.HostProcessId, record.CreatedUtc, record.UpdatedUtc };
    }

    [McpServerTool(Name = "get_operation_result", ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true)]
    [Description("Returns the persisted terminal response for one Modularis MCP operation; running and unknown outcomes fail closed.")]
    public object GetOperationResult(string operationId)
    {
        var record = _store.Get(operationId);
        if (record == null) return new { success = false, code = "OPERATION_NOT_FOUND", operationId, status = "NotFound", response = (object?)null };
        if (record.Status is "Running" or "Unknown")
            return new { success = false, code = record.Status == "Unknown" ? "OPERATION_OUTCOME_UNKNOWN" : "OPERATION_NOT_TERMINAL", operationId, status = record.Status, response = (object?)null };
        return new { success = true, operationId, status = record.Status, response = (object?)record.Response };
    }
}
