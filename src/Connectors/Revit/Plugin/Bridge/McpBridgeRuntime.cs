using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Context;
using Modularis.Revit.Mcp.Models;
using Modularis.Revit.Mcp.Services;
using Modularis.Revit.Mcp.Tools;
using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Bridge;

public sealed class McpBridgeRuntime : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    private readonly McpSettingsService _settingsService = new();
    private McpExternalEventDispatcher? _dispatcher;
    private NamedPipeBridgeHost? _host;
    private string? _sessionFile;

    private McpBridgeRuntime()
    {
        Registry = new McpToolRegistry();
        Settings = _settingsService.Load();
    }

    public static McpBridgeRuntime Current { get; } = new();
    public McpToolRegistry Registry { get; }
    public McpSettings Settings { get; private set; }
    public McpBridgeState State { get; private set; } = McpBridgeState.Disabled;
    public string ConnectedClient { get; private set; } = string.Empty;
    public string LastError { get; private set; } = string.Empty;
    /// <summary>Gateway'den gelen son isteğin aracı ve zamanı (Connect penceresi "Last request" satırı için).</summary>
    public string LastRequestTool { get; private set; } = string.Empty;
    public DateTime? LastRequestAt { get; private set; }
    public string ActiveDocumentTitle { get; private set; } = "Read when a client connects";
    public int RevitProcessId => Process.GetCurrentProcess().Id;
    public event EventHandler? StateChanged;

    private UIControlledApplication? _application;
    private Modularis.MCP.Shared.DesktopControlChannel? _control;

    public void Initialize(UIControlledApplication application)
    {
        _application = application;
        _control = new Modularis.MCP.Shared.DesktopControlChannel("revit", () => Start(application), Stop,
            () => _host != null);
        _control.Start();
        Settings = _settingsService.Load();
        // Modularis Desktop Revit'i MODULARIS_MCP_AUTOCONNECT=1 ile başlatır: ayar kapalı olsa da köprü açılır.
        var autoConnect = string.Equals(Environment.GetEnvironmentVariable("MODULARIS_MCP_AUTOCONNECT"), "1", StringComparison.Ordinal);
        if (!Settings.EnableOnStartup && !autoConnect && !Modularis.MCP.Shared.DesktopControlChannel.AutoConnectEnabled)
        {
            SetState(McpBridgeState.Disabled);
            return;
        }

        Start(application);
    }

    public void Start(UIControlledApplication application)
    {
        if (_host != null) return;
        try
        {
            McpContextRevisionTracker.Current.Attach(application.ControlledApplication);
            var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
            var pipeName = $"Modularis.Revit.Mcp.{RevitProcessId}.{Guid.NewGuid():N}";
            _dispatcher = new McpExternalEventDispatcher(Registry);
            _host = new NamedPipeBridgeHost(_dispatcher, pipeName, token);
            _host.ConnectionChanged += OnConnectionChanged;
            _host.Start();
            WriteSessionFile(application, pipeName, token);
            SetState(McpBridgeState.Ready);
        }
        catch (Exception exception)
        {
            LastError = exception.Message;
            SetState(McpBridgeState.Error);
        }
    }

    /// <summary>Köprü kapalıysa (ayar ya da Desktop "Disconnect") Agent paneli için açar; açıksa bir şey yapmaz.</summary>
    public bool EnsureStarted()
    {
        if (_host != null) return true;
        if (_application == null) return false;
        Start(_application);
        return _host != null;
    }

    /// <summary>Köprüyü kapatır (Desktop "Disconnect"); Revit açık kalır, Start ile yeniden açılabilir.</summary>
    public void Stop()
    {
        if (_host != null) _host.ConnectionChanged -= OnConnectionChanged;
        _host?.Dispose();
        _dispatcher?.Dispose();
        _host = null;
        _dispatcher = null;
        try { if (!string.IsNullOrWhiteSpace(_sessionFile) && File.Exists(_sessionFile)) File.Delete(_sessionFile); } catch { }
        SetState(McpBridgeState.Disabled);
    }

    public void UpdateSettings(McpSettings settings)
    {
        settings.RequireRevitApproval = true;
        Settings = settings;
        _settingsService.Save(settings);
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void UpdateActiveDocument(string? title)
    {
        ActiveDocumentTitle = string.IsNullOrWhiteSpace(title) ? "No active document" : title;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public string GetServerPath()
    {
        var assemblyDirectory = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? string.Empty;
        return Path.Combine(assemblyDirectory, "MCP", "Modularis.MCP.Revit.Gateway.exe");
    }

    private void WriteSessionFile(UIControlledApplication application, string pipeName, string token)
    {
        Directory.CreateDirectory(McpPaths.SessionsDirectory);
        _sessionFile = McpPaths.SessionFile(RevitProcessId);
        var session = new BridgeSessionInfo
        {
            ProcessId = RevitProcessId,
            PipeName = pipeName,
            SessionToken = token,
            RevitVersion = application.ControlledApplication.VersionNumber,
            ServerPath = GetServerPath(),
            StartedUtc = DateTime.UtcNow
        };
        var temporaryPath = _sessionFile + ".tmp";
        File.WriteAllText(temporaryPath, JsonSerializer.Serialize(session, JsonOptions));
#if REVIT2025_OR_GREATER
        File.Move(temporaryPath, _sessionFile, true);
#else
        if (File.Exists(_sessionFile)) File.Delete(_sessionFile);
        File.Move(temporaryPath, _sessionFile);
#endif
    }

    private void OnConnectionChanged(object? sender, McpBridgeConnectionEventArgs args)
    {
        ConnectedClient = args.ClientName;
        if (!string.IsNullOrWhiteSpace(args.ToolId))
        {
            LastRequestTool = args.ToolId;
            LastRequestAt = DateTime.Now;
        }
        LastError = args.Error;
        SetState(args.State == McpBridgeState.Disconnected ? McpBridgeState.Ready : args.State);
    }

    private void SetState(McpBridgeState state)
    {
        State = state;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        _control?.Dispose();
        McpContextRevisionTracker.Current.Dispose();
        if (_host != null) _host.ConnectionChanged -= OnConnectionChanged;
        _host?.Dispose();
        _dispatcher?.Dispose();
        _host = null;
        _dispatcher = null;
        try
        {
            if (!string.IsNullOrWhiteSpace(_sessionFile) && File.Exists(_sessionFile)) File.Delete(_sessionFile);
        }
        catch { }
        SetState(McpBridgeState.Disabled);
    }
}
