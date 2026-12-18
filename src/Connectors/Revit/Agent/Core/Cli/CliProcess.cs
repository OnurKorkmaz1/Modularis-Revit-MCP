using System.Diagnostics;
using System.Text;

namespace Modularis.Revit.Agent.Cli;

internal sealed record CliCommand(
    string FileName,
    IReadOnlyList<string> Arguments,
    string WorkingDirectory,
    string? StandardInput,
    IReadOnlyDictionary<string, string>? Environment = null);

internal static class CliProcess
{
    // Kullanıcı üyelik kullanmak istiyor: ortamda API anahtarı varsa programlar onu tercih edip ayrı faturalar.
    private static readonly string[] SecretVariables =
    {
        "ANTHROPIC_API_KEY", "ANTHROPIC_AUTH_TOKEN", "OPENAI_API_KEY", "CODEX_API_KEY"
    };

    public static async Task<int> RunAsync(
        CliCommand command,
        Action<string> onStdoutLine,
        Action<string> onStderrLine,
        CancellationToken cancellationToken)
    {
        var info = new ProcessStartInfo
        {
            FileName = command.FileName,
            WorkingDirectory = command.WorkingDirectory,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardInputEncoding = new UTF8Encoding(false),
            StandardOutputEncoding = new UTF8Encoding(false),
            StandardErrorEncoding = new UTF8Encoding(false)
        };
        foreach (var argument in command.Arguments) info.ArgumentList.Add(argument);
        foreach (var name in SecretVariables) info.Environment.Remove(name);
        info.Environment["NO_COLOR"] = "1";
        if (command.Environment != null)
            foreach (var pair in command.Environment) info.Environment[pair.Key] = pair.Value;

        using var process = new Process { StartInfo = info, EnableRaisingEvents = true };
        process.Start();
        using var registration = cancellationToken.Register(() => TryKill(process));

        try
        {
            if (command.StandardInput != null) await process.StandardInput.WriteAsync(command.StandardInput).ConfigureAwait(false);
        }
        catch (IOException)
        {
            // Süreç girdiyi okumadan kapandıysa çıkış koduna ve stderr'e bakılır.
        }
        finally
        {
            try { process.StandardInput.Close(); } catch (IOException) { }
        }

        var stdout = PumpAsync(process.StandardOutput, onStdoutLine);
        var stderr = PumpAsync(process.StandardError, onStderrLine);
        await process.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
        await Task.WhenAll(stdout, stderr).ConfigureAwait(false);
        return process.ExitCode;
    }

    /// <summary>Kısa süren bir komutu çalıştırıp stdout ve stderr'i birlikte döndürür (giriş durumu sorgusu için).</summary>
    public static async Task<(int ExitCode, string Output)> CaptureAsync(
        string fileName, IReadOnlyList<string> arguments, string workingDirectory, TimeSpan timeout, CancellationToken cancellationToken)
    {
        var output = new StringBuilder();
        var gate = new object();
        void Append(string line) { lock (gate) output.AppendLine(line); }

        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);
        var exitCode = await RunAsync(new CliCommand(fileName, arguments, workingDirectory, null), Append, Append, timeoutSource.Token)
            .ConfigureAwait(false);
        lock (gate) return (exitCode, output.ToString());
    }

    private static async Task PumpAsync(StreamReader reader, Action<string> onLine)
    {
        while (await reader.ReadLineAsync().ConfigureAwait(false) is { } line)
        {
            if (line.Length == 0) continue;
            try { onLine(line); }
            catch (Exception)
            {
                // Bir satırın işlenmesindeki hata akışı durdurmamalı.
            }
        }
    }

    private static void TryKill(Process process)
    {
        try
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
        }
        catch (Exception)
        {
            // Süreç zaten kapanmış olabilir.
        }
    }
}
