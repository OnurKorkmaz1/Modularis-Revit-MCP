using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Modularis.Revit.Mcp.Tools;

internal static class BindingOps
{
    public sealed record Row(string Name, Definition Definition, ElementBinding Binding, Guid? Guid, bool Shared);

    public static List<Row> All(Document document)
    {
        var shared = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        foreach (var s in new FilteredElementCollector(document).OfClass(typeof(SharedParameterElement)).Cast<SharedParameterElement>())
            shared[s.Name] = s.GuidValue;
        var rows = new List<Row>();
        var it = document.ParameterBindings.ForwardIterator();
        while (it.MoveNext())
        {
            if (it.Key is not Definition def || it.Current is not ElementBinding binding) continue;
            var isShared = shared.TryGetValue(def.Name, out var guid);
            rows.Add(new Row(def.Name, def, binding, isShared ? guid : null, isShared));
        }
        return rows.OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public static string Kind(ElementBinding b) => b is InstanceBinding ? "instance" : "type";
}

public sealed class ListParameterBindingsTool : DirectToolBase<ListParameterBindingsArguments>
{
    public override string Id => McpProtocol.ListParameterBindingsToolId;
    public override string Description => McpProtocol.ListParameterBindingsDescription;

    protected override object Run(UIApplication application, Document document, ListParameterBindingsArguments a, out string summary)
    {
        var rows = BindingOps.All(document);
        if (!string.IsNullOrWhiteSpace(a.NameContains)) rows = rows.Where(r => r.Name.IndexOf(a.NameContains, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
        if (!string.IsNullOrWhiteSpace(a.Category))
            rows = rows.Where(r => r.Binding.Categories.Cast<Category>().Any(c => c.Name.IndexOf(a.Category, StringComparison.OrdinalIgnoreCase) >= 0)).ToList();
        var list = rows.Select(r => new
        {
            name = r.Name, binding = BindingOps.Kind(r.Binding), shared = r.Shared, guid = r.Guid?.ToString(),
            group = SafeGroup(r.Definition), dataType = SafeType(r.Definition),
            categories = r.Binding.Categories.Cast<Category>().Select(c => c.Name).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList()
        }).ToList();
        summary = $"{list.Count} parameter bindings.";
        return new { count = list.Count, parameters = list };
    }

    private static string? SafeGroup(Definition d) { try { return d.GetGroupTypeId().TypeId; } catch { return null; } }
    private static string? SafeType(Definition d) { try { return d.GetDataType().TypeId; } catch { return null; } }
}

public sealed class RemoveParameterBindingTool : WriteToolBase<RemoveParameterBindingArguments>
{
    public override string Id => McpProtocol.RemoveParameterBindingToolId;
    public override string Description => McpProtocol.RemoveParameterBindingDescription;
    protected override string Summary => "Parameter bindings removed.";

    protected override object Apply(Document document, RemoveParameterBindingArguments a)
    {
        if (a.Names == null || a.Names.Count == 0) throw new ToolException("INVALID_ARGUMENT", "names is required.");
        var rows = BindingOps.All(document);
        var removed = new List<string>(); var missing = new List<string>();
        foreach (var name in a.Names.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var row = rows.FirstOrDefault(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase));
            if (row == null) { missing.Add(name); continue; }
            if (document.ParameterBindings.Remove(row.Definition)) removed.Add(row.Name); else missing.Add(name);
        }
        return new { removed, notRemoved = missing };
    }
}

public sealed class ExportSharedParameterFileTool : ExportToolBase<ExportSharedParameterFileArguments>
{
    public override string Id => McpProtocol.ExportSharedParameterFileToolId;
    public override string Description => McpProtocol.ExportSharedParameterFileDescription;

    protected override object Run(UIApplication application, Document document, ExportSharedParameterFileArguments a, out string summary)
    {
        if (string.IsNullOrWhiteSpace(a.FilePath)) throw new ToolException("INVALID_ARGUMENT", "filePath is required.");
        var path = Path.GetFullPath(a.FilePath);
        if (!path.EndsWith(".txt", StringComparison.OrdinalIgnoreCase)) throw new ToolException("INVALID_ARGUMENT", "filePath must end with .txt.");
        if (File.Exists(path) && !a.Overwrite) throw new ToolException("INVALID_ARGUMENT", "The file exists. Set overwrite to replace it.");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "");

        var app = application.Application;
        var previous = app.SharedParametersFilename;
        var count = 0;
        try
        {
            app.SharedParametersFilename = path;
            var file = app.OpenSharedParameterFile() ?? throw new ToolException("EXPORT_FAILED", "Revit could not open the new shared parameter file.");
            var group = file.Groups.Create(string.IsNullOrWhiteSpace(a.GroupName) ? "Modularis" : a.GroupName!);
            foreach (var s in new FilteredElementCollector(document).OfClass(typeof(SharedParameterElement)).Cast<SharedParameterElement>().OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase))
            {
                var def = s.GetDefinition();
                var options = new ExternalDefinitionCreationOptions(s.Name, def.GetDataType()) { GUID = s.GuidValue };
                group.Definitions.Create(options);
                count++;
            }
        }
        finally { app.SharedParametersFilename = previous; }
        summary = $"{count} shared parameters written.";
        return new { path, count };
    }
}

public sealed class SetParameterValueByGuidTool : WriteToolBase<SetParameterValueByGuidArguments>
{
    public override string Id => McpProtocol.SetParameterValueByGuidToolId;
    public override string Description => McpProtocol.SetParameterValueByGuidDescription;
    protected override string Summary => "Parameter values set.";

    protected override object Apply(Document document, SetParameterValueByGuidArguments a)
    {
        if (!Guid.TryParse(a.Guid, out var guid)) throw new ToolException("INVALID_ARGUMENT", "guid is not a valid GUID.");
        if (a.ElementIds == null || a.ElementIds.Count == 0) throw new ToolException("INVALID_ARGUMENT", "elementIds is required.");
        if (a.ElementIds.Count > 5000) throw new ToolException("INVALID_ARGUMENT", "Too many elements.");
        int set = 0; var failed = new List<object>();
        foreach (var id in a.ElementIds)
        {
            var element = document.GetElement(ToolUtil.Eid(id));
            if (element == null) { failed.Add(new { id, error = "Element not found." }); continue; }
            var p = element.get_Parameter(guid);
            if (p == null && a.IncludeType && document.GetElement(element.GetTypeId()) is Element type) p = type.get_Parameter(guid);
            if (p == null) { failed.Add(new { id, error = "Parameter not found." }); continue; }
            var error = ParameterSupport.TrySet(p, a.Value);
            if (error == null) set++; else failed.Add(new { id, error });
        }
        return new { set, failedCount = failed.Count, failed = failed.Take(50).ToList() };
    }
}
