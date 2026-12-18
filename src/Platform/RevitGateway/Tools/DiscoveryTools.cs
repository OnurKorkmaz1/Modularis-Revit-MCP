using System.ComponentModel;
using ModelContextProtocol.Server;
using Modularis.Revit.Mcp.Contracts;

namespace Modularis.Revit.Mcp.Gateway.Tools;

[McpServerToolType]
public sealed class DiscoveryTools
{
    [McpServerTool(Name = "search_tools", ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true)]
    [Description("Searches the Modularis capability catalogue by task terms, pack, risk, or read-only status. Use this before selecting among domain tools.")]
    public object SearchTools(McpToolSearchRequest request)
    {
        var results = McpToolCapabilityCatalog.Search(request);
        return new { success = true, count = results.Count, totalAvailable = McpToolCapabilityCatalog.All.Count, results };
    }

    [McpServerTool(Name = "describe_tool", ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true)]
    [Description("Returns capability, risk, pack, mutation, and dry-run metadata for one exact Modularis tool ID.")]
    public object DescribeTool(string toolId)
    {
        var tool = McpToolCapabilityCatalog.Describe(toolId);
        return tool == null
            ? new { success = false, code = "TOOL_NOT_FOUND", message = $"Tool '{toolId}' is not in the capability catalogue.", tool = (object?)null }
            : new { success = true, tool = (object)tool };
    }
}
