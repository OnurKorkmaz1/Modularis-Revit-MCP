using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

/// <summary>A validation or Revit failure with a stable error code.</summary>
public sealed class ToolException : Exception
{
    public string Code { get; }
    public ToolException(string code, string message) : base(message) { Code = code; }
}

/// <summary>
/// Base of the authoring tools: one transaction, a dry run that runs the real edit and rolls it back,
/// and uniform error reporting.
/// </summary>
public abstract class WriteToolBase<TArgs> : IMcpRevitTool where TArgs : WriteArgumentsBase, new()
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public abstract string Id { get; }
    public abstract string Description { get; }
    protected abstract string Summary { get; }
    protected abstract object Apply(Document document, TArgs args);

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = RevitInspectionTools.GetDocument(application, Id);
        if (document == null) return RevitInspectionTools.NoDocument(Id);
        TArgs args;
        try { args = JsonSerializer.Deserialize<TArgs>(request.ArgumentsJson, JsonOptions) ?? new TArgs(); }
        catch (JsonException exception) { return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", exception.Message); }

        using var transaction = new Transaction(document, "Modularis MCP - " + Id);
        transaction.Start();
        try
        {
            var data = Apply(document, args);
            if (args.DryRun)
            {
                transaction.RollBack();
                return RevitInspectionTools.Success(Id, "Dry run (rolled back): " + Summary, data);
            }
            transaction.Commit();
            return RevitInspectionTools.Success(Id, Summary, data);
        }
        catch (ToolException exception)
        {
            if (transaction.HasStarted()) transaction.RollBack();
            return BridgeResponse.Failure(Id, exception.Code, exception.Message);
        }
        catch (Exception exception)
        {
            if (transaction.HasStarted()) transaction.RollBack();
            return BridgeResponse.Failure(Id, "OPERATION_FAILED", exception.Message);
        }
    }
}

internal static class ToolUtil
{
    public static double Mm(double value) => UnitCompat.FromMillimetersToInternalLength(value);
    public static ElementId Eid(long value) => ElementIdCompat.FromInt64(value);
    public static long L(ElementId id) => ElementIdCompat.ToInt64(id);

    public static List<Element> Elements(Document document, IEnumerable<long>? ids, int max = 5000)
    {
        var list = new List<Element>();
        if (ids == null) throw new ToolException("INVALID_ARGUMENT", "elementIds is required.");
        foreach (var id in ids.Distinct())
        {
            var element = document.GetElement(Eid(id)) ?? throw new ToolException("ELEMENT_NOT_FOUND", $"Element {id} was not found.");
            list.Add(element);
        }
        if (list.Count == 0) throw new ToolException("INVALID_ARGUMENT", "At least one element ID is required.");
        if (list.Count > max) throw new ToolException("INVALID_ARGUMENT", $"At most {max} elements per call.");
        return list;
    }

    public static BuiltInCategory Category(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ToolException("INVALID_ARGUMENT", "A category is required.");
        var text = name.Trim();
        if (!text.StartsWith("OST_", StringComparison.OrdinalIgnoreCase)) text = "OST_" + text;
        if (!Enum.TryParse<BuiltInCategory>(text, true, out var category))
            throw new ToolException("INVALID_ARGUMENT", $"Unknown category '{name}'. Use a BuiltInCategory name such as OST_Walls.");
        return category;
    }

    public static T? ByName<T>(Document document, string? name) where T : Element
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        return new FilteredElementCollector(document).OfClass(typeof(T)).Cast<T>()
            .FirstOrDefault(e => string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase));
    }

    public static T Resolve<T>(Document document, long? id, string? name, string what) where T : Element
    {
        var found = id.HasValue ? document.GetElement(Eid(id.Value)) as T : ByName<T>(document, name);
        return found ?? throw new ToolException("NOT_FOUND", $"{what} was not found. Give a valid id or name.");
    }

    public static Level ResolveLevel(Document document, long? id, string? name) => Resolve<Level>(document, id, name, "Level");
}
