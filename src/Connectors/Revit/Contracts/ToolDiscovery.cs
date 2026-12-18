using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Modularis.Revit.Mcp.Contracts;

public sealed class McpToolCapability
{
    public string Id { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Pack { get; set; } = string.Empty;
    public string Risk { get; set; } = string.Empty;
    public bool ReadOnly { get; set; }
    public bool ModifiesModel { get; set; }
    public bool SupportsDryRun { get; set; }
    public string[] Keywords { get; set; } = Array.Empty<string>();
}

public sealed class McpToolSearchRequest
{
    public string Query { get; set; } = string.Empty;
    public string Pack { get; set; } = string.Empty;
    public string Risk { get; set; } = string.Empty;
    public bool? ReadOnly { get; set; }
    public int Limit { get; set; } = 10;
}

public static class McpToolCapabilityCatalog
{
    public static IReadOnlyList<McpToolCapability> All { get; } = Build();

    public static McpToolCapability? Describe(string toolId) =>
        All.FirstOrDefault(tool => tool.Id.Equals(toolId?.Trim(), StringComparison.OrdinalIgnoreCase));

    public static IReadOnlyList<McpToolCapability> Search(McpToolSearchRequest? request)
    {
        request ??= new McpToolSearchRequest();
        var terms = Tokenize(request.Query);
        var limit = Math.Max(1, Math.Min(request.Limit, 50));
        return All
            .Where(tool => string.IsNullOrWhiteSpace(request.Pack) || tool.Pack.Equals(request.Pack.Trim(), StringComparison.OrdinalIgnoreCase))
            .Where(tool => string.IsNullOrWhiteSpace(request.Risk) || tool.Risk.Equals(request.Risk.Trim(), StringComparison.OrdinalIgnoreCase))
            .Where(tool => request.ReadOnly == null || tool.ReadOnly == request.ReadOnly)
            .Select(tool => new { Tool = tool, Score = Score(tool, terms) })
            .Where(item => terms.Length == 0 || item.Score > 0)
            .OrderByDescending(item => item.Score)
            .ThenBy(item => item.Tool.Id.Length)
            .ThenBy(item => item.Tool.Id, StringComparer.OrdinalIgnoreCase)
            .Take(limit)
            .Select(item => item.Tool)
            .ToArray();
    }

    /// <summary>Pack of a tool, from <see cref="McpToolMetadataTable"/>; unknown IDs fall back to Data.</summary>
    public static string ResolvePack(string toolId) =>
        McpToolMetadataTable.TryGet(toolId, out var metadata) && metadata != null ? metadata.Pack : McpToolPacks.Data;

    private static IReadOnlyList<McpToolCapability> Build()
    {
        var fields = typeof(McpProtocol).GetFields(BindingFlags.Public | BindingFlags.Static);
        var descriptions = fields.Where(field => field.Name.EndsWith("Description", StringComparison.Ordinal))
            .ToDictionary(field => field.Name, field => field.GetRawConstantValue() as string ?? string.Empty, StringComparer.Ordinal);
        var tools = fields.Where(field => field.Name.EndsWith("ToolId", StringComparison.Ordinal))
            .Select(field =>
            {
                var id = field.GetRawConstantValue() as string ?? string.Empty;
                var prefix = field.Name.Substring(0, field.Name.Length - "ToolId".Length);
                descriptions.TryGetValue(prefix + "Description", out var description);
                if (!McpToolMetadataTable.TryGet(id, out var metadata) || metadata == null)
                    throw new InvalidOperationException($"Tool '{id}' is declared in McpProtocol but has no entry in McpToolMetadataTable.");
                return Create(id, description ?? string.Empty, metadata.Pack, metadata.Risk.ToString(), metadata.ReadOnly, metadata.ModifiesModel, metadata.SupportsDryRun);
            })
            .Where(tool => tool.Id.Length > 0)
            .ToList();
        tools.Add(Create("propose_project_memory", "Adds an unapproved project-memory proposal for trusted review.", "Data", "GatewayWrite", false, false, false));
        return tools.OrderBy(tool => tool.Id, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    private static McpToolCapability Create(string id, string description, string pack, string risk, bool readOnly, bool modifies, bool dryRun) => new()
    {
        Id = id, Description = description, Pack = pack, Risk = risk, ReadOnly = readOnly,
        ModifiesModel = modifies, SupportsDryRun = dryRun,
        Keywords = Tokenize(id.Replace('_', ' ') + " " + description + " " + pack).Distinct(StringComparer.OrdinalIgnoreCase).ToArray()
    };

    private static int Score(McpToolCapability tool, string[] terms)
    {
        if (terms.Length == 0) return 1;
        var score = 0;
        foreach (var term in terms)
        {
            if (tool.Id.Equals(term, StringComparison.OrdinalIgnoreCase)) score += 100;
            else if (ContainsIgnoreCase(tool.Id, term)) score += 20;
            if (ContainsIgnoreCase(tool.Pack, term)) score += 8;
            if (ContainsIgnoreCase(tool.Description, term)) score += 5;
            if (tool.Keywords.Any(keyword => keyword.StartsWith(term, StringComparison.OrdinalIgnoreCase))) score += 2;
        }
        return score;
    }

    private static string[] Tokenize(string? value) => (value ?? string.Empty)
        .Split(new[] { ' ', '_', '-', '/', ',', '.', ':', ';' }, StringSplitOptions.RemoveEmptyEntries)
        .Select(term => term.Trim().ToLowerInvariant()).Where(term => term.Length > 1).ToArray();

    private static bool ContainsIgnoreCase(string value, string term) =>
        value.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0;
}
