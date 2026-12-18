using System.Collections.Concurrent;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Gateway.Memory;

public sealed class ProjectMemoryService
{
    private const int MaximumTitleLength = 200;
    private const int MaximumContentLength = 8000;
    private const int MaximumEvidenceLength = 2000;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly ConcurrentDictionary<string, object> _locks = new(StringComparer.OrdinalIgnoreCase);

    public ProjectMemoryService()
    {
        RootDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Modularis", "MCP", "memory", "projects");
        Directory.CreateDirectory(RootDirectory);
    }

    public string RootDirectory { get; }

    public ProjectMemoryRecord Propose(ProjectMemoryProposal proposal)
    {
        var projectKey = NormalizeProjectKey(proposal.ProjectKey);
        if (string.IsNullOrWhiteSpace(projectKey)) throw new ArgumentException("A valid projectKey is required.");
        var title = Required(proposal.Title, "title", MaximumTitleLength);
        var content = Required(proposal.Content, "content", MaximumContentLength);
        var kind = NormalizeKind(proposal.Kind);
        var evidence = Truncate(proposal.Evidence?.Trim() ?? string.Empty, MaximumEvidenceLength);
        var tags = (proposal.Tags ?? Array.Empty<string>())
            .Select(tag => Truncate(tag.Trim(), 50))
            .Where(tag => tag.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(20).ToArray();
        var record = new ProjectMemoryRecord(
            Guid.NewGuid().ToString("N"), projectKey, kind, "proposed", title, content,
            evidence, tags, DateTimeOffset.UtcNow, string.Empty, null);

        var path = GetProjectPath(projectKey);
        lock (_locks.GetOrAdd(projectKey, _ => new object()))
        {
            File.AppendAllText(path, JsonSerializer.Serialize(record, JsonOptions) + Environment.NewLine);
        }
        return record;
    }

    public IReadOnlyList<ProjectMemoryRecord> GetProject(string projectKey, int limit = 500)
    {
        projectKey = NormalizeProjectKey(projectKey);
        if (string.IsNullOrWhiteSpace(projectKey)) return Array.Empty<ProjectMemoryRecord>();
        var path = GetProjectPath(projectKey);
        if (!File.Exists(path)) return Array.Empty<ProjectMemoryRecord>();
        var records = new List<ProjectMemoryRecord>();
        lock (_locks.GetOrAdd(projectKey, _ => new object()))
        {
            foreach (var line in File.ReadLines(path))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                try
                {
                    var record = JsonSerializer.Deserialize<ProjectMemoryRecord>(line, JsonOptions);
                    if (record != null) records.Add(record);
                }
                catch (JsonException)
                {
                    // A truncated last append must not make older memory unavailable.
                }
            }
        }
        return records.OrderByDescending(record => record.CreatedUtc).Take(Math.Clamp(limit, 1, 2000)).ToArray();
    }

    public static string NormalizeProjectKey(string? projectKey)
    {
        if (string.IsNullOrWhiteSpace(projectKey)) return string.Empty;
        var normalized = new string(projectKey.Trim().ToLowerInvariant()
            .Where(character => char.IsLetterOrDigit(character) || character is '-' or '_').Take(80).ToArray());
        return normalized;
    }

    private string GetProjectPath(string projectKey) => Path.Combine(RootDirectory, projectKey + ".jsonl");

    private static string NormalizeKind(string? kind) => kind?.Trim().ToLowerInvariant() switch
    {
        "decision" => "decision",
        "exception" => "exception",
        "family_preference" => "family_preference",
        "type_preference" => "type_preference",
        _ => "note"
    };

    private static string Required(string? value, string name, int maximumLength)
    {
        value = value?.Trim();
        if (string.IsNullOrWhiteSpace(value)) throw new ArgumentException($"{name} is required.");
        return Truncate(value, maximumLength);
    }

    private static string Truncate(string value, int maximumLength) =>
        value.Length <= maximumLength ? value : value[..maximumLength];
}

public sealed class ProjectMemoryProposal
{
    public string ProjectKey { get; set; } = string.Empty;
    public string Kind { get; set; } = "note";
    public string Title { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public string Evidence { get; set; } = string.Empty;
    public string[] Tags { get; set; } = Array.Empty<string>();
}

public sealed record ProjectMemoryRecord(
    string Id,
    string ProjectKey,
    string Kind,
    string Status,
    string Title,
    string Content,
    string Evidence,
    string[] Tags,
    DateTimeOffset CreatedUtc,
    string ReviewedBy,
    DateTimeOffset? ReviewedUtc);
