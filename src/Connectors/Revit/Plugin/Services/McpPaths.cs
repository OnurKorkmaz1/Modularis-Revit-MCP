using System;
using System.IO;

namespace Modularis.Revit.Mcp.Services;

internal static class McpPaths
{
    // Ayarlar ve günlükler eski RevitAddIn MCP'sinden ayrı tutulur (aynı Revit'te ikisi birlikte yüklenebilir).
    public static string RootDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Modularis", "MCP", "revit");

    // Oturum dosyaları diğer Modularis bağlayıcılarıyla aynı klasörde: %LOCALAPPDATA%\Modularis\MCP\sessions\revit-<pid>.json
    public static string SessionsDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Modularis", "MCP", "sessions");

    public static string SessionFile(int processId) => Path.Combine(SessionsDirectory, $"revit-{processId}.json");
    public static string LogsDirectory => Path.Combine(RootDirectory, "Logs");
    public static string SettingsFile => Path.Combine(RootDirectory, "settings.json");
}
