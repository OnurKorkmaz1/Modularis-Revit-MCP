namespace Modularis.MCP.Optimization;

/// <summary>
/// Tüm Modularis MCP sunucuları için ortak token optimizasyonu ayarları.
/// Ortam değişkenleri: MODULARIS_MCP_TOKEN_LOG=1 (ölçüm günlüğü), MODULARIS_MCP_OPT=off (hepsini kapat).
/// </summary>
public sealed class OptimizationOptions
{
    /// <summary>Her araca kopyalanan outputSchema'yı araç listesinden çıkarır (sonuç yine structuredContent olarak döner).</summary>
    public bool StripOutputSchemas { get; set; } = true;

    /// <summary>Tek bir araç sonucunun metin içeriği için üst sınır (karakter). 0 = sınırsız.</summary>
    public int MaxResultTextChars { get; set; } = 60_000;

    /// <summary>tools/list ve çağrı boyutlarını stderr'e "[modularis-opt] ..." olarak yazar.</summary>
    public bool LogTokens { get; set; } = string.Equals(Environment.GetEnvironmentVariable("MODULARIS_MCP_TOKEN_LOG"), "1", StringComparison.Ordinal);

    /// <summary>
    /// tools/list'te gösterilecek çekirdek araç adları. Boşsa tembel keşif kapalıdır ve tüm araçlar listelenir.
    /// Doluysa yalnızca bunlar ve find_tools / get_tool_schema / call_tool listelenir; diğer araçlar adla yine çağrılabilir.
    /// </summary>
    public HashSet<string> CoreTools { get; set; } = new(StringComparer.Ordinal);

    /// <summary>Tembel keşif açık mı. MODULARIS_MCP_LAZY=off ile kapatılır.</summary>
    public bool LazyDiscovery { get; set; } = !string.Equals(Environment.GetEnvironmentVariable("MODULARIS_MCP_LAZY"), "off", StringComparison.OrdinalIgnoreCase);

    internal bool LazyActive => LazyDiscovery && CoreTools.Count > 0;

    /// <summary>
    /// Yerel kullanım günlüğü: her araç çağrısı için araç adı, sonuç ve tahmini token boyutu
    /// <c>%LOCALAPPDATA%\Modularis\MCP\usage\&lt;ürün&gt;-yyyyMMdd.jsonl</c> dosyasına eklenir. Argümanlar ve sonuç içeriği yazılmaz.
    /// Çekirdek araç listesini ve Desktop sayaçlarını gerçek kullanıma göre seçmek içindir. MODULARIS_MCP_USAGE=off ile kapatılır.
    /// </summary>
    public bool UsageLog { get; set; } = !string.Equals(Environment.GetEnvironmentVariable("MODULARIS_MCP_USAGE"), "off", StringComparison.OrdinalIgnoreCase);

    /// <summary>Kullanım günlüğü dosya öneki (ör. "revit"). Boşsa giriş derlemesinin adı kullanılır.</summary>
    public string ProductName { get; set; } = string.Empty;

    /// <summary>
    /// Araç bir istisna fırlattığında gerçek nedeni (istisna türü, mesaj, iç istisnalar, COM HRESULT) istemciye döndürür.
    /// Kapalıyken MCP SDK yalnızca "An error occurred invoking '...'." yazar ve neden kaybolur. MODULARIS_MCP_ERRORS=generic ile kapatılır.
    /// </summary>
    public bool SurfaceToolErrors { get; set; } = !string.Equals(Environment.GetEnvironmentVariable("MODULARIS_MCP_ERRORS"), "generic", StringComparison.OrdinalIgnoreCase);

    public bool Disabled { get; set; } = string.Equals(Environment.GetEnvironmentVariable("MODULARIS_MCP_OPT"), "off", StringComparison.OrdinalIgnoreCase);
}
