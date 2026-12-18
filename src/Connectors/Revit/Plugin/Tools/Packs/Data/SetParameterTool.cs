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

public sealed class SetParameterTool : IMcpRevitTool, IMcpRevitSemanticValidator
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.SetParameterToolId; public string Description => McpProtocol.SetParameterDescription;
    public BridgeResponse Execute(UIApplication app, BridgeRequest request)
    {
        var doc = RevitInspectionTools.GetDocument(app, Id); if (doc == null) return RevitInspectionTools.NoDocument(Id);
        var a = JsonSerializer.Deserialize<SetParameterArguments>(request.ArgumentsJson, Options) ?? new SetParameterArguments(); var element = doc.GetElement(ElementIdCompat.FromInt64(a.ElementId));
        if (element == null) return BridgeResponse.Failure(Id, "ELEMENT_NOT_FOUND", "The requested element was not found.");
        var parameter = element.Parameters.Cast<Parameter>().FirstOrDefault(p => string.Equals(p.Definition?.Name, a.ParameterName, StringComparison.OrdinalIgnoreCase));
        if (parameter == null) return BridgeResponse.Failure(Id, "PARAMETER_NOT_FOUND", "The requested parameter was not found.");
        if (parameter.IsReadOnly) return BridgeResponse.Failure(Id, "PARAMETER_READ_ONLY", "The requested parameter is read-only.");
        var before = parameter.AsValueString() ?? parameter.AsString(); if (a.DryRun) return RevitInspectionTools.Success(Id, "Parameter change previewed.", new { elementId = a.ElementId, parameter = a.ParameterName, before, after = a.Value, dryRun = true });
        using var transaction = new Transaction(doc, "Modularis MCP - Set Parameter"); transaction.Start();
        if (!Set(parameter, a.Value)) { transaction.RollBack(); return BridgeResponse.Failure(Id, "INVALID_VALUE", "The value could not be converted to the parameter storage type."); }
        transaction.Commit(); var after = parameter.AsValueString() ?? parameter.AsString();
        return RevitInspectionTools.Success(Id, "Parameter updated on 1 target element.", new { elementId = a.ElementId, parameter = a.ParameterName, before, after, dryRun = false, targetModifiedCount = 1 });
    }
    internal static bool Set(Parameter parameter, string value) => parameter.StorageType switch { StorageType.String => parameter.Set(value), StorageType.Integer => int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var i) && parameter.Set(i), StorageType.Double => parameter.SetValueString(value) || (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) && parameter.Set(d)), StorageType.ElementId => long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var id) && parameter.Set(ElementIdCompat.FromInt64(id)), _ => false };
    public IReadOnlyList<ValidationCheckResult> Validate(UIApplication app, BridgeRequest request, BridgeResponse response)
    {
        var a = JsonSerializer.Deserialize<SetParameterArguments>(request.ArgumentsJson, Options) ?? new SetParameterArguments();
        var parameter = app.ActiveUIDocument?.Document.GetElement(ElementIdCompat.FromInt64(a.ElementId))?
            .Parameters.Cast<Parameter>().FirstOrDefault(p => string.Equals(p.Definition?.Name, a.ParameterName, StringComparison.OrdinalIgnoreCase));
        var passed = parameter != null && Matches(parameter, a.Value);
        return new[] { Check("parameter_value_matches", passed, passed ? "The committed parameter value matches the request." : "The committed parameter value does not match the request.") };
    }
    internal static bool Matches(Parameter parameter, string expected) => parameter.StorageType switch
    {
        StorageType.String => string.Equals(parameter.AsString(), expected, StringComparison.Ordinal),
        StorageType.Integer => int.TryParse(expected, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) && parameter.AsInteger() == value,
        StorageType.ElementId => long.TryParse(expected, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) && ElementIdCompat.ToInt64(parameter.AsElementId()) == value,
        StorageType.Double => Normalize(expected).Length > 0 && Normalize(parameter.AsValueString()).StartsWith(Normalize(expected), StringComparison.OrdinalIgnoreCase),
        _ => false
    };
    internal static ValidationCheckResult Check(string code, bool passed, string message) => new() { Code = code, Status = passed ? ValidationStatuses.Passed : ValidationStatuses.Failed, Message = message };
    private static string Normalize(string? value) => (value ?? string.Empty).Replace(" ", string.Empty).Trim();
}
