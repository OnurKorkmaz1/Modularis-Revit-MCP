using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Modularis.Revit.Mcp.Bridge;
using Modularis.Revit.Mcp.Models;
using Modularis.Revit.Mcp.Services;
using Modularis.Revit.Mcp.Tools.Packs;
using System;
using System.ComponentModel;
using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Data;
using System.Windows.Threading;

namespace Modularis.Revit.Mcp.ViewModels;

public sealed partial class McpConnectViewModel : ObservableObject, IDisposable
{
    private readonly McpBridgeRuntime _runtime = McpBridgeRuntime.Current;
    private readonly McpClientConfigurationService _configurationService = new();
    private readonly Dispatcher _dispatcher;

    public McpConnectViewModel()
    {
        _dispatcher = Dispatcher.CurrentDispatcher;
        Clients = new ObservableCollection<string> { "Claude Desktop", "Claude Code", "Cursor", "Codex CLI", "Other MCP Client" };
        SelectedClient = Clients[0];
        ToolItemsView = CollectionViewSource.GetDefaultView(ToolItems);
        ToolItemsView.GroupDescriptions.Add(new PropertyGroupDescription(nameof(McpToolDisplayItem.Pack)));
        ToolPacks.Add(new McpToolPackFilter(string.Empty, "All categories"));
        foreach (var pack in ToolPackCatalog.All) ToolPacks.Add(new McpToolPackFilter(pack.Key, pack.DisplayName));
        SelectedToolPack = ToolPacks[0];
        _runtime.StateChanged += RuntimeOnStateChanged;
        Refresh();
    }

    public ObservableCollection<string> Clients { get; }
    public ObservableCollection<McpToolDisplayItem> ToolItems { get; } = [];
    public ObservableCollection<McpToolPackFilter> ToolPacks { get; } = [];
    public ICollectionView ToolItemsView { get; }
    public string[] Tools => _runtime.Registry.Tools
        .OrderBy(tool => tool.Id)
        .Select(tool => $"{tool.Id}  ·  {tool.Risk}")
        .ToArray();

    [ObservableProperty] private string selectedClient = string.Empty;
    [ObservableProperty] private string bridgeStatus = string.Empty;
    [ObservableProperty] private string serverAvailability = string.Empty;
    [ObservableProperty] private string activeDocument = string.Empty;
    [ObservableProperty] private string connectedClient = string.Empty;
    [ObservableProperty] private string lastRequestText = "No requests yet";
    [ObservableProperty] private string feedback = string.Empty;
    [ObservableProperty] private bool enableOnStartup;
    [ObservableProperty] private bool allowModelModifications;
    [ObservableProperty] private bool diagnosticLogging;
    [ObservableProperty] private string activeTab = "Connection";
    [ObservableProperty] private int selectedTabIndex;
    [ObservableProperty] private string toolSearch = string.Empty;
    [ObservableProperty] private McpToolPackFilter? selectedToolPack;

    public bool IsConnectionTab => ActiveTab == "Connection";
    public bool IsToolsTab => ActiveTab == "Tools";
    public bool IsSettingsTab => ActiveTab == "Settings";
    public string ToolCountText
    {
        get
        {
            var total = _runtime.Registry.Tools.Count;
            return ToolItems.Count == total ? $"{total} tools" : $"{ToolItems.Count} / {total} tools";
        }
    }
    public string ReadyStatusText => _runtime.State is McpBridgeState.Ready or McpBridgeState.Connected ? "●  Ready" : $"●  {_runtime.State}";

    partial void OnActiveTabChanged(string value)
    {
        OnPropertyChanged(nameof(IsConnectionTab));
        OnPropertyChanged(nameof(IsToolsTab));
        OnPropertyChanged(nameof(IsSettingsTab));
    }

    partial void OnSelectedTabIndexChanged(int value)
    {
        ActiveTab = value switch
        {
            1 => "Tools",
            2 => "Settings",
            _ => "Connection"
        };
    }

    partial void OnToolSearchChanged(string value) => RefreshToolItems();
    partial void OnSelectedToolPackChanged(McpToolPackFilter? value) => RefreshToolItems();

    [RelayCommand]
    private void ConnectClient()
    {
        try
        {
            if (SelectedClient == "Claude Desktop")
            {
                Feedback = _configurationService.ConfigureClaudeDesktop();
                return;
            }

            if (SelectedClient == "Codex CLI")
            {
                Feedback = _configurationService.ConfigureCodexCli();
                return;
            }

            Clipboard.SetText(_configurationService.CreateConfigurationSnippet(SelectedClient));
            Feedback = $"{SelectedClient} configuration copied. Add it to the client's MCP settings and restart the client.";
        }
        catch (Exception exception)
        {
            Feedback = exception.Message;
        }
    }

    [RelayCommand]
    private void CopyConfiguration()
    {
        Clipboard.SetText(_configurationService.CreateConfigurationSnippet(SelectedClient));
        Feedback = "Configuration copied to the clipboard.";
    }

    [RelayCommand]
    private void DisconnectClient()
    {
        try
        {
            Feedback = SelectedClient == "Claude Desktop"
                ? _configurationService.DisconnectClaudeDesktop()
                : SelectedClient == "Codex CLI"
                    ? _configurationService.DisconnectCodexCli()
                : "Remove the copied Modularis entry from the external client's MCP settings, then restart that client.";
        }
        catch (Exception exception)
        {
            Feedback = exception.Message;
        }
    }

    [RelayCommand]
    private void SaveSettings()
    {
        _runtime.UpdateSettings(new McpSettings
        {
            EnableOnStartup = EnableOnStartup,
            AllowModelModifications = false,
            RequireRevitApproval = true,
            DiagnosticLogging = DiagnosticLogging
        });
        Feedback = "MCP settings saved. Model modifications remain disabled in this milestone.";
    }

    [RelayCommand]
    private void RunDiagnostics()
    {
        Feedback = File.Exists(_runtime.GetServerPath())
            ? $"Bridge {_runtime.State}; server executable found; Revit PID {_runtime.RevitProcessId}."
            : "Bridge is available, but Modularis.MCP.Revit.Gateway.exe is missing from the MCP deployment folder.";
    }

    private void RuntimeOnStateChanged(object? sender, EventArgs e) => _dispatcher.Invoke(Refresh);

    private void Refresh()
    {
        BridgeStatus = _runtime.State.ToString();
        ServerAvailability = File.Exists(_runtime.GetServerPath()) ? "Available" : "Not installed";
        ActiveDocument = _runtime.ActiveDocumentTitle;
        ConnectedClient = string.IsNullOrWhiteSpace(_runtime.ConnectedClient) ? "None" : _runtime.ConnectedClient;
        LastRequestText = _runtime.LastRequestAt is { } at
            ? $"{at:HH:mm:ss}  ·  {_runtime.LastRequestTool}" + (string.IsNullOrWhiteSpace(_runtime.ConnectedClient) ? string.Empty : $"  ·  {_runtime.ConnectedClient}")
            : "No requests yet";
        EnableOnStartup = _runtime.Settings.EnableOnStartup;
        AllowModelModifications = false;
        DiagnosticLogging = _runtime.Settings.DiagnosticLogging;
        RefreshToolItems();
        OnPropertyChanged(nameof(ReadyStatusText));
    }

    private void RefreshToolItems()
    {
        var search = ToolSearch.Trim();
        var selectedPack = SelectedToolPack?.Key;
        var items = _runtime.Registry.Tools
            .Where(tool => string.IsNullOrWhiteSpace(selectedPack) || string.Equals(tool.Pack, selectedPack, StringComparison.Ordinal))
            .Where(tool => string.IsNullOrWhiteSpace(search)
                           || tool.Id.Contains(search, StringComparison.OrdinalIgnoreCase)
                           || tool.Description.Contains(search, StringComparison.OrdinalIgnoreCase)
                           || tool.Pack.Contains(search, StringComparison.OrdinalIgnoreCase))
            .Select(tool =>
            {
                var pack = ToolPackCatalog.All.FirstOrDefault(item => item.Key == tool.Pack);
                return new McpToolDisplayItem(
                    tool.Id,
                    pack?.DisplayName ?? tool.Pack,
                    pack?.Description ?? string.Empty,
                    tool.Description,
                    tool.Risk.ToString().ToUpperInvariant());
            })
            .OrderBy(tool => tool.Pack)
            .ThenBy(tool => tool.Id)
            .ToList();

        ToolItems.Clear();
        foreach (var item in items) ToolItems.Add(item);
        OnPropertyChanged(nameof(ToolCountText));
    }

    public void Dispose() => _runtime.StateChanged -= RuntimeOnStateChanged;
}

public sealed record McpToolDisplayItem(
    string Id,
    string Pack,
    string PackDescription,
    string Description,
    string Risk);

public sealed record McpToolPackFilter(string Key, string DisplayName);
