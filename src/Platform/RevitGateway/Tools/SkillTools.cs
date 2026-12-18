using System.ComponentModel;
using ModelContextProtocol.Server;
using Modularis.Revit.Mcp.Contracts;

namespace Modularis.Revit.Mcp.Gateway.Tools;

[McpServerToolType]
public sealed class SkillTools
{
    [McpServerTool(Name = "search_skills", ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true)]
    [Description("Searches versioned Modularis skills by task, domain, kind, or readiness. Planned skills are explicitly marked non-executable.")]
    public object SearchSkills(McpSkillSearchRequest request)
    {
        var results = McpSkillRegistry.Search(request);
        return new { success = true, count = results.Count, totalAvailable = McpSkillRegistry.All.Count, results };
    }

    [McpServerTool(Name = "describe_skill", ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true)]
    [Description("Returns the versioned contract, dependencies, ordered steps, execution mode, and validation criteria for one exact Modularis skill ID.")]
    public object DescribeSkill(string skillId)
    {
        var skill = McpSkillRegistry.Describe(skillId);
        return skill == null
            ? new { success = false, code = "SKILL_NOT_FOUND", message = $"Skill '{skillId}' is not registered.", skill = (object?)null }
            : new { success = true, skill = (object)skill };
    }
}
