using ModelContextProtocol.Server;
using Modularis.Revit.Mcp.Gateway.Memory;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Gateway.Resources;

[McpServerResourceType]
public sealed class ProjectMemoryResources
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly ProjectMemoryService _memory;

    public ProjectMemoryResources(ProjectMemoryService memory)
    {
        _memory = memory;
    }

    [McpServerResource(
        UriTemplate = "modularis://memory/projects/{projectKey}",
        Name = "project_memory",
        Title = "Modularis Project Memory",
        MimeType = "application/json")]
    public string GetProjectMemory(string projectKey)
    {
        var normalized = ProjectMemoryService.NormalizeProjectKey(projectKey);
        var records = _memory.GetProject(normalized);
        return JsonSerializer.Serialize(new
        {
            schemaVersion = 1,
            capturedUtc = DateTime.UtcNow,
            projectKey = normalized,
            recordCount = records.Count,
            authoritativeCount = records.Count(record => record.Status == "accepted"),
            proposedCount = records.Count(record => record.Status == "proposed"),
            records
        }, JsonOptions);
    }
}
