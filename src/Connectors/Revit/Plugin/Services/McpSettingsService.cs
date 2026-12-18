using Modularis.Revit.Mcp.Models;
using System;
using System.IO;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Services;

public sealed class McpSettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public McpSettings Load()
    {
        try
        {
            if (!File.Exists(McpPaths.SettingsFile)) return new McpSettings();
            var settings = JsonSerializer.Deserialize<McpSettings>(File.ReadAllText(McpPaths.SettingsFile), JsonOptions)
                           ?? new McpSettings();
            settings.RequireRevitApproval = true;
            return settings;
        }
        catch
        {
            return new McpSettings();
        }
    }

    public void Save(McpSettings settings)
    {
        settings.RequireRevitApproval = true;
        Directory.CreateDirectory(McpPaths.RootDirectory);
        var temporaryPath = McpPaths.SettingsFile + ".tmp";
        File.WriteAllText(temporaryPath, JsonSerializer.Serialize(settings, JsonOptions));
#if REVIT2025_OR_GREATER
        File.Move(temporaryPath, McpPaths.SettingsFile, true);
#else
        if (File.Exists(McpPaths.SettingsFile)) File.Delete(McpPaths.SettingsFile);
        File.Move(temporaryPath, McpPaths.SettingsFile);
#endif
    }
}
