using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;

namespace Modularis.MCP.Optimization;

public static class McpOptimizationExtensions
{
    /// <summary>~4 karakter = 1 token kaba tahmini (ölçüm için yeterli).</summary>
    public static int EstimateTokens(int characters) => (characters + 3) / 4;

    /// <summary>
    /// Bir MCP sunucusuna ortak optimizasyonları ekler. Her gateway'in Program.cs'inde
    /// <c>.AddMcpServer()...WithToolsFromAssembly().AddModularisOptimization()</c> yeterlidir; araçlar değişmez.
    /// </summary>
    public static IMcpServerBuilder AddModularisOptimization(this IMcpServerBuilder builder, Action<OptimizationOptions>? configure = null)
    {
        var options = new OptimizationOptions();
        configure?.Invoke(options);
        if (options.Disabled) return builder;

        if (options.LazyActive)
        {
            builder.Services.AddSingleton(options);
            builder.WithTools<LazyDiscoveryTools>();
        }

        return builder.WithRequestFilters(filters =>
        {
            filters.AddListToolsFilter(next => async (context, cancellationToken) =>
            {
                var result = await next(context, cancellationToken);
                var before = options.LogTokens ? Measure(result) : 0;
                if (options.LazyActive)
                {
                    var total = result.Tools.Count;
                    result.Tools = result.Tools
                        .Where(tool => options.CoreTools.Contains(tool.Name) || LazyDiscoveryTools.MetaNames.Contains(tool.Name))
                        .ToList();
                    if (options.LogTokens) Log($"lazy discovery: listing {result.Tools.Count} of {total} tools");
                }
                if (options.StripOutputSchemas)
                    foreach (var tool in result.Tools) tool.OutputSchema = null;
                if (options.LogTokens)
                    Log($"tools/list tools={result.Tools.Count} tokens {EstimateTokens(before)} -> {EstimateTokens(Measure(result))}");
                return result;
            });

            filters.AddCallToolFilter(next => async (context, cancellationToken) =>
            {
                CallToolResult result;
                try
                {
                    result = await next(context, cancellationToken);
                }
                catch (Exception ex) when (options.SurfaceToolErrors && ex is not OperationCanceledException)
                {
                    // SDK bu istisnayı "An error occurred invoking '...'." metnine çevirir ve gerçek nedeni atar.
                    result = new CallToolResult { IsError = true, Content = [new TextContentBlock { Text = ToolErrorText.Format(context.Params?.Name, ex) }] };
                }
                var truncated = 0;
                if (options.MaxResultTextChars > 0 && result.Content != null)
                {
                    foreach (var block in result.Content)
                    {
                        if (block is TextContentBlock text && text.Text.Length > options.MaxResultTextChars)
                        {
                            truncated += text.Text.Length - options.MaxResultTextChars;
                            text.Text = text.Text[..options.MaxResultTextChars]
                                + $"\n…[truncated {truncated} chars by Modularis; request fewer fields, a smaller limit or a narrower filter]";
                        }
                    }
                }
                if (options.UsageLog) UsageLog.Record(options, context.Params, result, EstimateTokens(Measure(result)));
                if (options.LogTokens)
                    Log($"tools/call {context.Params?.Name} tokens~{EstimateTokens(Measure(result))}{(truncated > 0 ? $" truncated={truncated}" : string.Empty)}");
                return result;
            });
        });
    }

    private static int Measure(object value)
    {
        try { return JsonSerializer.Serialize(value, McpJsonUtilities.DefaultOptions).Length; }
        catch { return 0; }
    }

    private static void Log(string message) => Console.Error.WriteLine("[modularis-opt] " + message);
}
