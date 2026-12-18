using System.Text.Json;
using ModelContextProtocol.Protocol;

namespace Modularis.MCP.Optimization;

/// <summary>Araç çağrılarını yerel JSONL dosyasına sayar (araç adı, sonuç, tahmini token). Argüman ve içerik yazılmaz.</summary>
internal static class UsageLog
{
    private static readonly object Gate = new();

    public static void Record(OptimizationOptions options, CallToolRequestParams? request, CallToolResult result, int tokens)
    {
        try
        {
            var name = request?.Name ?? string.Empty;
            string? via = null;
            // call_tool / call_modify_tool meta araçları gerçek aracı "name" argümanında taşır; asıl araç sayılır.
            if ((name == LazyDiscoveryTools.CallToolName || name == LazyDiscoveryTools.CallModifyToolName) && request?.Arguments != null
                && request.Arguments.TryGetValue("name", out var inner) && inner.ValueKind == JsonValueKind.String)
            {
                via = name;
                name = inner.GetString() ?? name;
            }
            if (string.IsNullOrEmpty(name)) return;

            var product = string.IsNullOrWhiteSpace(options.ProductName)
                ? (System.Reflection.Assembly.GetEntryAssembly()?.GetName().Name ?? "mcp")
                : options.ProductName;
            var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Modularis", "MCP", "usage");
            var line = JsonSerializer.Serialize(new
            {
                t = DateTimeOffset.Now.ToString("o"),
                tool = name,
                ok = Succeeded(result),
                tokens,
                via = via ?? "direct"
            });
            lock (Gate)
            {
                Directory.CreateDirectory(directory);
                File.AppendAllText(Path.Combine(directory, $"{product}-{DateTime.Now:yyyyMMdd}.jsonl"), line + "\n");
            }
        }
        catch
        {
            // Günlük hataları araç çağrısını etkilememeli.
        }
    }

    /// <summary>
    /// Araç hataları çoğunlukla IsError=true ile değil, {"success":false,...} gövdesiyle döner (BridgeResponse); ikisi de başarısızlık sayılır.
    /// Gövdenin başı kontrol edilir: "success" en üst düzey ilk alandır, iç içe alanlar yanlış sonuç vermez.
    /// </summary>
    private static bool Succeeded(CallToolResult result)
    {
        if (result.IsError == true) return false;
        try
        {
            foreach (var block in result.Content)
            {
                if (block is TextContentBlock text && StartsWithSuccessFalse(text.Text)) return false;
            }
            if (result.StructuredContent != null && StartsWithSuccessFalse(JsonSerializer.Serialize(result.StructuredContent))) return false;
        }
        catch
        {
            // Sonuç okunamazsa başarılı varsayılır; günlük araç çağrısını etkilemez.
        }
        return true;
    }

    private static bool StartsWithSuccessFalse(string? json)
    {
        if (string.IsNullOrEmpty(json)) return false;
        var head = json.AsSpan(0, Math.Min(json.Length, 40)).ToString();
        head = head.Replace(" ", string.Empty).Replace("\n", string.Empty);
        return head.StartsWith("{\"success\":false", StringComparison.OrdinalIgnoreCase);
    }
}
