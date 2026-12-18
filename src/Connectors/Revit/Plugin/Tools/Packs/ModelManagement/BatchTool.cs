using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using System;
using System.Collections.Generic;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

/// <summary>Runs several model-changing tools in order inside one undo group; any failure rolls everything back.</summary>
public sealed class BatchTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.BatchToolId;
    public string Description => McpProtocol.BatchDescription;

    /// <summary>Set by the registry once every tool is known.</summary>
    public Func<string, IMcpRevitTool?>? Resolver { get; set; }

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = RevitInspectionTools.GetDocument(application, Id);
        if (document == null) return RevitInspectionTools.NoDocument(Id);
        var a = JsonSerializer.Deserialize<BatchArguments>(request.ArgumentsJson, JsonOptions) ?? new BatchArguments();
        if (a.Operations == null || a.Operations.Count == 0) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "operations must not be empty.");
        if (a.Operations.Count > 20) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "At most 20 operations per batch.");
        if (Resolver == null) return BridgeResponse.Failure(Id, "NOT_READY", "The batch tool is not connected to the registry.");

        var tools = new List<IMcpRevitTool>();
        foreach (var operation in a.Operations)
        {
            var tool = Resolver(operation.Tool);
            if (tool == null) return BridgeResponse.Failure(Id, "TOOL_NOT_FOUND", $"Tool '{operation.Tool}' is not registered.");
            if (tool.Id == Id) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "A batch cannot contain a batch.");
            if (tool.Risk != McpToolRisk.ModelModify || tool.RequiresApproval)
                return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", $"'{tool.Id}' cannot run in a batch (only model-changing tools without approval).");
            tools.Add(tool);
        }

        var results = new List<object>();
        using var group = new TransactionGroup(document, "Modularis MCP - Batch");
        group.Start();
        for (var i = 0; i < tools.Count; i++)
        {
            var inner = new BridgeRequest
            {
                ToolId = tools[i].Id,
                SessionToken = request.SessionToken,
                ClientName = request.ClientName,
                Execution = request.Execution,
                ArgumentsJson = JsonSerializer.Serialize(a.Operations[i].Arguments, JsonOptions)
            };
            BridgeResponse response;
            try { response = tools[i].Execute(application, inner); }
            catch (Exception exception) { group.RollBack(); return BridgeResponse.Failure(Id, "BATCH_FAILED", $"Operation {i + 1} ({tools[i].Id}) threw: {exception.Message}. Nothing was changed."); }
            if (!response.Success)
            {
                group.RollBack();
                return BridgeResponse.Failure(Id, "BATCH_FAILED", $"Operation {i + 1} ({tools[i].Id}) failed: {response.Summary}. Nothing was changed.");
            }
            results.Add(new { index = i + 1, tool = tools[i].Id, summary = response.Summary });
        }
        if (a.DryRun)
        {
            group.RollBack();
            return RevitInspectionTools.Success(Id, "Dry run (rolled back): all operations succeed.", new { operations = results });
        }
        group.Assimilate();
        return RevitInspectionTools.Success(Id, $"{results.Count} operations done in one undo step.", new { operations = results });
    }
}
