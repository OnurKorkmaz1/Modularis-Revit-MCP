using System.Text;
using Modularis.Revit.Agent.Cli;

namespace Modularis.Revit.Agent.Providers;

/// <summary>
/// Codex programını "exec --json" ile çalıştırır (ChatGPT Plus/Pro girişi). Modularis MCP kaydı Codex'in kendi
/// config.toml dosyasından okunur; panel çalıştırmadan önce eklentinin Codex yapılandırmasını yazar.
/// Not: bayraklar Codex sürümüne göre değişebilir; farklıysa AgentRunRequest.ExtraArguments ile ayarlanır.
/// </summary>
public sealed class CodexProvider : IAgentProvider
{
    private const string Executable = "codex";

    public string Id => "codex";
    public string DisplayName => "Codex";

    public async Task<AgentAuthStatus> GetAuthStatusAsync(string? executableOverride, CancellationToken cancellationToken)
    {
        var path = CliLocator.Find(Executable, executableOverride);
        if (path == null)
            return new AgentAuthStatus(AgentAuthState.NotInstalled, "Codex is not installed.");

        try
        {
            var (exitCode, output) = await CliProcess.CaptureAsync(path, new[] { "login", "status" }, Path.GetTempPath(),
                TimeSpan.FromSeconds(20), cancellationToken).ConfigureAwait(false);
            return ParseAuthStatus(exitCode, output);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return new AgentAuthStatus(AgentAuthState.Unknown, exception.Message);
        }
    }

    public LoginLaunch? GetLoginLaunch(string? executableOverride)
    {
        var path = CliLocator.Find(Executable, executableOverride);
        return path == null ? null : new LoginLaunch(path, new[] { "login" });
    }

    public async Task<AgentRunResult> RunAsync(AgentRunRequest request, Action<AgentEvent> onEvent, CancellationToken cancellationToken)
    {
        var path = CliLocator.Find(Executable, request.ExecutableOverride);
        if (path == null)
        {
            onEvent(AgentEvent.Error("Codex is not installed. Install it and sign in with ChatGPT, then try again."));
            return new AgentRunResult(-1, null, false, false, "not installed");
        }

        Directory.CreateDirectory(request.WorkingDirectory);
        var parser = new CodexStreamParser();
        string? sessionId = request.ResumeSessionId;
        var sawResult = false;
        var resultFailed = false;
        var authRequired = false;
        string? error = null;
        var stderrTail = new Queue<string>();

        void Forward(AgentEvent agentEvent)
        {
            if (agentEvent.SessionId != null) sessionId = agentEvent.SessionId;
            if (agentEvent.Kind == AgentEventKind.Result) { sawResult = true; resultFailed = agentEvent.IsError; }
            if (agentEvent.Kind == AgentEventKind.AuthRequired) { authRequired = true; error = agentEvent.Text; }
            if (agentEvent.Kind == AgentEventKind.Error) { resultFailed = true; error = agentEvent.Text; }
            onEvent(agentEvent);
        }

        try
        {
            var command = new CliCommand(path, BuildArguments(request), request.WorkingDirectory, AgentPrompts.BuildUserMessage(request));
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

            if (!sawResult && !resultFailed)
            {
                string detail;
                lock (stderrTail) detail = string.Join(Environment.NewLine, stderrTail);
                error = string.IsNullOrWhiteSpace(detail) ? $"Codex exited with code {exitCode} before answering." : detail;
                onEvent(AgentEvent.Error(error));
                resultFailed = true;
            }

            return new AgentRunResult(exitCode, sessionId, sawResult && !resultFailed && exitCode == 0, authRequired, error);
        }
        catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or IOException)
        {
            onEvent(AgentEvent.Error("Codex could not be started: " + exception.Message));
            return new AgentRunResult(-1, sessionId, false, false, exception.Message);
        }
    }

    /// <summary>Codex'in yerleşik kabuğu her modda salt-okunur korumalı alanda; Modularis araçları MCP ile çalışır.</summary>
    public static List<string> BuildArguments(AgentRunRequest request)
    {
        var arguments = new List<string>
        {
            "exec",
            "--json",
            "--skip-git-repo-check",
            "--sandbox", "read-only",
            "-C", request.WorkingDirectory
        };

        if (!string.IsNullOrWhiteSpace(request.Model))
        {
            arguments.Add("-m");
            arguments.Add(request.Model!);
        }

        arguments.AddRange(request.ExtraArguments);

        if (!string.IsNullOrWhiteSpace(request.ResumeSessionId))
        {
            arguments.Add("resume");
            arguments.Add(request.ResumeSessionId!);
        }

        // İstem standart girdiden okunur.
        arguments.Add("-");
        return arguments;
    }

    /// <summary>"codex login status" çıktısı ve çıkış kodu → giriş durumu.</summary>
    public static AgentAuthStatus ParseAuthStatus(int exitCode, string output)
    {
        var text = output.Trim();
        if (text.Contains("not logged in", StringComparison.OrdinalIgnoreCase) || exitCode != 0)
            return new AgentAuthStatus(AgentAuthState.SignedOut, "Not signed in to Codex.");
        if (text.Contains("chatgpt", StringComparison.OrdinalIgnoreCase))
            return new AgentAuthStatus(AgentAuthState.SignedInSubscription, "Signed in with your ChatGPT subscription.");
        if (text.Contains("api key", StringComparison.OrdinalIgnoreCase))
            return new AgentAuthStatus(AgentAuthState.SignedInApiKey, "Codex uses an API key, not your subscription.");
        return new AgentAuthStatus(AgentAuthState.Unknown, text);
    }
}
