using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using Modularis.MCP.Validation;
using Modularis.Revit.Mcp.Validation;

namespace Modularis.Revit.Mcp.Tools;

public sealed class BatchSetParametersTool : IMcpRevitTool, IMcpRevitSemanticValidator
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.BatchSetParametersToolId; public string Description => McpProtocol.BatchSetParametersDescription;
    public BridgeResponse Execute(UIApplication app, BridgeRequest request)
    {
        var doc = RevitInspectionTools.GetDocument(app, Id); if (doc == null) return RevitInspectionTools.NoDocument(Id); var a = JsonSerializer.Deserialize<BatchSetParametersArguments>(request.ArgumentsJson, Options) ?? new BatchSetParametersArguments();
        var targets = RevitInspectionTools.ElementsByIds(doc, a.ElementIds).Select(element => new { element, parameter = element.Parameters.Cast<Parameter>().FirstOrDefault(p => string.Equals(p.Definition?.Name, a.ParameterName, StringComparison.OrdinalIgnoreCase)) }).ToArray();
        var failures = targets.Where(x => x.parameter == null || x.parameter.IsReadOnly).Select(x => ElementIdCompat.ToInt64(x.element.Id)).ToArray(); if (a.DryRun) return RevitInspectionTools.Success(Id, "Batch parameter change previewed.", new { count = targets.Length, writableCount = targets.Length - failures.Length, failedElementIds = failures, dryRun = true });
        using var transaction = new Transaction(doc, "Modularis MCP - Batch Set Parameters"); transaction.Start(); var updated = new List<long>(); foreach (var target in targets.Where(x => x.parameter != null && !x.parameter.IsReadOnly)) if (SetParameterTool.Set(target.parameter!, a.Value)) updated.Add(ElementIdCompat.ToInt64(target.element.Id)); transaction.Commit();
        return RevitInspectionTools.Success(Id, $"Updated {updated.Count} parameter(s).", new { count = updated.Count, updatedElementIds = updated, failedElementIds = failures, dryRun = false });
    }
    public IReadOnlyList<ValidationCheckResult> Validate(UIApplication app, BridgeRequest request, BridgeResponse response)
    {
        var a = JsonSerializer.Deserialize<BatchSetParametersArguments>(request.ArgumentsJson, Options) ?? new BatchSetParametersArguments();
        var document = app.ActiveUIDocument?.Document;
        var mismatches = document == null ? a.ElementIds : a.ElementIds.Where(id =>
        {
            var parameter = document.GetElement(ElementIdCompat.FromInt64(id))?.Parameters.Cast<Parameter>()
                .FirstOrDefault(p => string.Equals(p.Definition?.Name, a.ParameterName, StringComparison.OrdinalIgnoreCase));
            return parameter == null || !SetParameterTool.Matches(parameter, a.Value);
        }).ToArray();
        var passed = a.ElementIds.Length > 0 && mismatches.Length == 0;
        return new[] { SetParameterTool.Check("batch_parameter_values_match", passed,
            passed ? "All requested parameter values match." : $"{mismatches.Length} requested parameter value(s) do not match or no targets were supplied.") };
    }
}
