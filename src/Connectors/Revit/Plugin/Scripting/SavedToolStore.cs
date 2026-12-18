using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Scripting;

public sealed class SavedToolRecord
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string CreatedAt { get; set; } = string.Empty;
    public int RunCount { get; set; }
    public string? LastRunAt { get; set; }
}

public static class SavedToolStore
{
    private static readonly object Sync = new();
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private static string StorePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "Modularis", "MCP", "saved-tools", "tools.json");

    public static IReadOnlyList<SavedToolRecord> List()
    {
        lock (Sync) return ReadAll();
    }

    public static SavedToolRecord? Find(string idOrName)
    {
        if (string.IsNullOrWhiteSpace(idOrName)) return null;
        var key = idOrName.Trim();
        lock (Sync)
        {
            var all = ReadAll();
            return all.FirstOrDefault(t => string.Equals(t.Id, key, StringComparison.OrdinalIgnoreCase))
                ?? all.FirstOrDefault(t => string.Equals(t.Name, key, StringComparison.OrdinalIgnoreCase));
        }
    }

    public static SavedToolRecord Save(string name, string description, string code)
    {
        var cleanName = string.IsNullOrWhiteSpace(name) ? "Custom Revit Tool" : name.Trim();
        if (cleanName.Length > 80) cleanName = cleanName.Substring(0, 80);
        var cleanDesc = (description ?? string.Empty).Trim();
        if (cleanDesc.Length > 240) cleanDesc = cleanDesc.Substring(0, 240);

        lock (Sync)
        {
            var all = ReadAll();
            var slug = Slugify(cleanName);
            var id = slug;
            var suffix = 2;
            while (all.Any(t => string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase)))
                id = $"{slug}_{suffix++}";

            var record = new SavedToolRecord
            {
                Id = id,
                Name = cleanName,
                Description = cleanDesc,
                Code = code,
                CreatedAt = DateTime.UtcNow.ToString("O"),
                RunCount = 0
            };
            all.Insert(0, record);
            WriteAll(all);
            return record;
        }
    }

    public static bool Delete(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return false;
        lock (Sync)
        {
            var all = ReadAll();
            var removed = all.RemoveAll(t => string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase));
            if (removed > 0) WriteAll(all);
            return removed > 0;
        }
    }

    public static void MarkRun(string id)
    {
        lock (Sync)
        {
            var all = ReadAll();
            var item = all.FirstOrDefault(t => string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase));
            if (item == null) return;
            item.RunCount++;
            item.LastRunAt = DateTime.UtcNow.ToString("O");
            WriteAll(all);
        }
    }

    public static bool TryExtractExecuteCode(string? inputJson, out string code, out string purpose)
    {
        code = string.Empty;
        purpose = string.Empty;
        if (string.IsNullOrWhiteSpace(inputJson)) return false;
        try
        {
            using var doc = JsonDocument.Parse(inputJson!);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return false;

            if (root.TryGetProperty("arguments", out var argsEl) && argsEl.ValueKind == JsonValueKind.Object)
                root = argsEl;
            else if (root.TryGetProperty("args", out var argsEl2) && argsEl2.ValueKind == JsonValueKind.Object)
                root = argsEl2;

            if (root.TryGetProperty("code", out var codeEl) && codeEl.ValueKind == JsonValueKind.String)
                code = codeEl.GetString() ?? string.Empty;
            if (root.TryGetProperty("purpose", out var purpEl) && purpEl.ValueKind == JsonValueKind.String)
                purpose = purpEl.GetString() ?? string.Empty;

            return !string.IsNullOrWhiteSpace(code);
        }
        catch
        {
            return false;
        }
    }

    private static List<SavedToolRecord> ReadAll()
    {
        try
        {
            if (!File.Exists(StorePath)) return new List<SavedToolRecord>();
            var json = File.ReadAllText(StorePath);
            return JsonSerializer.Deserialize<List<SavedToolRecord>>(json, JsonOptions) ?? new List<SavedToolRecord>();
        }
        catch
        {
            return new List<SavedToolRecord>();
        }
    }

    private static void WriteAll(List<SavedToolRecord> items)
    {
        var dir = Path.GetDirectoryName(StorePath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(StorePath, JsonSerializer.Serialize(items, JsonOptions));
    }

    private static string Slugify(string text)
    {
        var chars = text.ToLowerInvariant()
            .Select(c => char.IsLetterOrDigit(c) ? c : '_')
            .ToArray();
        var s = new string(chars);
        while (s.Contains("__")) s = s.Replace("__", "_");
        s = s.Trim('_');
        if (s.Length > 40) s = s.Substring(0, 40).Trim('_');
        return string.IsNullOrEmpty(s) ? "saved_tool" : s;
    }
}
