using System.Text;
using System.Text.Json;

namespace Modularis.Revit.Agent.Providers;

/// <summary>Codex "exec --json" olay satırlarını (thread.*, turn.*, item.*) AgentEvent'lere çevirir. Bilinmeyen olaylar yok sayılır.</summary>
public sealed class CodexStreamParser
{
    private const int MaxToolText = 4000;
    private string? _threadId;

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
            var type = GetString(root, "type");
            switch (type)
            {
                case "thread.started":
                    _threadId = GetString(root, "thread_id");
                    events.Add(AgentEvent.SessionStarted(_threadId, null));
                    break;
                case "item.started":
                case "item.updated":
                case "item.completed":
                    if (root.TryGetProperty("item", out var item) && item.ValueKind == JsonValueKind.Object)
                        ParseItem(type!, item, events);
                    break;
                case "turn.completed":
                    events.Add(AgentEvent.Result(null, false, _threadId, null, null));
                    break;
                case "turn.failed":
                    AddFailure(root, events);
                    break;
                case "error":
                    var message = GetString(root, "message") ?? "Codex reported an error.";
                    if (message.StartsWith("Reconnecting", StringComparison.OrdinalIgnoreCase)) events.Add(AgentEvent.Status(message));
                    else events.Add(Classify(message));
                    break;
            }
        }

        return events;
    }

    private static void AddFailure(JsonElement root, List<AgentEvent> events)
    {
        var message = "The Codex run failed.";
        if (root.TryGetProperty("error", out var error))
            message = error.ValueKind == JsonValueKind.Object ? GetString(error, "message") ?? message : error.ToString();
        var classified = Classify(message);
        events.Add(classified);
        events.Add(AgentEvent.Result(message, true, null, null, null));
    }

    private static AgentEvent Classify(string message) =>
        message.Contains("log in", StringComparison.OrdinalIgnoreCase)
        || message.Contains("login", StringComparison.OrdinalIgnoreCase)
        || message.Contains("unauthorized", StringComparison.OrdinalIgnoreCase)
        || message.Contains("401", StringComparison.Ordinal)
            ? AgentEvent.AuthRequired(message)
            : AgentEvent.Error(message);

    private static void ParseItem(string eventType, JsonElement item, List<AgentEvent> events)
    {
        var id = GetString(item, "id");
        var started = eventType == "item.started";
        var completed = eventType == "item.completed";

        switch (GetString(item, "type"))
        {
            case "agent_message":
                if (completed && GetString(item, "text") is { Length: > 0 } text)
                    events.Add(AgentEvent.MessageCompleted(text, id));
                break;
            case "reasoning":
                if (started) events.Add(AgentEvent.Thinking());
                break;
            case "mcp_tool_call":
                {
                    var name = (GetString(item, "server") is { Length: > 0 } server ? server + "." : string.Empty) + (GetString(item, "tool") ?? "tool");
                    if (started)
                    {
                        events.Add(AgentEvent.ToolStarted(id, name, item.TryGetProperty("arguments", out var arguments) ? arguments.GetRawText() : null));
                    }
                    else if (completed)
                    {
                        var failed = GetString(item, "status") == "failed" || (item.TryGetProperty("error", out var error) && error.ValueKind is JsonValueKind.Object or JsonValueKind.String);
                        var output = new StringBuilder();
                        var images = new List<AgentImage>();
                        if (item.TryGetProperty("result", out var result) && result.ValueKind == JsonValueKind.Object
                            && result.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.Array)
                        {
                            foreach (var part in content.EnumerateArray())
                            {
                                var partType = GetString(part, "type");
                                if (partType == "text")
                                {
                                    if (output.Length > 0) output.AppendLine();
                                    output.Append(GetString(part, "text"));
                                }
                                else if (partType == "image" && GetString(part, "data") is { Length: > 0 } data)
                                {
                                    images.Add(new AgentImage(GetString(part, "mimeType") ?? GetString(part, "mime_type") ?? "image/png", data));
                                }
                            }
                        }

                        if (failed && output.Length == 0 && item.TryGetProperty("error", out var errorValue))
                            output.Append(errorValue.ValueKind == JsonValueKind.Object ? GetString(errorValue, "message") : errorValue.ToString());
                        events.Add(AgentEvent.ToolFinished(id, Truncate(output.ToString()), failed, images));
                    }

                    break;
                }
            case "command_execution":
                if (started) events.Add(AgentEvent.ToolStarted(id, "shell", GetString(item, "command")));
                else if (completed)
                {
                    var exitCode = item.TryGetProperty("exit_code", out var codeValue) && codeValue.TryGetInt32(out var code) ? code : 0;
                    events.Add(AgentEvent.ToolFinished(id, Truncate(GetString(item, "aggregated_output") ?? string.Empty), exitCode != 0));
                }
                break;
            case "todo_list":
                if (item.TryGetProperty("items", out var todoItems) && todoItems.ValueKind == JsonValueKind.Array)
                {
                    var steps = new List<AgentPlanStep>();
                    var markedCurrent = false;
                    foreach (var todo in todoItems.EnumerateArray())
                    {
                        var todoText = GetString(todo, "text");
                        if (string.IsNullOrWhiteSpace(todoText)) continue;
                        var done = todo.TryGetProperty("completed", out var doneValue) && doneValue.ValueKind == JsonValueKind.True;
                        var state = done ? AgentPlanState.Done : !markedCurrent && !completed ? AgentPlanState.InProgress : AgentPlanState.Pending;
                        if (!done) markedCurrent = true;
                        steps.Add(new AgentPlanStep(todoText!, state));
                    }

                    if (steps.Count > 0) events.Add(AgentEvent.Plan(steps));
                }
                break;
            case "web_search":
                if (started) events.Add(AgentEvent.ToolStarted(id, "web_search", GetString(item, "query")));
                else if (completed) events.Add(AgentEvent.ToolFinished(id, null, false));
                break;
        }
    }

    private static string? GetString(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static string Truncate(string text) =>
        text.Length <= MaxToolText ? text : text.Substring(0, MaxToolText) + "…";
}
