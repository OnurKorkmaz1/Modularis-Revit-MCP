using System.Text.Json;

namespace Modularis.Revit.Agent;

public sealed class ChatMessageRecord
{
    public string Role { get; set; } = "user";
    public string Text { get; set; } = string.Empty;
}

public sealed class ChatRecord
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Title { get; set; } = string.Empty;
    public string ProviderId { get; set; } = string.Empty;
    public string? SessionId { get; set; }
    public string DocumentKey { get; set; } = string.Empty;
    public DateTime UpdatedUtc { get; set; } = DateTime.UtcNow;
    public List<ChatMessageRecord> Messages { get; set; } = new();
}

/// <summary>Listede görünen kısa kayıt.</summary>
public sealed record ChatSummary(string Id, string Title, string ProviderId, DateTime UpdatedUtc)
{
    public string Subtitle
    {
        get
        {
            var local = UpdatedUtc.ToLocalTime();
            var age = DateTime.Now - local;
            var when = age.TotalMinutes < 1 ? "Just now"
                : age.TotalHours < 1 ? $"{(int)age.TotalMinutes} min ago"
                : local.Date == DateTime.Today ? "Today " + local.ToString("HH:mm")
                : local.Date == DateTime.Today.AddDays(-1) ? "Yesterday"
                : local.ToString("d MMM");
            var provider = ProviderId == "claude" ? "Claude" : ProviderId == "codex" ? "ChatGPT" : ProviderId;
            return provider + " · " + when;
        }
    }
}

/// <summary>Sohbetleri (kullanıcı ve asistan metinleri) proje başına JSON dosyalarında tutar. Araç adımları saklanmaz.</summary>
public sealed class ChatHistoryStore
{
    private const int MaxChatsPerDocument = 30;
    private readonly string _directory;
    private readonly object _gate = new();

    public ChatHistoryStore(string directory) => _directory = directory;

    public IReadOnlyList<ChatSummary> List(string documentKey)
    {
        lock (_gate)
        {
            var result = new List<ChatSummary>();
            if (!Directory.Exists(_directory)) return result;
            foreach (var file in Directory.EnumerateFiles(_directory, "*.json"))
            {
                var record = Read(file);
                if (record == null || record.DocumentKey != documentKey) continue;
                result.Add(new ChatSummary(record.Id, record.Title, record.ProviderId, record.UpdatedUtc));
            }

            return result.OrderByDescending(item => item.UpdatedUtc).ToList();
        }
    }

    public ChatRecord? Load(string id)
    {
        lock (_gate) return Read(PathFor(id));
    }

    public void Save(ChatRecord record)
    {
        if (record.Messages.Count == 0) return;
        lock (_gate)
        {
            try
            {
                Directory.CreateDirectory(_directory);
                record.UpdatedUtc = DateTime.UtcNow;
                var path = PathFor(record.Id);
                var temporary = path + ".tmp";
                File.WriteAllText(temporary, JsonSerializer.Serialize(record));
                File.Move(temporary, path, true);
                Trim(record.DocumentKey);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Geçmiş en iyi çabayla tutulur.
            }
        }
    }

    public void Delete(string id)
    {
        lock (_gate)
        {
            try
            {
                var path = PathFor(id);
                if (File.Exists(path)) File.Delete(path);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    private void Trim(string documentKey)
    {
        var all = List(documentKey);
        foreach (var old in all.Skip(MaxChatsPerDocument)) Delete(old.Id);
    }

    private string PathFor(string id) => Path.Combine(_directory, new string(id.Where(char.IsLetterOrDigit).ToArray()) + ".json");

    private static ChatRecord? Read(string path)
    {
        try
        {
            return File.Exists(path) ? JsonSerializer.Deserialize<ChatRecord>(File.ReadAllText(path)) : null;
        }
        catch (Exception exception) when (exception is IOException or JsonException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
