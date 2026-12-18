using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Modularis.Revit.Mcp.Contracts;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Gateway.Bridge;

/// <summary>
/// Stops a client-launched MCP host when its Revit owner exits.
/// </summary>
public sealed class RevitSessionLifetimeMonitor : BackgroundService
{
    private static readonly TimeSpan StartupGracePeriod = TimeSpan.FromSeconds(15);
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly BridgeClientOptions _options;
    private readonly IHostApplicationLifetime _lifetime;
    private readonly ILogger<RevitSessionLifetimeMonitor> _logger;

    public RevitSessionLifetimeMonitor(
        BridgeClientOptions options,
        IHostApplicationLifetime lifetime,
        ILogger<RevitSessionLifetimeMonitor> logger)
    {
        _options = options;
        _lifetime = lifetime;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Without an explicit Revit PID this process may be a shared MCP host;
        // only session-scoped hosts should follow Revit's lifetime.
        if (!_options.RevitProcessId.HasValue) return;

        var startupDeadline = DateTime.UtcNow + StartupGracePeriod;
        while (!stoppingToken.IsCancellationRequested)
        {
            if (DateTime.UtcNow >= startupDeadline && !IsRevitSessionAlive(_options.RevitProcessId.Value))
            {
                _logger.LogInformation(
                    "Revit session {ProcessId} is no longer active; stopping MCP server.",
                    _options.RevitProcessId.Value);
                _lifetime.StopApplication();
                return;
            }

            await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken).ConfigureAwait(false);
        }
    }

    private static bool IsRevitSessionAlive(int processId)
    {
        try
        {
            using var process = System.Diagnostics.Process.GetProcessById(processId);
            if (process.HasExited) return false;

            var sessionPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Modularis", "MCP", "sessions", $"revit-{processId}.json");

            // On a normal Revit shutdown the add-in removes this file from OnShutdown.
            if (!File.Exists(sessionPath)) return false;

            var session = JsonSerializer.Deserialize<BridgeSessionInfo>(
                File.ReadAllText(sessionPath), JsonOptions);
            if (session == null || session.ProcessId != processId) return false;

            // Prevent a recycled PID from keeping an old MCP server alive.
            var processStartedUtc = process.StartTime.ToUniversalTime();
            return processStartedUtc <= session.StartedUtc.AddSeconds(5);
        }
        catch (ArgumentException)
        {
            return false;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
        catch (IOException)
        {
            // The add-in may be replacing the session file. Retry on the next poll.
            return true;
        }
        catch (JsonException)
        {
            // A partially written session file is transient during startup.
            return true;
        }
    }
}
