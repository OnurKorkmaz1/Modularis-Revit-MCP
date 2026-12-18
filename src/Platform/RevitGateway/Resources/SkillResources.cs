using System.Text.Json;
using ModelContextProtocol.Server;
using Modularis.Revit.Mcp.Contracts;

namespace Modularis.Revit.Mcp.Gateway.Resources;

[McpServerResourceType]
public sealed class SkillResources
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [McpServerResource(
        UriTemplate = "modularis://skills/catalog",
        Name = "skill_catalog",
        Title = "Modularis Skill Catalog",
        MimeType = "application/json")]
    public string GetCatalog() => JsonSerializer.Serialize(new
    {
        schemaVersion = 1,
        skillCount = McpSkillRegistry.All.Count,
        skills = McpSkillRegistry.All
    }, JsonOptions);

    [McpServerResource(
        UriTemplate = "modularis://skills/{skillId}",
        Name = "skill_definition",
        Title = "Modularis Skill Definition",
        MimeType = "application/json")]
    public string GetSkill(string skillId)
    {
        var skill = McpSkillRegistry.Describe(skillId);
        object payload = skill == null
            ? new { success = false, code = "SKILL_NOT_FOUND", skillId }
            : new { success = true, skill };
        return JsonSerializer.Serialize(payload, JsonOptions);
    }
}
