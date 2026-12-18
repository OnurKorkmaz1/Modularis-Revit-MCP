using ModelContextProtocol.Server;
using Modularis.Revit.Mcp.Gateway.Knowledge;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Gateway.Resources;

[McpServerResourceType]
public sealed class KnowledgeResources
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly KnowledgeCatalogService _catalog;

    public KnowledgeResources(KnowledgeCatalogService catalog)
    {
        _catalog = catalog;
    }

    [McpServerResource(
        UriTemplate = "modularis://knowledge/catalog",
        Name = "knowledge_catalog",
        Title = "Modularis Knowledge Catalog",
        MimeType = "application/json")]
    public string GetCatalog()
    {
        var sources = _catalog.GetCatalog();
        return JsonSerializer.Serialize(new
        {
            schemaVersion = 1,
            capturedUtc = DateTime.UtcNow,
            sourceCount = sources.Count,
            sources
        }, JsonOptions);
    }

    [McpServerResource(
        UriTemplate = "modularis://knowledge/sources/{sourceId}",
        Name = "knowledge_source",
        Title = "Modularis Knowledge Source",
        MimeType = "application/json")]
    public string GetSource(string sourceId)
    {
        var source = _catalog.GetSource(sourceId);
        object payload = source == null
            ? new { success = false, code = "KNOWLEDGE_SOURCE_NOT_FOUND", sourceId }
            : new { success = true, sourceId, source };
        return JsonSerializer.Serialize(payload, JsonOptions);
    }
}
