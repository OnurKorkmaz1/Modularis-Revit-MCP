using System.Text.Json;

namespace Modularis.Revit.Agent;

/// <summary>Sağlayıcı oturum kimliklerini (proje başına) dosyada tutar; panel yeniden açılınca sohbet sürer.</summary>
public sealed class AgentSessionStore
{
    private readonly string _path;
    private readonly object _gate = new();

    public AgentSessionStore(string path) => _path = path;

    public static string Key(string providerId, string documentKey) => providerId + "|" + documentKey;

    public string? Get(string key)
    {
        lock (_gate)
        {
            var map = Load();
            return map.TryGetValue(key, out var value) ? value : null;
        }
    }

    public void Set(string key, string sessionId)
    {
        if (string.IsNullOrWhiteSpace(sessionId)) return;
        lock (_gate)
        {
            var map = Load();
            map[key] = sessionId;
            Save(map);
        }
    }

    public void Remove(string key)
    {
        lock (_gate)
        {
            var map = Load();
            if (map.Remove(key)) Save(map);
        }
    }

    private Dictionary<string, string> Load()
    {
        try
        {
            if (!File.Exists(_path)) return new Dictionary<string, string>();
            return JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(_path))
                   ?? new Dictionary<string, string>();
        }
        catch (Exception exception) when (exception is IOException or JsonException or UnauthorizedAccessException)
        {
            return new Dictionary<string, string>();
        }
    }

    private void Save(Dictionary<string, string> map)
    {
        try
        {
            var directory = Path.GetDirectoryName(_path);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            var temporary = _path + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(map, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temporary, _path, true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Oturum kaydı en iyi çabayla tutulur; yazılamazsa sohbet yine çalışır.
        }
    }
}
