using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Core.Scripting;
using Modularis.Revit.Mcp.Execution;
using Modularis.Revit.Mcp.Scripting;
using System;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

/// <summary>
/// execute_revit_code: runs a short IronPython script against the active document. The script is checked by
/// <see cref="ScriptPolicy"/>, a real run needs the person's approval in Revit (the dialog shows the code), the whole
/// script runs in one transaction, and a dry run executes it and rolls everything back.
/// </summary>
public sealed class ExecuteRevitCodeTool : IMcpRevitTool, IMcpRevitApprovalDescriber, IMcpRevitOptionalChange
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private const int DefaultTimeoutSeconds = 30;
    private const int MaxTimeoutSeconds = 120;

    public string Id => McpProtocol.ExecuteRevitCodeToolId;
    public string Description => McpProtocol.ExecuteRevitCodeDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = application.ActiveUIDocument?.Document;
        if (document == null) return RevitInspectionTools.NoDocument(Id);
        var args = Read(request);

        var violations = ScriptPolicy.Check(args.Code);
        if (violations.Count > 0)
        {
            var refused = BridgeResponse.Failure(Id, "SCRIPT_POLICY_VIOLATION", "The code uses something this tool does not allow: " + string.Join(" ", violations.Take(8)));
            refused.Data = new { violations };
            return refused;
        }

        var seconds = Math.Min(Math.Max(args.TimeoutSeconds ?? DefaultTimeoutSeconds, 1), MaxTimeoutSeconds);
        using var transaction = new Transaction(document, "Modularis MCP - Script");
        transaction.Start();
        var outcome = RevitScriptRunner.Run(application, document, args.Code, TimeSpan.FromSeconds(seconds));
        var dryRun = request.Execution.DryRun;

        if (!outcome.Success || dryRun)
        {
            transaction.RollBack();
            if (!outcome.Success)
            {
                var failed = BridgeResponse.Failure(Id, "SCRIPT_FAILED", "The script failed; nothing was changed.");
                failed.Data = new { error = outcome.Error, output = outcome.Output, outputTruncated = outcome.OutputTruncated };
                return failed;
            }
            var preview = RevitInspectionTools.Success(Id, "The script ran and every change was rolled back (dry run).",
                new { dryRun = true, result = outcome.Result, output = outcome.Output, outputTruncated = outcome.OutputTruncated, timeoutEnforced = outcome.TimeoutEnforced });
            if (!outcome.TimeoutEnforced) preview.Warnings.Add("The script time limit could not be enforced in this Revit session.");
            return preview;
        }

        if (transaction.Commit() != TransactionStatus.Committed)
            return BridgeResponse.Failure(Id, "SCRIPT_COMMIT_FAILED", "Revit could not commit the script's changes; nothing was changed.");

        var response = RevitInspectionTools.Success(Id, "The script ran and its changes were committed.",
            new { dryRun = false, result = outcome.Result, output = outcome.Output, outputTruncated = outcome.OutputTruncated, timeoutEnforced = outcome.TimeoutEnforced });
        if (!outcome.TimeoutEnforced) response.Warnings.Add("The script time limit could not be enforced in this Revit session.");
        return response;
    }

    public string DescribeForApproval(UIApplication application, BridgeRequest request)
    {
        var args = Read(request);
        var code = args.Code ?? string.Empty;
        var shown = code.Length <= 1500 ? code : code.Substring(0, 1500) + "\n... (" + (code.Length - 1500) + " more characters)";
        var lines = code.Split('\n').Length;
        var violations = ScriptPolicy.Check(code);
        var header = string.IsNullOrWhiteSpace(args.Description) ? "(no description given)" : args.Description!.Trim();
        var text = $"Purpose: {header}\n\nPython script, {lines} line(s):\n{shown}";
        if (violations.Count > 0) text += "\n\nThis script will be refused: " + string.Join(" ", violations.Take(4));
        return text + "\n\nThe script runs in one Revit transaction. Ctrl+Z in Revit undoes it.";
    }

    private static ExecuteRevitCodeArguments Read(BridgeRequest request) =>
        JsonSerializer.Deserialize<ExecuteRevitCodeArguments>(string.IsNullOrWhiteSpace(request.ArgumentsJson) ? "{}" : request.ArgumentsJson, JsonOptions) ?? new ExecuteRevitCodeArguments();
}
