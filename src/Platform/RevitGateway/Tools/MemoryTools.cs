using System.ComponentModel;
using ModelContextProtocol.Server;
using Modularis.Revit.Mcp.Gateway.Memory;

namespace Modularis.Revit.Mcp.Gateway.Tools;

[McpServerToolType]
public sealed class MemoryTools
{
    private readonly ProjectMemoryService _memory;

    public MemoryTools(ProjectMemoryService memory)
    {
        _memory = memory;
    }

    [McpServerTool(Name = "propose_project_memory", ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true)]
    [Description("Adds an unapproved project-memory proposal. Proposals are not authoritative until reviewed in a trusted Modularis UI.")]
    public object ProposeProjectMemory(ProjectMemoryProposal proposal)
    {
        try
        {
            var record = _memory.Propose(proposal);
            return new
            {
                success = true,
                summary = "Project memory proposal recorded for review.",
                record,
                authoritative = false
            };
        }
        catch (ArgumentException exception)
        {
            return new { success = false, code = "INVALID_MEMORY_PROPOSAL", message = exception.Message };
        }
    }
}
