using Modularis.MCP.Optimization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Modularis.Revit.Mcp.Gateway.Bridge;
using Modularis.Revit.Mcp.Gateway.Knowledge;
using Modularis.Revit.Mcp.Gateway.Memory;
using Modularis.MCP.Observability;
using Modularis.Revit.Mcp.Gateway.Execution;

var builder = Host.CreateApplicationBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddConsole(options => options.LogToStandardErrorThreshold = LogLevel.Trace);
builder.Services.AddSingleton(new BridgeClientOptions(args));
builder.Services.AddSingleton<RevitBridgeClient>();
builder.Services.AddSingleton<KnowledgeCatalogService>();
builder.Services.AddSingleton<ProjectMemoryService>();
builder.Services.AddSingleton<IOperationEventSink, JsonlOperationEventSink>();
builder.Services.AddSingleton<OperationStateStore>();
builder.Services.AddHostedService<RevitSessionLifetimeMonitor>();
builder.Services.AddMcpServer()
    .WithStdioServerTransport()
    .WithToolsFromAssembly()
    .AddModularisOptimization(options =>
    {
        options.ProductName = "revit";
        // Yalnızca sık kullanılan okuma araçları ve keşif araçları listelenir; kalanı find_tools / call_tool ile bulunur.
        options.CoreTools = new HashSet<string>(StringComparer.Ordinal)
        {
            "get_revit_status", "get_active_view", "get_project_context", "query_elements",
            "get_element_properties", "get_selected_elements", "get_levels", "get_views", "get_sheets", "show_elements",
            "get_warnings", "get_rooms", "get_tags", "find_untagged_elements", "get_element_locations",
            "set_parameter", "tag_elements", "tag_elements_in_view", "override_graphics", "set_section_box", "create_sheet", "create_room_finishes", "list_saved_tools", "run_saved_tool",
            "search_tools", "describe_tool", "search_skills", "describe_skill"
        };
    })
    .WithResourcesFromAssembly();

await builder.Build().RunAsync();
