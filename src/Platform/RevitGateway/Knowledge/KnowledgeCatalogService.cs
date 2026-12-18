using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Modularis.Revit.Mcp.Gateway.Knowledge;

public sealed class KnowledgeCatalogService
{
    private const int MaximumContentBytes = 2 * 1024 * 1024;
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".md", ".txt", ".json"
    };

    public KnowledgeCatalogService()
    {
        RootDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Modularis", "MCP", "knowledge");
        Directory.CreateDirectory(RootDirectory);
    }

    public string RootDirectory { get; }

    public IReadOnlyList<KnowledgeSourceSummary> GetCatalog()
    {
        return EnumerateSafeFiles()
            .Select(ReadSource)
            .Where(source => source != null)
            .Cast<KnowledgeSource>()
            .Select(source => source.Summary)
            .OrderByDescending(source => source.Priority)
            .ThenBy(source => source.Scope)
            .ThenBy(source => source.Title)
            .ToArray();
    }

    public KnowledgeSource? GetSource(string sourceId)
    {
        if (string.IsNullOrWhiteSpace(sourceId)) return null;
        return EnumerateSafeFiles()
            .Select(ReadSource)
            .FirstOrDefault(source => source != null && string.Equals(source.Summary.Id, sourceId, StringComparison.OrdinalIgnoreCase));
    }

    private IEnumerable<string> EnumerateSafeFiles()
    {
        var root = Path.GetFullPath(RootDirectory).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var pending = new Stack<string>();
        pending.Push(RootDirectory);
        while (pending.Count > 0)
        {
            var directory = pending.Pop();
            IEnumerable<string> subdirectories;
            IEnumerable<string> files;
            try
            {
                subdirectories = Directory.EnumerateDirectories(directory).ToArray();
                files = Directory.EnumerateFiles(directory).ToArray();
            }
            catch (IOException) { continue; }
            catch (UnauthorizedAccessException) { continue; }

            foreach (var subdirectory in subdirectories)
            {
                var info = new DirectoryInfo(subdirectory);
                if ((info.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                var fullPath = Path.GetFullPath(subdirectory).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                if (fullPath.StartsWith(root, StringComparison.OrdinalIgnoreCase)) pending.Push(subdirectory);
            }

            foreach (var file in files)
            {
                var fullPath = Path.GetFullPath(file);
                if (!fullPath.StartsWith(root, StringComparison.OrdinalIgnoreCase)) continue;
                if (!AllowedExtensions.Contains(Path.GetExtension(fullPath))) continue;
                var info = new FileInfo(fullPath);
                if ((info.Attributes & FileAttributes.ReparsePoint) != 0 || info.Length > MaximumContentBytes) continue;
                yield return fullPath;
            }
        }
    }

    private KnowledgeSource? ReadSource(string path)
    {
        try
        {
            var bytes = File.ReadAllBytes(path);
            if (bytes.Length > MaximumContentBytes) return null;
            var text = Encoding.UTF8.GetString(bytes);
            var parsed = ParseFrontMatter(text);
            var relativePath = Path.GetRelativePath(RootDirectory, path).Replace('\\', '/');
            var id = Get(parsed.Metadata, "id") ?? ShortHash(relativePath);
            if (!IsSafeId(id)) id = ShortHash(relativePath);
            var title = Get(parsed.Metadata, "title") ?? Path.GetFileNameWithoutExtension(path);
            var scope = NormalizeScope(Get(parsed.Metadata, "scope"));
            var projectKey = Get(parsed.Metadata, "projectKey") ?? string.Empty;
            var version = Get(parsed.Metadata, "version") ?? "1";
            var priority = int.TryParse(Get(parsed.Metadata, "priority"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedPriority)
                ? Math.Clamp(parsedPriority, -1000, 1000)
                : 0;
            var effectiveUtc = DateTimeOffset.TryParse(Get(parsed.Metadata, "effectiveUtc"), CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var parsedEffective)
                ? parsedEffective
                : (DateTimeOffset?)null;
            var tags = (Get(parsed.Metadata, "tags") ?? string.Empty)
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            var contentHash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
            var summary = new KnowledgeSourceSummary(
                id, title, scope, projectKey, version, effectiveUtc, priority, tags,
                relativePath, File.GetLastWriteTimeUtc(path), contentHash, bytes.Length);
            return new KnowledgeSource(summary, parsed.Content);
        }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }

    private static (Dictionary<string, string> Metadata, string Content) ParseFrontMatter(string text)
    {
        var metadata = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var normalized = text.Replace("\r\n", "\n");
        if (!normalized.StartsWith("---\n", StringComparison.Ordinal)) return (metadata, text);
        var end = normalized.IndexOf("\n---\n", 4, StringComparison.Ordinal);
        if (end < 0) return (metadata, text);
        foreach (var line in normalized[4..end].Split('\n'))
        {
            var separator = line.IndexOf(':');
            if (separator <= 0) continue;
            metadata[line[..separator].Trim()] = line[(separator + 1)..].Trim().Trim('"');
        }
        return (metadata, normalized[(end + 5)..]);
    }

    private static string? Get(IReadOnlyDictionary<string, string> metadata, string key) =>
        metadata.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value) ? value : null;

    private static string NormalizeScope(string? scope) => scope?.ToLowerInvariant() switch
    {
        "project" => "project",
        "company" => "company",
        _ => "company"
    };

    private static bool IsSafeId(string id) => id.Length is > 0 and <= 80 && id.All(character =>
        char.IsLetterOrDigit(character) || character is '-' or '_' or '.');

    private static string ShortHash(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)))[..16].ToLowerInvariant();
}

public sealed record KnowledgeSourceSummary(
    string Id,
    string Title,
    string Scope,
    string ProjectKey,
    string Version,
    DateTimeOffset? EffectiveUtc,
    int Priority,
    string[] Tags,
    string RelativePath,
    DateTime ModifiedUtc,
    string ContentHash,
    long SizeBytes);

public sealed record KnowledgeSource(KnowledgeSourceSummary Summary, string Content);
