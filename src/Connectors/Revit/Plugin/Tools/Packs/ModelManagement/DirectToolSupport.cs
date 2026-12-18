using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using System;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

/// <summary>Base of tools that run outside a transaction (read-only tools and UI actions such as link loading or synchronising).</summary>
public abstract class DirectToolBase<TArgs> : IMcpRevitTool where TArgs : new()
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public abstract string Id { get; }
    public abstract string Description { get; }
    protected abstract object Run(UIApplication application, Document document, TArgs args, out string summary);

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = RevitInspectionTools.GetDocument(application, Id);
        if (document == null) return RevitInspectionTools.NoDocument(Id);
        TArgs args;
        try { args = JsonSerializer.Deserialize<TArgs>(request.ArgumentsJson, JsonOptions) ?? new TArgs(); }
        catch (JsonException exception) { return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", exception.Message); }
        try
        {
            var data = Run(application, document, args, out var summary);
            return RevitInspectionTools.Success(Id, summary, data);
        }
        catch (ToolException exception) { return BridgeResponse.Failure(Id, exception.Code, exception.Message); }
        catch (Exception exception) { return BridgeResponse.Failure(Id, "OPERATION_FAILED", exception.Message); }
    }
}

/// <summary>Arguments of tools that take none.</summary>
public sealed class EmptyArguments { }
