using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Modularis.Revit.Mcp.Tools;

internal static class SheetOps
{
    public static ViewSheet Sheet(Document document, long id)
        => document.GetElement(ToolUtil.Eid(id)) as ViewSheet ?? throw new ToolException("NOT_FOUND", $"Sheet {id} was not found.");

    /// <summary>Sort key that orders A-2 before A-10.</summary>
    public static string Natural(string text)
        => System.Text.RegularExpressions.Regex.Replace(text ?? "", @"\d+", m => m.Value.PadLeft(12, '0')).ToLowerInvariant();

    public static FamilyInstance? TitleBlock(Document document, ViewSheet sheet)
        => new FilteredElementCollector(document, sheet.Id).OfCategory(BuiltInCategory.OST_TitleBlocks).WhereElementIsNotElementType().OfType<FamilyInstance>().FirstOrDefault();

    public static string Text(Parameter p)
    {
        try
        {
            var shown = p.AsValueString();
            if (!string.IsNullOrEmpty(shown)) return shown!;
            return p.StorageType switch
            {
                StorageType.String => p.AsString() ?? "",
                StorageType.Integer => p.AsInteger().ToString(CultureInfo.InvariantCulture),
                StorageType.Double => p.AsDouble().ToString("0.####", CultureInfo.InvariantCulture),
                StorageType.ElementId => ToolUtil.L(p.AsElementId()).ToString(CultureInfo.InvariantCulture),
                _ => ""
            };
        }
        catch { return ""; }
    }

    public static View? TemplateByIdOrName(Document document, long? id, string? name)
    {
        var template = id.HasValue ? document.GetElement(ToolUtil.Eid(id.Value)) as View
            : new FilteredElementCollector(document).OfClass(typeof(View)).Cast<View>().FirstOrDefault(v => v.IsTemplate && string.Equals(v.Name, name, StringComparison.OrdinalIgnoreCase));
        return template != null && template.IsTemplate ? template : null;
    }

    public static int Usage(Document document, ElementId templateId)
        => new FilteredElementCollector(document).OfClass(typeof(View)).Cast<View>().Count(v => !v.IsTemplate && v.ViewTemplateId == templateId);
}

public sealed class DuplicateSheetTool : WriteToolBase<DuplicateSheetArguments>
{
    public override string Id => McpProtocol.DuplicateSheetToolId;
    public override string Description => McpProtocol.DuplicateSheetDescription;
    protected override string Summary => "Sheet duplicated.";

    protected override object Apply(Document document, DuplicateSheetArguments a)
    {
        if (string.IsNullOrWhiteSpace(a.NewNumber)) throw new ToolException("INVALID_ARGUMENT", "newNumber is required.");
        var source = SheetOps.Sheet(document, a.SourceSheetId);
        if (source.IsPlaceholder) throw new ToolException("INVALID_ARGUMENT", "A placeholder sheet cannot be duplicated.");
        var mode = (a.ViewMode ?? "none").Trim().ToLowerInvariant();
        if (mode is not ("none" or "duplicate" or "withdetailing" or "asdependent")) throw new ToolException("INVALID_ARGUMENT", "viewMode must be none, duplicate, withdetailing or asdependent.");
        if (new FilteredElementCollector(document).OfClass(typeof(ViewSheet)).Cast<ViewSheet>().Any(s => string.Equals(s.SheetNumber, a.NewNumber, StringComparison.OrdinalIgnoreCase)))
            throw new ToolException("INVALID_ARGUMENT", $"Sheet number '{a.NewNumber}' is already used.");

        var titleBlock = SheetOps.TitleBlock(document, source);
        var sheet = ViewSheet.Create(document, titleBlock?.GetTypeId() ?? ElementId.InvalidElementId);
        sheet.SheetNumber = a.NewNumber;
        sheet.Name = string.IsNullOrWhiteSpace(a.NewName) ? source.Name : a.NewName!;

        var copiedParameters = 0;
        if (a.CopyParameters)
        {
            foreach (Parameter p in source.Parameters)
            {
                if (p.IsReadOnly || p.StorageType != StorageType.String) continue;
                var id = ToolUtil.L(p.Id);
                if (id == (long)BuiltInParameter.SHEET_NUMBER || id == (long)BuiltInParameter.SHEET_NAME) continue;
                var target = sheet.get_Parameter(p.Definition is InternalDefinition d ? d.BuiltInParameter : BuiltInParameter.INVALID) ?? sheet.LookupParameter(p.Definition.Name);
                if (target == null || target.IsReadOnly || target.StorageType != StorageType.String) continue;
                if (target.Set(p.AsString() ?? "")) copiedParameters++;
            }
        }

        var notes = new List<string>();
        var placed = 0;
        if (mode != "none")
        {
            var option = mode == "duplicate" ? ViewDuplicateOption.Duplicate : mode == "withdetailing" ? ViewDuplicateOption.WithDetailing : ViewDuplicateOption.AsDependent;
            foreach (var viewportId in source.GetAllViewports())
            {
                var viewport = document.GetElement(viewportId) as Viewport;
                if (viewport == null) continue;
                var view = document.GetElement(viewport.ViewId) as View;
                if (view == null) continue;
                try
                {
                    ElementId targetView = view.ViewType == ViewType.Legend ? view.Id : view.Duplicate(option);
                    var created = Viewport.Create(document, sheet.Id, targetView, viewport.GetBoxCenter());
                    created.ChangeTypeId(viewport.GetTypeId());
                    placed++;
                }
                catch (Exception exception) { notes.Add($"View '{view.Name}': {exception.Message}"); }
            }
        }
        var schedules = 0;
        if (a.CopySchedules)
        {
            foreach (var instance in new FilteredElementCollector(document, source.Id).OfClass(typeof(ScheduleSheetInstance)).Cast<ScheduleSheetInstance>())
            {
                if (instance.IsTitleblockRevisionSchedule) continue;
                try { ScheduleSheetInstance.Create(document, sheet.Id, instance.ScheduleId, instance.Point); schedules++; }
                catch (Exception exception) { notes.Add($"Schedule {ToolUtil.L(instance.ScheduleId)}: {exception.Message}"); }
            }
        }
        return new
        {
            sheetId = ToolUtil.L(sheet.Id), number = sheet.SheetNumber, name = sheet.Name,
            titleBlock = titleBlock == null ? null : titleBlock.Symbol.FamilyName + ": " + titleBlock.Name,
            parametersCopied = copiedParameters, viewsPlaced = placed, schedulesPlaced = schedules,
            notes = notes.Count == 0 ? null : notes
        };
    }
}

public sealed class RenumberSheetsTool : WriteToolBase<RenumberSheetsArguments>
{
    public override string Id => McpProtocol.RenumberSheetsToolId;
    public override string Description => McpProtocol.RenumberSheetsDescription;
    protected override string Summary => "Sheets renumbered.";

    protected override object Apply(Document document, RenumberSheetsArguments a)
    {
        var all = new FilteredElementCollector(document).OfClass(typeof(ViewSheet)).Cast<ViewSheet>().ToList();
        var plan = new List<(ViewSheet Sheet, string Number)>();
        if (a.Mapping != null && a.Mapping.Count > 0)
        {
            foreach (var m in a.Mapping)
            {
                if (string.IsNullOrWhiteSpace(m.NewNumber)) throw new ToolException("INVALID_ARGUMENT", "A mapping has an empty newNumber.");
                plan.Add((SheetOps.Sheet(document, m.SheetId), m.NewNumber.Trim()));
            }
        }
        else
        {
            List<ViewSheet> sheets;
            if (a.SheetIds != null && a.SheetIds.Count > 0) sheets = a.SheetIds.Distinct().Select(i => SheetOps.Sheet(document, i)).ToList();
            else
            {
                sheets = all.Where(s => string.IsNullOrEmpty(a.OnlyWithPrefix) || s.SheetNumber.StartsWith(a.OnlyWithPrefix, StringComparison.OrdinalIgnoreCase)).ToList();
                sheets = sheets.OrderBy(s => SheetOps.Natural(s.SheetNumber)).ToList();
            }
            if (sheets.Count == 0) throw new ToolException("NOT_FOUND", "No sheets matched.");
            if (a.Step < 1) throw new ToolException("INVALID_ARGUMENT", "step must be at least 1.");
            var number = a.StartNumber;
            foreach (var s in sheets) { plan.Add((s, ArchSupport.Pad(a.Prefix, number, a.Digits))); number += a.Step; }
        }
        if (plan.Count > 5000) throw new ToolException("INVALID_ARGUMENT", "At most 5000 sheets per call.");
        if (plan.GroupBy(p => p.Number, StringComparer.OrdinalIgnoreCase).Any(g => g.Count() > 1)) throw new ToolException("INVALID_ARGUMENT", "The new numbers are not unique.");
        var moving = new HashSet<long>(plan.Select(p => ToolUtil.L(p.Sheet.Id)));
        var clash = all.Where(s => !moving.Contains(ToolUtil.L(s.Id))).FirstOrDefault(s => plan.Any(p => string.Equals(p.Number, s.SheetNumber, StringComparison.OrdinalIgnoreCase)));
        if (clash != null) throw new ToolException("INVALID_ARGUMENT", $"Number '{clash.SheetNumber}' belongs to a sheet that is not part of the change.");

        var changes = plan.Where(p => p.Sheet.SheetNumber != p.Number).ToList();
        foreach (var (sheet, _) in changes) sheet.SheetNumber = "~" + ToolUtil.L(sheet.Id);
        foreach (var (sheet, number) in changes) sheet.SheetNumber = number;
        return new
        {
            renumberedCount = changes.Count, unchangedCount = plan.Count - changes.Count,
            sample = plan.Take(15).Select(p => new { sheetId = ToolUtil.L(p.Sheet.Id), name = p.Sheet.Name, number = p.Number }).ToList()
        };
    }
}

public sealed class CreatePlaceholderSheetTool : WriteToolBase<CreatePlaceholderSheetArguments>
{
    public override string Id => McpProtocol.CreatePlaceholderSheetToolId;
    public override string Description => McpProtocol.CreatePlaceholderSheetDescription;
    protected override string Summary => "Placeholder sheets created.";

    protected override object Apply(Document document, CreatePlaceholderSheetArguments a)
    {
        if (a.Items == null || a.Items.Count == 0) throw new ToolException("INVALID_ARGUMENT", "items must not be empty.");
        if (a.Items.Count > 200) throw new ToolException("INVALID_ARGUMENT", "At most 200 placeholder sheets per call.");
        var used = new HashSet<string>(new FilteredElementCollector(document).OfClass(typeof(ViewSheet)).Cast<ViewSheet>().Select(s => s.SheetNumber), StringComparer.OrdinalIgnoreCase);
        foreach (var item in a.Items)
        {
            if (string.IsNullOrWhiteSpace(item.Number)) throw new ToolException("INVALID_ARGUMENT", "A placeholder has no number.");
            if (!used.Add(item.Number)) throw new ToolException("INVALID_ARGUMENT", $"Sheet number '{item.Number}' is already used.");
        }
        var created = new List<object>();
        foreach (var item in a.Items)
        {
            var sheet = ViewSheet.CreatePlaceholder(document);
            sheet.SheetNumber = item.Number;
            sheet.Name = string.IsNullOrWhiteSpace(item.Name) ? item.Number : item.Name;
            created.Add(new { sheetId = ToolUtil.L(sheet.Id), number = sheet.SheetNumber, name = sheet.Name });
        }
        return new { count = created.Count, sheets = created };
    }
}

public sealed class AssignRevisionToSheetTool : WriteToolBase<AssignRevisionToSheetArguments>
{
    public override string Id => McpProtocol.AssignRevisionToSheetToolId;
    public override string Description => McpProtocol.AssignRevisionToSheetDescription;
    protected override string Summary => "Revision assignment changed.";

    protected override object Apply(Document document, AssignRevisionToSheetArguments a)
    {
        if (a.SheetIds == null || a.SheetIds.Count == 0) throw new ToolException("INVALID_ARGUMENT", "sheetIds must not be empty.");
        if (a.SheetIds.Count > 1000) throw new ToolException("INVALID_ARGUMENT", "At most 1000 sheets per call.");
        var revisions = Revision.GetAllRevisionIds(document).Select(i => document.GetElement(i)).OfType<Revision>().ToList();
        Revision? revision = null;
        if (a.RevisionId.HasValue) revision = revisions.FirstOrDefault(r => ToolUtil.L(r.Id) == a.RevisionId.Value);
        else if (a.RevisionNumber.HasValue) revision = revisions.FirstOrDefault(r => r.SequenceNumber == a.RevisionNumber.Value);
        else if (!string.IsNullOrWhiteSpace(a.RevisionDescription))
        {
            var matches = revisions.Where(r => string.Equals(r.Description, a.RevisionDescription, StringComparison.OrdinalIgnoreCase)).ToList();
            if (matches.Count > 1) throw new ToolException("INVALID_ARGUMENT", "Several revisions have this description. Give revisionId or revisionNumber.");
            revision = matches.FirstOrDefault();
        }
        else throw new ToolException("INVALID_ARGUMENT", "Give revisionId, revisionNumber or revisionDescription.");
        if (revision == null) throw new ToolException("NOT_FOUND", "The revision was not found.");

        var changed = new List<long>(); var skipped = new List<object>();
        foreach (var id in a.SheetIds.Distinct())
        {
            var sheet = document.GetElement(ToolUtil.Eid(id)) as ViewSheet;
            if (sheet == null) { skipped.Add(new { sheetId = id, reason = "not a sheet" }); continue; }
            var ids = new HashSet<ElementId>(sheet.GetAdditionalRevisionIds());
            var did = a.Remove ? ids.Remove(revision.Id) : ids.Add(revision.Id);
            if (!did) { skipped.Add(new { sheetId = id, reason = a.Remove ? "revision was not assigned" : "revision already assigned" }); continue; }
            sheet.SetAdditionalRevisionIds(ids.ToList());
            changed.Add(id);
        }
        return new { revision = revision.Description, revisionNumber = revision.SequenceNumber, action = a.Remove ? "removed" : "assigned", changedCount = changed.Count, changed, skipped };
    }
}

public sealed class GetTitleblockParametersTool : DirectToolBase<GetTitleblockParametersArguments>
{
    public override string Id => McpProtocol.GetTitleblockParametersToolId;
    public override string Description => McpProtocol.GetTitleblockParametersDescription;

    protected override object Run(UIApplication application, Document document, GetTitleblockParametersArguments a, out string summary)
    {
        var sheets = a.SheetIds != null && a.SheetIds.Count > 0
            ? a.SheetIds.Distinct().Select(i => SheetOps.Sheet(document, i)).ToList()
            : new FilteredElementCollector(document).OfClass(typeof(ViewSheet)).Cast<ViewSheet>().OrderBy(s => SheetOps.Natural(s.SheetNumber)).ToList();
        var max = Math.Max(1, a.MaxSheets);
        var wanted = a.ParameterNames == null || a.ParameterNames.Count == 0 ? null : new HashSet<string>(a.ParameterNames, StringComparer.OrdinalIgnoreCase);
        List<object> Read(Element element)
        {
            var list = new List<object>();
            foreach (Parameter p in element.Parameters)
            {
                var name = p.Definition?.Name;
                if (string.IsNullOrEmpty(name)) continue;
                if (wanted != null && !wanted.Contains(name!)) continue;
                list.Add(new { name, value = SheetOps.Text(p), readOnly = p.IsReadOnly });
            }
            return list.OrderBy(x => ((dynamic)x).name as string, StringComparer.OrdinalIgnoreCase).ToList();
        }
        var rows = new List<object>();
        foreach (var sheet in sheets.Take(max))
        {
            var tb = SheetOps.TitleBlock(document, sheet);
            rows.Add(new
            {
                sheetId = ToolUtil.L(sheet.Id), number = sheet.SheetNumber, name = sheet.Name, placeholder = sheet.IsPlaceholder,
                titleBlockId = tb == null ? (long?)null : ToolUtil.L(tb.Id), titleBlock = tb == null ? null : tb.Symbol.FamilyName + ": " + tb.Name,
                sheetParameters = Read(sheet), titleBlockParameters = tb == null ? new List<object>() : Read(tb)
            });
        }
        summary = $"{rows.Count} sheets.";
        return new { count = rows.Count, truncated = sheets.Count > max, sheets = rows };
    }
}

public sealed class SetTitleblockParametersTool : WriteToolBase<SetTitleblockParametersArguments>
{
    public override string Id => McpProtocol.SetTitleblockParametersToolId;
    public override string Description => McpProtocol.SetTitleblockParametersDescription;
    protected override string Summary => "Title block parameters set.";

    protected override object Apply(Document document, SetTitleblockParametersArguments a)
    {
        if (a.Changes == null || a.Changes.Count == 0) throw new ToolException("INVALID_ARGUMENT", "changes must not be empty.");
        if (a.Changes.Count > 500) throw new ToolException("INVALID_ARGUMENT", "At most 500 sheets per call.");
        var set = 0; var problems = new List<string>();
        foreach (var change in a.Changes)
        {
            var sheet = SheetOps.Sheet(document, change.SheetId);
            var tb = SheetOps.TitleBlock(document, sheet);
            foreach (var (name, value) in change.Values)
            {
                var p = sheet.LookupParameter(name) ?? tb?.LookupParameter(name);
                if (p == null) { problems.Add($"{sheet.SheetNumber}: parameter '{name}' not found"); continue; }
                var error = ParameterSupport.TrySet(p, value);
                if (error == null) set++; else problems.Add($"{sheet.SheetNumber}: '{name}' {error}");
            }
        }
        return new { valuesSet = set, problems = problems.Count == 0 ? null : problems };
    }
}

public sealed class ListViewTemplatesTool : DirectToolBase<ListViewTemplatesArguments>
{
    public override string Id => McpProtocol.ListViewTemplatesToolId;
    public override string Description => McpProtocol.ListViewTemplatesDescription;

    protected override object Run(UIApplication application, Document document, ListViewTemplatesArguments a, out string summary)
    {
        ViewType? filter = null;
        if (!string.IsNullOrWhiteSpace(a.ViewType))
        {
            if (!Enum.TryParse<ViewType>(a.ViewType.Trim(), true, out var parsed)) throw new ToolException("INVALID_ARGUMENT", "Unknown viewType.");
            filter = parsed;
        }
        var views = new FilteredElementCollector(document).OfClass(typeof(View)).Cast<View>().ToList();
        var usage = views.Where(v => !v.IsTemplate && v.ViewTemplateId != ElementId.InvalidElementId).GroupBy(v => v.ViewTemplateId).ToDictionary(g => g.Key, g => g.Count());
        var rows = views.Where(v => v.IsTemplate && (filter == null || v.ViewType == filter))
            .OrderBy(v => v.ViewType.ToString()).ThenBy(v => v.Name, StringComparer.OrdinalIgnoreCase)
            .Select(v => new { id = ToolUtil.L(v.Id), name = v.Name, viewType = v.ViewType.ToString(), usedByViews = usage.TryGetValue(v.Id, out var n) ? n : 0 }).ToList();
        summary = $"{rows.Count} view templates.";
        return new { count = rows.Count, templates = rows };
    }
}

public sealed class CreateViewTemplateFromViewTool : WriteToolBase<CreateViewTemplateFromViewArguments>
{
    public override string Id => McpProtocol.CreateViewTemplateFromViewToolId;
    public override string Description => McpProtocol.CreateViewTemplateFromViewDescription;
    protected override string Summary => "View template created.";

    protected override object Apply(Document document, CreateViewTemplateFromViewArguments a)
    {
        if (string.IsNullOrWhiteSpace(a.Name)) throw new ToolException("INVALID_ARGUMENT", "name is required.");
        var view = document.GetElement(ToolUtil.Eid(a.ViewId)) as View ?? throw new ToolException("NOT_FOUND", $"View {a.ViewId} was not found.");
        if (view.IsTemplate) throw new ToolException("INVALID_ARGUMENT", "The view is already a template.");
        if (new FilteredElementCollector(document).OfClass(typeof(View)).Cast<View>().Any(v => string.Equals(v.Name, a.Name, StringComparison.OrdinalIgnoreCase)))
            throw new ToolException("INVALID_ARGUMENT", $"The name '{a.Name}' is already used by a view or template.");
        var template = view.CreateViewTemplate();
        template.Name = a.Name;
        return new { templateId = ToolUtil.L(template.Id), name = template.Name, viewType = template.ViewType.ToString(), fromView = view.Name };
    }
}

public sealed class DuplicateViewTemplateTool : WriteToolBase<DuplicateViewTemplateArguments>
{
    public override string Id => McpProtocol.DuplicateViewTemplateToolId;
    public override string Description => McpProtocol.DuplicateViewTemplateDescription;
    protected override string Summary => "View template duplicated.";

    protected override object Apply(Document document, DuplicateViewTemplateArguments a)
    {
        if (string.IsNullOrWhiteSpace(a.NewName)) throw new ToolException("INVALID_ARGUMENT", "newName is required.");
        var template = SheetOps.TemplateByIdOrName(document, a.TemplateId, a.TemplateName) ?? throw new ToolException("NOT_FOUND", "View template was not found.");
        if (new FilteredElementCollector(document).OfClass(typeof(View)).Cast<View>().Any(v => string.Equals(v.Name, a.NewName, StringComparison.OrdinalIgnoreCase)))
            throw new ToolException("INVALID_ARGUMENT", $"The name '{a.NewName}' is already used by a view or template.");
        var copy = document.GetElement(template.Duplicate(ViewDuplicateOption.Duplicate)) as View ?? throw new ToolException("OPERATION_FAILED", "Revit did not duplicate the template.");
        copy.Name = a.NewName;
        return new { templateId = ToolUtil.L(copy.Id), name = copy.Name, copiedFrom = template.Name };
    }
}

public sealed class DeleteViewTemplateTool : WriteToolBase<DeleteViewTemplateArguments>
{
    public override string Id => McpProtocol.DeleteViewTemplateToolId;
    public override string Description => McpProtocol.DeleteViewTemplateDescription;
    protected override string Summary => "View template deleted.";

    protected override object Apply(Document document, DeleteViewTemplateArguments a)
    {
        var template = SheetOps.TemplateByIdOrName(document, a.TemplateId, a.TemplateName) ?? throw new ToolException("NOT_FOUND", "View template was not found.");
        var usage = SheetOps.Usage(document, template.Id);
        if (usage > 0 && !a.Force) throw new ToolException("INVALID_ARGUMENT", $"{usage} view(s) use template '{template.Name}'. Set force to delete it anyway; those views keep their current settings.");
        var name = template.Name;
        document.Delete(template.Id);
        return new { deleted = name, viewsThatUsedIt = usage };
    }
}
