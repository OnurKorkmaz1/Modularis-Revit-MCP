using Modularis.Revit.Agent;
using Modularis.Revit.Agent.Providers;
using Modularis.Revit.Mcp.Bridge;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Agent;

/// <summary>Panelin ortak servisleri: sağlayıcılar, oturum kaydı, çalışma klasörleri, ayarlar ve köprü kontrolü.</summary>
internal sealed class AgentHost
{
    private AgentPanelViewModel? _viewModel;

    private AgentHost()
    {
        Providers = new IAgentProvider[] { new ClaudeCodeProvider(), new CodexProvider() };
        Sessions = new AgentSessionStore(Path.Combine(RootDirectory, "sessions.json"));
        History = new ChatHistoryStore(Path.Combine(RootDirectory, "history"));
    }

    public static AgentHost Current { get; } = new();

    public IReadOnlyList<IAgentProvider> Providers { get; }
    public AgentSessionStore Sessions { get; }
    public ChatHistoryStore History { get; }
    public event Action? ShutdownRequested;

    public static string RootDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Modularis", "Agent");

    private static string SettingsPath => Path.Combine(RootDirectory, "panel-settings.json");

    public AgentPanelViewModel CreateViewModel() => _viewModel ??= new AgentPanelViewModel(this);

    public void Shutdown() => ShutdownRequested?.Invoke();

    public string GatewayPath => McpBridgeRuntime.Current.GetServerPath();
    public int RevitProcessId => McpBridgeRuntime.Current.RevitProcessId;

    /// <summary>Panelden kullanıldığında Modularis köprüsü kapalıysa açar.</summary>
    public bool EnsureBridge(out string error)
    {
        error = string.Empty;
        var runtime = McpBridgeRuntime.Current;
        if (!File.Exists(runtime.GetServerPath()))
        {
            error = "Modularis.MCP.Revit.Gateway.exe was not found next to the add-in. Rebuild or reinstall Modularis Revit MCP.";
            return false;
        }

        if (!runtime.EnsureStarted())
        {
            error = string.IsNullOrWhiteSpace(runtime.LastError)
                ? "The Modularis bridge could not be started."
                : "The Modularis bridge could not be started: " + runtime.LastError;
            return false;
        }

        return true;
    }

    /// <summary>Çalışma klasörü: sağlayıcı programı bu klasörde çalışır; proje başına ayrıdır.</summary>
    public string WorkingDirectoryFor(string documentKey)
    {
        var safe = new string(documentKey.Select(character => char.IsLetterOrDigit(character) || character is '-' or '_' ? character : '_').ToArray());
        if (safe.Length == 0) safe = "no-document";
        if (safe.Length > 60) safe = safe.Substring(0, 60);
        var directory = Path.Combine(RootDirectory, "work", safe);
        Directory.CreateDirectory(directory);
        return directory;
    }

    public AgentPanelSettings LoadSettings()
    {
        try
        {
            if (File.Exists(SettingsPath))
                return JsonSerializer.Deserialize<AgentPanelSettings>(File.ReadAllText(SettingsPath)) ?? new AgentPanelSettings();
        }
        catch (Exception exception) when (exception is IOException or JsonException or UnauthorizedAccessException)
        {
            // Bozuk ayar dosyası varsayılanlarla değiştirilir.
        }

        return new AgentPanelSettings();
    }

    public void SaveSettings(AgentPanelSettings settings)
    {
        try
        {
            Directory.CreateDirectory(RootDirectory);
            File.WriteAllText(SettingsPath, JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Ayarlar kaydedilemezse panel yine çalışır.
        }
    }
}

internal sealed class AgentPanelSettings
{
    public string ProviderId { get; set; } = "claude";
    public AgentMode Mode { get; set; } = AgentMode.Edit;
    public bool ClarifyFirst { get; set; }
    public string? ClaudePath { get; set; }
    public string? CodexPath { get; set; }
    public string? ClaudeModel { get; set; }
    public string? CodexModel { get; set; }
    public List<SavedCommand> SavedCommands { get; set; } = new();
}

internal sealed class SavedCommand
{
    public string Name { get; set; } = string.Empty;
    public string Prompt { get; set; } = string.Empty;
}
