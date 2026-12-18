using Modularis.Revit.Mcp.Bridge;
using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Modularis.Revit.Mcp.Services;

public sealed class McpClientConfigurationService
{
    // Eski RevitAddIn MCP'si "modularis-revit" anahtarını kullanır; ikisi aynı istemcide yan yana durabilsin.
    private const string ServerKey = "modularis_revit";

    public string CreateConfigurationSnippet(string clientName)
    {
        var runtime = McpBridgeRuntime.Current;
        var serverPath = runtime.GetServerPath();
        if (clientName == "Codex CLI")
        {
            return $"[mcp_servers.{ServerKey}]\ncommand = \"{EscapeToml(serverPath)}\"\nargs = [\"--revit-pid\", \"{runtime.RevitProcessId}\", \"--client-name\", \"Codex CLI\"]";
        }

        var configuration = new JsonObject
        {
            ["mcpServers"] = new JsonObject
            {
                [ServerKey] = clientName == "Claude Desktop"
                    ? CreateSharedServerNode(serverPath, clientName)
                    : CreateServerNode(serverPath, runtime.RevitProcessId, clientName)
            }
        };
        return configuration.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
    }

    public string ConfigureClaudeDesktop()
    {
        var runtime = McpBridgeRuntime.Current;
        var serverPath = runtime.GetServerPath();
        if (!File.Exists(serverPath))
            throw new FileNotFoundException("Modularis.MCP.Revit.Gateway.exe was not found. Build or reinstall the Modularis Revit MCP add-in.", serverPath);

        var configurationPath = ResolveClaudeConfigurationPath();
        var claudeDirectory = Path.GetDirectoryName(configurationPath)
                              ?? throw new InvalidOperationException("Claude Desktop configuration directory could not be resolved.");
        Directory.CreateDirectory(claudeDirectory);

        JsonObject root;
        if (File.Exists(configurationPath))
        {
            var existingText = File.ReadAllText(configurationPath);
            root = JsonNode.Parse(existingText)?.AsObject()
                   ?? throw new InvalidDataException("Claude Desktop configuration is not a JSON object.");
            var backupPath = configurationPath + ".backup-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
            File.Copy(configurationPath, backupPath, false);
        }
        else
        {
            root = new JsonObject();
        }

        var servers = root["mcpServers"] as JsonObject ?? new JsonObject();
        root["mcpServers"] = servers;
        // Claude Desktop kaydı oturumdan bağımsızdır: --revit-pid yazılmaz, gateway açık Revit oturumunu kendisi bulur.
        // PID'li kayıt Revit kapanınca bozuluyor ve her açılışta yeniden "Connect" gerektiriyordu.
        // Aynı kaydı Modularis Desktop da yazar (ClaudeDesktopRegistrar); ikisi aynı biçimi kullanır.
        servers[ServerKey] = CreateSharedServerNode(serverPath, "Claude Desktop");

        var temporaryPath = configurationPath + ".tmp";
        File.WriteAllText(temporaryPath, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        File.Move(temporaryPath, configurationPath, true);
        return $"Claude Desktop configuration updated at {configurationPath}. Restart Claude Desktop to load Modularis MCP.";
    }

    public string ConfigureCodexCli()
    {
        var runtime = McpBridgeRuntime.Current;
        var serverPath = runtime.GetServerPath();
        if (!File.Exists(serverPath))
            throw new FileNotFoundException("Modularis.MCP.Revit.Gateway.exe was not found. Build or reinstall the Modularis Revit MCP add-in.", serverPath);

        var configurationPath = ResolveCodexConfigurationPath();
        var directory = Path.GetDirectoryName(configurationPath)
                        ?? throw new InvalidOperationException("Codex configuration directory could not be resolved.");
        Directory.CreateDirectory(directory);

        var existingText = File.Exists(configurationPath) ? File.ReadAllText(configurationPath) : string.Empty;
        var updatedText = UpsertCodexServer(existingText, runtime, serverPath);
        WriteWithBackup(configurationPath, updatedText);

        return $"Codex CLI configuration updated at {configurationPath}. Restart Codex CLI to load Modularis MCP.";
    }

    public string DisconnectClaudeDesktop()
    {
        var configurationPath = ResolveClaudeConfigurationPath();
        if (!File.Exists(configurationPath)) return "Claude Desktop has no configuration file to update.";

        var root = JsonNode.Parse(File.ReadAllText(configurationPath))?.AsObject()
                   ?? throw new InvalidDataException("Claude Desktop configuration is not a JSON object.");
        var servers = root["mcpServers"] as JsonObject;
        if (servers == null || !servers.Remove(ServerKey)) return "Modularis MCP is not configured in Claude Desktop.";

        var backupPath = configurationPath + ".backup-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
        File.Copy(configurationPath, backupPath, false);
        var temporaryPath = configurationPath + ".tmp";
        File.WriteAllText(temporaryPath, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        File.Move(temporaryPath, configurationPath, true);
        return "Modularis MCP was removed from Claude Desktop. Restart Claude Desktop to apply the change.";
    }

    public string DisconnectCodexCli()
    {
        var configurationPath = ResolveCodexConfigurationPath();
        if (!File.Exists(configurationPath)) return "Codex CLI has no configuration file to update.";

        var existingText = File.ReadAllText(configurationPath);
        if (!ContainsTomlSection(existingText, $"[mcp_servers.{ServerKey}]"))
            return "Modularis MCP is not configured in Codex CLI.";

        var updatedText = RemoveCodexServer(existingText);
        WriteWithBackup(configurationPath, updatedText);
        return "Modularis MCP was removed from Codex CLI. Restart Codex CLI to apply the change.";
    }

    private static JsonObject CreateSharedServerNode(string serverPath, string clientName)
    {
        return new JsonObject
        {
            ["command"] = serverPath,
            ["args"] = new JsonArray("--client-name", clientName)
        };
    }

    private static JsonObject CreateServerNode(string serverPath, int processId, string clientName)
    {
        return new JsonObject
        {
            ["command"] = serverPath,
            ["args"] = new JsonArray("--revit-pid", processId.ToString(), "--client-name", clientName)
        };
    }

    private static string ResolveClaudeConfigurationPath()
    {
        const string configurationFileName = "claude_desktop_config.json";
        var packagesDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Packages");

        if (Directory.Exists(packagesDirectory))
        {
            var packagedConfiguration = Directory.GetDirectories(packagesDirectory, "Claude_*")
                .Select(packageDirectory => Path.Combine(
                    packageDirectory, "LocalCache", "Roaming", "Claude", configurationFileName))
                .Where(File.Exists)
                .OrderByDescending(File.GetLastWriteTimeUtc)
                .FirstOrDefault();

            if (!string.IsNullOrWhiteSpace(packagedConfiguration)) return packagedConfiguration;
        }

        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Claude", configurationFileName);
    }

    private static string ResolveCodexConfigurationPath()
    {
        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".codex", "config.toml");
    }

    private static string UpsertCodexServer(string existingText, McpBridgeRuntime runtime, string serverPath)
    {
        var section = $"[mcp_servers.{ServerKey}]";
        var withoutExistingSection = RemoveTomlSection(existingText, section);
        var entry = $"{section}\ncommand = \"{EscapeToml(serverPath)}\"\nargs = [\"--revit-pid\", \"{runtime.RevitProcessId}\", \"--client-name\", \"Codex CLI\"]";
        var prefix = withoutExistingSection.TrimEnd();
        return string.IsNullOrWhiteSpace(prefix) ? entry + Environment.NewLine : prefix + Environment.NewLine + Environment.NewLine + entry + Environment.NewLine;
    }

    private static string RemoveCodexServer(string existingText) =>
        RemoveTomlSection(existingText, $"[mcp_servers.{ServerKey}]");

    private static string RemoveTomlSection(string text, string sectionName)
    {
        if (string.IsNullOrEmpty(text)) return text;

        var lines = text.Replace("\r\n", "\n").Split('\n');
        var kept = new System.Collections.Generic.List<string>(lines.Length);
        var removing = false;
        foreach (var line in lines)
        {
            var trimmed = line.Trim();
            if (trimmed.StartsWith("[", StringComparison.Ordinal) && trimmed.EndsWith("]", StringComparison.Ordinal))
            {
                removing = string.Equals(trimmed, sectionName, StringComparison.Ordinal)
                           || trimmed.StartsWith(sectionName + ".", StringComparison.Ordinal);
            }

            if (!removing) kept.Add(line);
        }

        return string.Join("\n", kept).TrimEnd('\n') + (kept.Count > 0 ? "\n" : string.Empty);
    }

    private static bool ContainsTomlSection(string text, string sectionName)
    {
        return text.Replace("\r\n", "\n")
            .Split('\n')
            .Select(line => line.Trim())
            .Any(line => string.Equals(line, sectionName, StringComparison.Ordinal));
    }

    private static void WriteWithBackup(string path, string updatedText)
    {
        if (File.Exists(path))
        {
            var backupPath = path + ".backup-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
            File.Copy(path, backupPath, false);
        }

        var temporaryPath = path + ".tmp";
        File.WriteAllText(temporaryPath, updatedText);
        File.Move(temporaryPath, path, true);
    }

    private static string EscapeToml(string value) => value.Replace("\\", "\\\\").Replace("\"", "\\\"");
}
