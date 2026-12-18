using System.Text;
using System.Text.Json;

namespace Modularis.Revit.Agent.Providers;

/// <summary>
/// Claude Code "stream-json" çıktısının satırlarını AgentEvent'lere çevirir.
/// Kısmi mesajlar açıkken metin hem parça (stream_event) hem de bütün (assistant) olarak gelir;
/// parçalar TextDelta, bütün MessageCompleted olur, panel ikincisiyle ilkini değiştirir.
/// </summary>
public sealed class ClaudeStreamParser
{
    private const int MaxToolText = 4000;
    private const string PlanToolName = "TodoWrite";
    private string? _currentMessageId;
    private readonly HashSet<string> _planToolIds = new();

    public IReadOnlyList<AgentEvent> Parse(string line)
    {
        var events = new List<AgentEvent>();
        JsonDocument document;
        try { document = JsonDocument.Parse(line); }
        catch (JsonException) { return events; }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return events;
            switch (GetString(root, "type"))
            {
                case "system": ParseSystem(root, events); break;
                case "stream_event": ParseStreamEvent(root, events); break;
                case "assistant": ParseAssistant(root, events); break;
                case "user": ParseUser(root, events); break;
                case "result": ParseResult(root, events); break;
            }
        }

        return events;
    }

    private static void ParseSystem(JsonElement root, List<AgentEvent> events)
    {
        if (GetString(root, "subtype") != "init") return;
        events.Add(AgentEvent.SessionStarted(GetString(root, "session_id"), GetString(root, "model")));

        if (root.TryGetProperty("mcp_servers", out var servers) && servers.ValueKind == JsonValueKind.Array)
        {
            foreach (var server in servers.EnumerateArray())
            {
                var status = GetString(server, "status");
                if (status != null && !status.Equals("connected", StringComparison.OrdinalIgnoreCase))
                    events.Add(AgentEvent.Status($"MCP server {GetString(server, "name")}: {status}. Is Revit open and the Modularis bridge started?"));
            }
        }
    }

    private void ParseStreamEvent(JsonElement root, List<AgentEvent> events)
    {
        if (GetParent(root) != null) return;
        if (!root.TryGetProperty("event", out var inner) || inner.ValueKind != JsonValueKind.Object) return;

        switch (GetString(inner, "type"))
        {
            case "message_start":
                if (inner.TryGetProperty("message", out var message)) _currentMessageId = GetString(message, "id");
                break;
            case "content_block_start":
                if (inner.TryGetProperty("content_block", out var block))
                {
                    var blockType = GetString(block, "type");
                    if (blockType == "thinking") events.Add(AgentEvent.Thinking());
                    else if (blockType == "tool_use")
                    {
                        if (GetString(block, "name") == PlanToolName)
                        {
                            if (GetString(block, "id") is { } planId) _planToolIds.Add(planId);
                        }
                        else events.Add(AgentEvent.ToolStarted(GetString(block, "id"), GetString(block, "name") ?? "tool", null));
                    }
                }
                break;
            case "content_block_delta":
                if (inner.TryGetProperty("delta", out var delta) && GetString(delta, "type") == "text_delta")
                {
                    var text = GetString(delta, "text");
                    if (!string.IsNullOrEmpty(text)) events.Add(AgentEvent.TextDelta(text, _currentMessageId));
                }
                break;
        }
    }

    private void ParseAssistant(JsonElement root, List<AgentEvent> events)
    {
        if (GetParent(root) != null) return;
        if (!root.TryGetProperty("message", out var message) || message.ValueKind != JsonValueKind.Object) return;
        // Kimlik doğrulama gibi hatalarda program yapay bir mesaj üretir; hata "result" olayında zaten gelir.
        if (GetString(message, "model") == "<synthetic>") return;
        if (!message.TryGetProperty("content", out var content) || content.ValueKind != JsonValueKind.Array) return;

        var text = new StringBuilder();
        foreach (var block in content.EnumerateArray())
        {
            switch (GetString(block, "type"))
            {
                case "text":
                    text.Append(GetString(block, "text"));
                    break;
                case "tool_use":
                    if (GetString(block, "name") == PlanToolName)
                    {
                        if (GetString(block, "id") is { } planId) _planToolIds.Add(planId);
                        if (block.TryGetProperty("input", out var planInput) && ReadPlan(planInput) is { Count: > 0 } steps)
                            events.Add(AgentEvent.Plan(steps));
                        break;
                    }

                    events.Add(AgentEvent.ToolStarted(
                        GetString(block, "id"),
                        GetString(block, "name") ?? "tool",
                        block.TryGetProperty("input", out var input) ? input.GetRawText() : null));
                    break;
            }
        }

        if (text.Length > 0)
            events.Insert(0, AgentEvent.MessageCompleted(text.ToString(), GetString(message, "id")));
    }

    private void ParseUser(JsonElement root, List<AgentEvent> events)
    {
        if (GetParent(root) != null) return;
        if (!root.TryGetProperty("message", out var message) || message.ValueKind != JsonValueKind.Object) return;
        if (!message.TryGetProperty("content", out var content) || content.ValueKind != JsonValueKind.Array) return;

        foreach (var block in content.EnumerateArray())
        {
            if (GetString(block, "type") != "tool_result") continue;
            if (GetString(block, "tool_use_id") is { } resultFor && _planToolIds.Contains(resultFor)) continue;
            var isError = block.TryGetProperty("is_error", out var errorValue) && errorValue.ValueKind == JsonValueKind.True;
            var text = new StringBuilder();
            var images = new List<AgentImage>();
            if (block.TryGetProperty("content", out var resultContent))
                ReadToolContent(resultContent, text, images);
            events.Add(AgentEvent.ToolFinished(GetString(block, "tool_use_id"), Truncate(text.ToString()), isError, images));
        }
    }

    /// <summary>TodoWrite girdisi: {"todos":[{"content":"..","status":"pending|in_progress|completed"}]}</summary>
    internal static List<AgentPlanStep> ReadPlan(JsonElement input)
    {
        var steps = new List<AgentPlanStep>();
        if (input.ValueKind != JsonValueKind.Object || !input.TryGetProperty("todos", out var todos) || todos.ValueKind != JsonValueKind.Array)
            return steps;
        foreach (var todo in todos.EnumerateArray())
        {
            var text = GetString(todo, "content") ?? GetString(todo, "activeForm");
            if (string.IsNullOrWhiteSpace(text)) continue;
            var state = GetString(todo, "status") switch
            {
                "completed" => AgentPlanState.Done,
                "in_progress" => AgentPlanState.InProgress,
                _ => AgentPlanState.Pending
            };
            steps.Add(new AgentPlanStep(text!, state));
        }

        return steps;
    }

    private static void ReadToolContent(JsonElement content, StringBuilder text, List<AgentImage> images)
    {
        if (content.ValueKind == JsonValueKind.String)
        {
            text.Append(content.GetString());
            return;
        }

        if (content.ValueKind != JsonValueKind.Array) return;
        foreach (var part in content.EnumerateArray())
        {
            switch (GetString(part, "type"))
            {
                case "text":
                    if (text.Length > 0) text.AppendLine();
                    text.Append(GetString(part, "text"));
                    break;
                case "image":
                    if (part.TryGetProperty("source", out var source)
                        && GetString(source, "type") == "base64"
                        && GetString(source, "data") is { Length: > 0 } data)
                        images.Add(new AgentImage(GetString(source, "media_type") ?? "image/png", data));
                    break;
            }
        }
    }

    private static void ParseResult(JsonElement root, List<AgentEvent> events)
    {
        var isError = root.TryGetProperty("is_error", out var errorValue) && errorValue.ValueKind == JsonValueKind.True;
        var text = GetString(root, "result");
        TimeSpan? duration = root.TryGetProperty("duration_ms", out var durationValue) && durationValue.TryGetDouble(out var milliseconds)
            ? TimeSpan.FromMilliseconds(milliseconds)
            : null;
        int? turns = root.TryGetProperty("num_turns", out var turnValue) && turnValue.TryGetInt32(out var turnCount) ? turnCount : null;

        if (isError && LooksLikeAuthProblem(text, root))
        {
            events.Add(AgentEvent.AuthRequired(string.IsNullOrWhiteSpace(text) ? "Sign in to Claude Code to continue." : text!));
        }

        events.Add(AgentEvent.Result(text, isError, GetString(root, "session_id"), duration, turns));
    }

    private static bool LooksLikeAuthProblem(string? text, JsonElement root)
    {
        if (root.TryGetProperty("api_error_status", out var status) && status.ValueKind == JsonValueKind.Number
            && status.TryGetInt32(out var code) && code == 401)
            return true;
        if (string.IsNullOrEmpty(text)) return false;
        return text.Contains("authenticat", StringComparison.OrdinalIgnoreCase)
               || text.Contains("not logged in", StringComparison.OrdinalIgnoreCase)
               || text.Contains("please run /login", StringComparison.OrdinalIgnoreCase)
               || text.Contains("sign in", StringComparison.OrdinalIgnoreCase);
    }

    private static string? GetParent(JsonElement root) =>
        root.TryGetProperty("parent_tool_use_id", out var parent) && parent.ValueKind == JsonValueKind.String
            ? parent.GetString()
            : null;

    private static string? GetString(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static string Truncate(string text) =>
        text.Length <= MaxToolText ? text : text.Substring(0, MaxToolText) + "…";
}
