using System.ComponentModel;
using System.Text.Json;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Modularis.MCP.Optimization;

/// <summary>
/// Tembel araç keşfi: gateway yüzlerce aracı tools/list'te göstermez, yalnızca küçük bir çekirdek kümeyi gösterir.
/// Diğer araçlar bu dört araçla bulunur ve çağrılır; araçların kendisi değişmez, doğrudan adla da çağrılabilir.
/// <list type="number">
/// <item><c>find_tools</c>: göreve göre araç bul.</item>
/// <item><c>get_tool_schema</c>: bir aracın girdi şemasını al.</item>
/// <item><c>call_tool</c>: listelenmeyen bir okuma (read-only) aracını adıyla çağır.</item>
/// <item><c>call_modify_tool</c>: listelenmeyen, model/çizim değiştiren bir aracı adıyla çağır (istemci onay ister).</item>
/// </list>
/// </summary>
public sealed class LazyDiscoveryTools
{
    public const string FindToolsName = "find_tools";
    public const string GetToolSchemaName = "get_tool_schema";
    public const string CallToolName = "call_tool";
    public const string CallModifyToolName = "call_modify_tool";

    internal static readonly HashSet<string> MetaNames = new(StringComparer.Ordinal) { FindToolsName, GetToolSchemaName, CallToolName, CallModifyToolName };

    private readonly IEnumerable<McpServerTool> _tools;
    private readonly OptimizationOptions _options;

    public LazyDiscoveryTools(IEnumerable<McpServerTool> tools, OptimizationOptions options)
    {
        _tools = tools;
        _options = options;
    }

    [McpServerTool(Name = FindToolsName, ReadOnly = true, Destructive = false, Idempotent = true)]
    [Description("Finds tools that are not listed by default. Describe the task in a few words, then use get_tool_schema and call_tool (read-only tools) or call_modify_tool (tools that change things).")]
    public object FindTools(
        [Description("Task words, e.g. 'dimension grids' or 'rooms'.")] string query,
        [Description("Maximum results (default 15).")] int limit = 15)
    {
        var words = (query ?? string.Empty)
            .Split(new[] { ' ', '_', '-', ',', '.' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(word => word.ToLowerInvariant())
            .Distinct()
            .ToArray();
        var max = Math.Clamp(limit, 1, 50);

        var candidates = _tools
            .Select(tool => tool.ProtocolTool)
            .Where(tool => !MetaNames.Contains(tool.Name))
            .Select(tool =>
            {
                var haystack = (tool.Name + " " + tool.Description).ToLowerInvariant();
                var nameLower = tool.Name.ToLowerInvariant();
                var score = words.Sum(word => (nameLower.Contains(word) ? 3 : 0) + (haystack.Contains(word) ? 1 : 0));
                return (Tool: tool, Score: score);
            })
            .Where(item => words.Length == 0 || item.Score > 0)
            .OrderByDescending(item => item.Score)
            .ThenBy(item => item.Tool.Name, StringComparer.Ordinal)
            .Take(max)
            .Select(item => new
            {
                name = item.Tool.Name,
                readOnly = item.Tool.Annotations?.ReadOnlyHint == true,
                listed = _options.CoreTools.Contains(item.Tool.Name),
                summary = Shorten(item.Tool.Description)
            })
            .ToList();

        return new
        {
            success = true,
            count = candidates.Count,
            totalAvailable = _tools.Count(tool => !MetaNames.Contains(tool.ProtocolTool.Name)),
            tools = candidates,
            next = "Use get_tool_schema for the input schema, then call_tool (readOnly tools) or call_modify_tool (others) to run it."
        };
    }

    [McpServerTool(Name = GetToolSchemaName, ReadOnly = true, Destructive = false, Idempotent = true)]
    [Description("Returns the description and input schema of one tool by exact name, so it can be run with call_tool or call_modify_tool.")]
    public object GetToolSchema([Description("Exact tool name.")] string name)
    {
        var tool = Find(name);
        if (tool == null)
            return new { success = false, code = "TOOL_NOT_FOUND", message = $"No tool named '{name}'. Use find_tools to search." };

        return new
        {
            success = true,
            name = tool.Name,
            description = tool.Description,
            readOnly = tool.Annotations?.ReadOnlyHint == true,
            destructive = tool.Annotations?.DestructiveHint,
            inputSchema = tool.InputSchema
        };
    }

    [McpServerTool(Name = CallToolName, ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("Runs a read-only tool by exact name with the given arguments. Works for tools that are not listed; check get_tool_schema for the arguments. Tools that change things must use call_modify_tool.")]
    public Task<CallToolResult> CallTool(
        [Description("Exact tool name.")] string name,
        [Description("Tool arguments as an object; omit when the tool takes none.")] Dictionary<string, JsonElement>? arguments,
        RequestContext<CallToolRequestParams> context,
        CancellationToken cancellationToken)
        => InvokeByName(name, arguments, context, requireReadOnly: true, cancellationToken);

    [McpServerTool(Name = CallModifyToolName, ReadOnly = false, Destructive = true, OpenWorld = false)]
    [Description("Runs a tool that changes the model or drawing, by exact name with the given arguments. The client asks for approval. Use call_tool for read-only tools.")]
    public Task<CallToolResult> CallModifyTool(
        [Description("Exact tool name.")] string name,
        [Description("Tool arguments as an object; omit when the tool takes none.")] Dictionary<string, JsonElement>? arguments,
        RequestContext<CallToolRequestParams> context,
        CancellationToken cancellationToken)
        => InvokeByName(name, arguments, context, requireReadOnly: false, cancellationToken);

    private async Task<CallToolResult> InvokeByName(
        string name,
        Dictionary<string, JsonElement>? arguments,
        RequestContext<CallToolRequestParams> context,
        bool requireReadOnly,
        CancellationToken cancellationToken)
    {
        var tool = _tools.FirstOrDefault(candidate => string.Equals(candidate.ProtocolTool.Name, name, StringComparison.Ordinal)
                                                     && !MetaNames.Contains(candidate.ProtocolTool.Name));
        if (tool == null)
            return new CallToolResult
            {
                IsError = true,
                Content = [new TextContentBlock { Text = $"No tool named '{name}'. Use find_tools to search." }]
            };

        // call_tool yalnızca açıkça ReadOnly işaretli araçları çalıştırır; işareti olmayan araç değiştiren sayılır.
        if (requireReadOnly && tool.ProtocolTool.Annotations?.ReadOnlyHint != true)
            return new CallToolResult
            {
                IsError = true,
                Content = [new TextContentBlock { Text = $"'{name}' is not a read-only tool. Run it with call_modify_tool." }]
            };

        var inner = new RequestContext<CallToolRequestParams>(
            context.Server,
            context.JsonRpcRequest,
            new CallToolRequestParams { Name = name, Arguments = arguments })
        {
            Services = context.Services,
            User = context.User,
            MatchedPrimitive = tool
        };
        return await tool.InvokeAsync(inner, cancellationToken);
    }

    private Tool? Find(string name) => _tools
        .Select(tool => tool.ProtocolTool)
        .FirstOrDefault(tool => string.Equals(tool.Name, name, StringComparison.Ordinal) && !MetaNames.Contains(tool.Name));

    private static string Shorten(string? description)
    {
        if (string.IsNullOrWhiteSpace(description)) return string.Empty;
        var text = description.Trim();
        var end = text.IndexOf(". ", StringComparison.Ordinal);
        if (end > 0 && end < 160) return text[..(end + 1)];
        return text.Length <= 160 ? text : text[..157] + "…";
    }
}
