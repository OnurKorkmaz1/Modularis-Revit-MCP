using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Scripting;
using System;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

public sealed class ListSavedToolsTool : IMcpRevitTool
{
    public string Id => McpProtocol.ListSavedToolsToolId;
    public string Description => McpProtocol.ListSavedToolsDescription;

    public BridgeResponse Execute(UIApplication app, BridgeRequest request)
    {
        var tools = SavedToolStore.List()
            .Select(t => new { id = t.Id, name = t.Name, description = t.Description, runCount = t.RunCount, createdAt = t.CreatedAt })
            .ToArray();
        return RevitInspectionTools.Success(Id, $"Found {tools.Length} saved tool(s).", new { count = tools.Length, tools });
    }
}

public sealed class RunSavedToolTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.RunSavedToolToolId;
    public string Description => McpProtocol.RunSavedToolDescription;

    public BridgeResponse Execute(UIApplication app, BridgeRequest request)
    {
        var doc = RevitInspectionTools.GetDocument(app, Id);
        if (doc == null) return RevitInspectionTools.NoDocument(Id);

        var a = JsonSerializer.Deserialize<RunSavedToolArguments>(request.ArgumentsJson, Options) ?? new RunSavedToolArguments();
        var saved = SavedToolStore.Find(a.ToolId);
        if (saved == null)
            return BridgeResponse.Failure(Id, "SAVED_TOOL_NOT_FOUND", $"No saved tool found for '{a.ToolId}'.");

        var lineCount = saved.Code.Replace("\r\n", "\n").Split('\n').Length;
        if (a.DryRun)
        {
            return RevitInspectionTools.Success(Id,
                $"Would run saved tool '{saved.Name}' ({lineCount} line(s)).",
                new { id = saved.Id, name = saved.Name, description = saved.Description, lineCount, dryRun = true });
        }

        using var tx = new Transaction(doc, $"Modularis MCP - {saved.Name}");
        tx.Start();
        var outcome = RevitScriptRunner.Run(app, doc, saved.Code, TimeSpan.FromSeconds(15));
        if (!outcome.Success)
        {
            if (tx.GetStatus() == TransactionStatus.Started) tx.RollBack();
            return BridgeResponse.Failure(Id, "SAVED_TOOL_FAILED", outcome.Error);
        }
        tx.Commit();
        SavedToolStore.MarkRun(saved.Id);

        return RevitInspectionTools.Success(Id,
            $"Saved tool '{saved.Name}' completed.",
            new { id = saved.Id, name = saved.Name, output = outcome.Output, result = outcome.Result, dryRun = false });
    }
}
