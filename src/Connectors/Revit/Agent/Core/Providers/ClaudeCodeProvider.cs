using System.Text;
using System.Text.Json;
using Modularis.Revit.Agent.Cli;

namespace Modularis.Revit.Agent.Providers;

/// <summary>
/// Claude Code programını başsız modda (-p, stream-json) çalıştırır. Giriş, programın kendi üyelik girişidir;
/// kimlik bilgisine dokunulmaz.
/// </summary>
public sealed class ClaudeCodeProvider : IAgentProvider
{
    public const string ServerKey = "modularis_revit";
    private const string Executable = "claude";

    public string Id => "claude";
    public string DisplayName => "Claude";

    public async Task<AgentAuthStatus> GetAuthStatusAsync(string? executableOverride, CancellationToken cancellationToken)
    {
        var path = CliLocator.Find(Executable, executableOverride);
        if (path == null)
            return new AgentAuthStatus(AgentAuthState.NotInstalled, "Claude Code is not installed.");

        try
        {
            var (_, output) = await CliProcess.CaptureAsync(path, new[] { "auth", "status" }, Path.GetTempPath(),
                TimeSpan.FromSeconds(20), cancellationToken).ConfigureAwait(false);
            return ParseAuthStatus(output);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return new AgentAuthStatus(AgentAuthState.Unknown, exception.Message);
        }
    }

    public LoginLaunch? GetLoginLaunch(string? executableOverride)
    {
        var path = CliLocator.Find(Executable, executableOverride);
        return path == null ? null : new LoginLaunch(path, new[] { "auth", "login" });
    }

    public async Task<AgentRunResult> RunAsync(AgentRunRequest request, Action<AgentEvent> onEvent, CancellationToken cancellationToken)
    {
        var path = CliLocator.Find(Executable, request.ExecutableOverride);
        if (path == null)
        {
            onEvent(AgentEvent.Error("Claude Code is not installed. Install it and sign in, then try again."));
            return new AgentRunResult(-1, null, false, false, "not installed");
        }

        Directory.CreateDirectory(request.WorkingDirectory);
        var mcpConfigPath = Path.Combine(Path.GetTempPath(), $"modularis-agent-mcp-{Environment.ProcessId}-{Guid.NewGuid():N}.json");
        File.WriteAllText(mcpConfigPath, BuildMcpConfig(request), new UTF8Encoding(false));

        var parser = new ClaudeStreamParser();
        string? sessionId = request.ResumeSessionId;
        var sawResult = false;
        var resultFailed = false;
        var authRequired = false;
        string? error = null;
        var stderrTail = new Queue<string>();

        void Forward(AgentEvent agentEvent)
        {
            if (agentEvent.SessionId != null) sessionId = agentEvent.SessionId;
            if (agentEvent.Kind == AgentEventKind.Result) { sawResult = true; resultFailed = agentEvent.IsError; if (agentEvent.IsError) error = agentEvent.Text; }
            if (agentEvent.Kind == AgentEventKind.AuthRequired) { authRequired = true; error = agentEvent.Text; }
            onEvent(agentEvent);
        }

        try
        {
            var command = new CliCommand(path, BuildArguments(request, mcpConfigPath), request.WorkingDirectory,
                AgentPrompts.BuildUserMessage(request),
                new Dictionary<string, string> { ["CLAUDE_CODE_ENABLE_TASKS"] = "0" });
            var exitCode = await CliProcess.RunAsync(
                command,
                line => { foreach (var agentEvent in parser.Parse(line)) Forward(agentEvent); },
                line => { lock (stderrTail) { stderrTail.Enqueue(line); while (stderrTail.Count > 12) stderrTail.Dequeue(); } },
                cancellationToken).ConfigureAwait(false);

            if (cancellationToken.IsCancellationRequested)
            {
                onEvent(AgentEvent.Status("Stopped."));
                return new AgentRunResult(exitCode, sessionId, false, false, "cancelled");
            }

            if (!sawResult)
            {
                string detail;
                lock (stderrTail) detail = string.Join(Environment.NewLine, stderrTail);
                error = string.IsNullOrWhiteSpace(detail) ? $"Claude Code exited with code {exitCode} before answering." : detail;
                onEvent(AgentEvent.Error(error));
            }

            return new AgentRunResult(exitCode, sessionId, sawResult && !resultFailed && exitCode == 0, authRequired, error);
        }
        catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or IOException)
        {
            onEvent(AgentEvent.Error("Claude Code could not be started: " + exception.Message));
            return new AgentRunResult(-1, sessionId, false, false, exception.Message);
        }
        finally
        {
            try { File.Delete(mcpConfigPath); } catch (IOException) { }
        }
    }

    // Tek yerleşik araç: panelde plan kartı olarak gösterilen yapılacaklar listesi.
    private const string PlanTool = "TodoWrite";

    /// <summary>Yalnızca Modularis Revit sunucusu ve ona ait araçlar açık; programın yerleşik araçları (Bash, Write...) kapalı.</summary>
    public static List<string> BuildArguments(AgentRunRequest request, string mcpConfigPath)
    {
        var arguments = new List<string>
        {
            "-p",
            "--output-format", "stream-json",
            "--verbose",
            "--include-partial-messages",
            "--mcp-config", mcpConfigPath,
            "--strict-mcp-config",
            "--tools", PlanTool,
            "--permission-mode", "dontAsk",
            "--allowedTools", "mcp__" + ServerKey, PlanTool
        };

        if (request.Mode == AgentMode.Ask)
        {
            arguments.Add("--disallowedTools");
            arguments.Add("mcp__" + ServerKey + "__call_modify_tool");
        }

        if (!string.IsNullOrWhiteSpace(request.ResumeSessionId))
        {
            arguments.Add("--resume");
            arguments.Add(request.ResumeSessionId!);
        }

        if (!string.IsNullOrWhiteSpace(request.Model))
        {
            arguments.Add("--model");
            arguments.Add(request.Model!);
        }

        arguments.AddRange(request.ExtraArguments);
        return arguments;
    }

    public static string BuildMcpConfig(AgentRunRequest request)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            writer.WriteStartObject("mcpServers");
            writer.WriteStartObject(ServerKey);
            writer.WriteString("command", request.GatewayPath);
            writer.WriteStartArray("args");
            writer.WriteStringValue("--revit-pid");
            writer.WriteStringValue(request.RevitProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture));
            writer.WriteStringValue("--client-name");
            writer.WriteStringValue("Modularis Panel (Claude)");
            writer.WriteEndArray();
            writer.WriteEndObject();
            writer.WriteEndObject();
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>"claude auth status" çıktısını (JSON) giriş durumuna çevirir.</summary>
    public static AgentAuthStatus ParseAuthStatus(string output)
    {
        var start = output.IndexOf('{');
        var end = output.LastIndexOf('}');
        if (start < 0 || end <= start)
            return new AgentAuthStatus(AgentAuthState.Unknown, output.Trim());

        try
        {
            using var document = JsonDocument.Parse(output.Substring(start, end - start + 1));
            var root = document.RootElement;
            var loggedIn = root.TryGetProperty("loggedIn", out var loggedInValue) && loggedInValue.ValueKind == JsonValueKind.True;
            if (!loggedIn)
                return new AgentAuthStatus(AgentAuthState.SignedOut, "Not signed in to Claude Code.");

            var method = root.TryGetProperty("authMethod", out var methodValue) && methodValue.ValueKind == JsonValueKind.String
                ? methodValue.GetString() ?? string.Empty
                : string.Empty;
            var account = root.TryGetProperty("email", out var emailValue) && emailValue.ValueKind == JsonValueKind.String
                ? emailValue.GetString()
                : null;
            var subscription = root.TryGetProperty("subscriptionType", out var subscriptionValue) && subscriptionValue.ValueKind == JsonValueKind.String
                ? subscriptionValue.GetString()
                : null;

            if (method.Contains("api", StringComparison.OrdinalIgnoreCase) && !method.Contains("claude", StringComparison.OrdinalIgnoreCase))
                return new AgentAuthStatus(AgentAuthState.SignedInApiKey, "Claude Code uses an API key, not your subscription.", account);

            var detail = string.IsNullOrWhiteSpace(subscription) ? "Signed in with your Claude subscription." : $"Signed in with Claude {subscription}.";
            return new AgentAuthStatus(AgentAuthState.SignedInSubscription, detail, account);
        }
        catch (JsonException)
        {
            return new AgentAuthStatus(AgentAuthState.Unknown, output.Trim());
        }
    }
}
