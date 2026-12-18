using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Modularis.Revit.Mcp.Tools;

internal static class SelectionSupport
{
    public static SelectionFilterElement? Find(Document document, long? id, string? name)
    {
        if (id.HasValue) return document.GetElement(ToolUtil.Eid(id.Value)) as SelectionFilterElement;
        if (string.IsNullOrWhiteSpace(name)) return null;
        return new FilteredElementCollector(document).OfClass(typeof(SelectionFilterElement)).Cast<SelectionFilterElement>()
            .FirstOrDefault(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase));
    }

    public static List<View> ViewsUsing(Document document, ElementId filterId)
        => new FilteredElementCollector(document).OfClass(typeof(View)).Cast<View>()
            .Where(v => { try { return v.GetFilters().Contains(filterId); } catch { return false; } }).ToList();
}

public sealed class SaveSelectionTool : WriteToolBase<SaveSelectionArguments>
{
    public override string Id => McpProtocol.SaveSelectionToolId;
    public override string Description => McpProtocol.SaveSelectionDescription;
    protected override string Summary => "Selection saved.";

    protected override object Apply(Document document, SaveSelectionArguments a)
    {
        if (string.IsNullOrWhiteSpace(a.Name)) throw new ToolException("INVALID_ARGUMENT", "name is required.");
        var elements = ToolUtil.Elements(document, a.ElementIds);
        var ids = elements.Select(e => e.Id).ToList();
        var existing = SelectionSupport.Find(document, null, a.Name);
        SelectionFilterElement target;
        var replaced = false;
        if (existing != null)
        {
            if (!a.Overwrite) throw new ToolException("INVALID_ARGUMENT", $"A selection named '{a.Name}' exists. Set overwrite to replace it.");
            target = existing; replaced = true;
        }
        else
        {
            if (new FilteredElementCollector(document).OfClass(typeof(FilterElement)).Cast<FilterElement>().Any(f => string.Equals(f.Name, a.Name, StringComparison.OrdinalIgnoreCase)))
                throw new ToolException("INVALID_ARGUMENT", $"The name '{a.Name}' is already used by a view filter.");
            target = SelectionFilterElement.Create(document, a.Name);
        }
        target.SetElementIds(ids);
        return new { selectionId = ToolUtil.L(target.Id), name = target.Name, elementCount = ids.Count, replaced };
    }
}

public sealed class ListSavedSelectionsTool : DirectToolBase<ListSavedSelectionsArguments>
{
    public override string Id => McpProtocol.ListSavedSelectionsToolId;
    public override string Description => McpProtocol.ListSavedSelectionsDescription;

    protected override object Run(UIApplication application, Document document, ListSavedSelectionsArguments a, out string summary)
    {
        var rows = new FilteredElementCollector(document).OfClass(typeof(SelectionFilterElement)).Cast<SelectionFilterElement>()
            .OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
            .Select(s => new { id = ToolUtil.L(s.Id), name = s.Name, elementCount = s.GetElementIds().Count, usedByViews = SelectionSupport.ViewsUsing(document, s.Id).Count }).ToList();
        summary = $"{rows.Count} saved selections.";
        return new { count = rows.Count, selections = rows };
    }
}

public sealed class LoadSelectionTool : DirectToolBase<LoadSelectionArguments>
{
    public override string Id => McpProtocol.LoadSelectionToolId;
    public override string Description => McpProtocol.LoadSelectionDescription;

    protected override object Run(UIApplication application, Document document, LoadSelectionArguments a, out string summary)
    {
        var selection = SelectionSupport.Find(document, a.SelectionId, a.Name) ?? throw new ToolException("NOT_FOUND", "The saved selection was not found.");
        var ids = new HashSet<ElementId>(selection.GetElementIds().Where(i => document.GetElement(i) != null));
        var uiDocument = application.ActiveUIDocument ?? throw new ToolException("NO_DOCUMENT", "There is no active document.");
        if (a.Add) foreach (var current in uiDocument.Selection.GetElementIds()) ids.Add(current);
        uiDocument.Selection.SetElementIds(ids.ToList());
        summary = $"Selected {ids.Count} element(s).";
        return new { name = selection.Name, selectedCount = ids.Count };
    }
}

public sealed class DeleteSavedSelectionTool : WriteToolBase<DeleteSavedSelectionArguments>
{
    public override string Id => McpProtocol.DeleteSavedSelectionToolId;
    public override string Description => McpProtocol.DeleteSavedSelectionDescription;
    protected override string Summary => "Selection deleted.";

    protected override object Apply(Document document, DeleteSavedSelectionArguments a)
    {
        var selection = SelectionSupport.Find(document, a.SelectionId, a.Name) ?? throw new ToolException("NOT_FOUND", "The saved selection was not found.");
        var users = SelectionSupport.ViewsUsing(document, selection.Id);
        if (users.Count > 0 && !a.Force) throw new ToolException("INVALID_ARGUMENT", $"{users.Count} view(s) or template(s) use this selection as a filter. Set force to delete it anyway.");
        var name = selection.Name;
        document.Delete(selection.Id);
        return new { deleted = name, viewsThatUsedIt = users.Count };
    }
}

public sealed class GetGroupsTool : DirectToolBase<GetGroupsArguments>
{
    public override string Id => McpProtocol.GetGroupsToolId;
    public override string Description => McpProtocol.GetGroupsDescription;

    protected override object Run(UIApplication application, Document document, GetGroupsArguments a, out string summary)
    {
        if (a.GroupId.HasValue)
        {
            var group = document.GetElement(ToolUtil.Eid(a.GroupId.Value)) as Group ?? throw new ToolException("NOT_FOUND", $"Group {a.GroupId} was not found.");
            var members = group.GetMemberIds().Select(i => document.GetElement(i)).Where(e => e != null)
                .Select(e => new { id = ToolUtil.L(e!.Id), category = e.Category?.Name, type = (document.GetElement(e.GetTypeId()) as ElementType)?.Name ?? e.Name }).ToList();
            summary = $"{members.Count} members.";
            return new { groupId = a.GroupId, name = group.GroupType.Name, memberCount = members.Count, members };
        }
        var kind = (a.Kind ?? "").Trim().ToLowerInvariant();
        var groups = new FilteredElementCollector(document).OfClass(typeof(Group)).Cast<Group>().ToList();
        bool IsDetail(Group g) => g.Category != null && (int)ToolUtil.L(g.Category.Id) == (int)BuiltInCategory.OST_IOSDetailGroups;
        if (kind == "model") groups = groups.Where(g => !IsDetail(g)).ToList();
        else if (kind == "detail") groups = groups.Where(IsDetail).ToList();
        else if (kind.Length > 0) throw new ToolException("INVALID_ARGUMENT", "kind must be model or detail.");
        var rows = groups.GroupBy(g => g.GroupType.Id).Select(g =>
        {
            var first = g.First();
            return new
            {
                typeId = ToolUtil.L(g.Key), name = first.GroupType.Name, kind = IsDetail(first) ? "detail" : "model",
                instanceCount = g.Count(), memberCount = first.GetMemberIds().Count,
                instanceIds = g.Take(50).Select(x => ToolUtil.L(x.Id)).ToList()
            };
        }).OrderBy(r => r.name, StringComparer.OrdinalIgnoreCase).ToList();
        summary = $"{rows.Count} group types.";
        return new { groupTypeCount = rows.Count, instanceCount = groups.Count, groupTypes = rows };
    }
}

public sealed class GetAssembliesTool : DirectToolBase<GetAssembliesArguments>
{
    public override string Id => McpProtocol.GetAssembliesToolId;
    public override string Description => McpProtocol.GetAssembliesDescription;

    protected override object Run(UIApplication application, Document document, GetAssembliesArguments a, out string summary)
    {
        if (a.AssemblyId.HasValue)
        {
            var assembly = document.GetElement(ToolUtil.Eid(a.AssemblyId.Value)) as AssemblyInstance ?? throw new ToolException("NOT_FOUND", $"Assembly {a.AssemblyId} was not found.");
            var members = assembly.GetMemberIds().Select(i => document.GetElement(i)).Where(e => e != null)
                .Select(e => new { id = ToolUtil.L(e!.Id), category = e.Category?.Name, type = (document.GetElement(e.GetTypeId()) as ElementType)?.Name ?? e.Name }).ToList();
            summary = $"{members.Count} members.";
            return new { assemblyId = a.AssemblyId, name = assembly.AssemblyTypeName, memberCount = members.Count, members };
        }
        var rows = new FilteredElementCollector(document).OfClass(typeof(AssemblyInstance)).Cast<AssemblyInstance>()
            .Select(x => new { id = ToolUtil.L(x.Id), name = x.Name, typeName = x.AssemblyTypeName, memberCount = x.GetMemberIds().Count })
            .OrderBy(r => r.typeName, StringComparer.OrdinalIgnoreCase).ThenBy(r => r.name, StringComparer.OrdinalIgnoreCase).ToList();
        summary = $"{rows.Count} assemblies.";
        return new { count = rows.Count, assemblies = rows };
    }
}
