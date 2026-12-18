using Autodesk.Revit.DB;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Modularis.Revit.Mcp.Tools;

internal static class SheetSupport
{
    public static FamilySymbol? TitleBlock(Document document, long? id, string? name, bool allowNone)
    {
        if (allowNone && string.Equals(name, "none", StringComparison.OrdinalIgnoreCase)) return null;
        var all = new FilteredElementCollector(document).OfCategory(BuiltInCategory.OST_TitleBlocks).WhereElementIsElementType().Cast<FamilySymbol>().ToList();
        if (id.HasValue) return all.FirstOrDefault(s => ToolUtil.L(s.Id) == id.Value) ?? throw new ToolException("NOT_FOUND", "Title block type was not found.");
        if (!string.IsNullOrWhiteSpace(name))
            return all.FirstOrDefault(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase) || string.Equals(s.FamilyName + ": " + s.Name, name, StringComparison.OrdinalIgnoreCase))
                ?? throw new ToolException("NOT_FOUND", $"Title block '{name}' was not found. Available: {string.Join(", ", all.Select(s => s.FamilyName + ": " + s.Name).Take(15))}");
        return all.FirstOrDefault() ?? throw new ToolException("NOT_FOUND", "The project has no title block type. Load one first.");
    }

    public static ViewSheet Sheet(Document document, long id) =>
        document.GetElement(ToolUtil.Eid(id)) as ViewSheet ?? throw new ToolException("NOT_FOUND", $"Element {id} is not a sheet.");
}

public sealed class BatchCreateSheetsTool : WriteToolBase<BatchCreateSheetsArguments>
{
    public override string Id => McpProtocol.BatchCreateSheetsToolId;
    public override string Description => McpProtocol.BatchCreateSheetsDescription;
    protected override string Summary => "Sheets created.";
    protected override object Apply(Document document, BatchCreateSheetsArguments a)
    {
        if (a.Sheets == null || a.Sheets.Count == 0) throw new ToolException("INVALID_ARGUMENT", "sheets must not be empty.");
        if (a.Sheets.Count > 500) throw new ToolException("INVALID_ARGUMENT", "At most 500 sheets per call.");
        var numbers = new HashSet<string>(new FilteredElementCollector(document).OfClass(typeof(ViewSheet)).Cast<ViewSheet>().Select(s => s.SheetNumber), StringComparer.OrdinalIgnoreCase);
        var requested = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var spec in a.Sheets)
        {
            if (string.IsNullOrWhiteSpace(spec.Number)) throw new ToolException("INVALID_ARGUMENT", "Every sheet needs a number.");
            var number = spec.Number.Trim();
            if (numbers.Contains(number)) throw new ToolException("DUPLICATE", $"A sheet numbered '{number}' already exists.");
            if (!requested.Add(number)) throw new ToolException("DUPLICATE", $"The number '{number}' appears twice in the request.");
        }
        var titleBlock = SheetSupport.TitleBlock(document, a.TitleBlockTypeId, a.TitleBlockTypeName, true);
        if (titleBlock != null && !titleBlock.IsActive) titleBlock.Activate();
        var created = new List<object>();
        foreach (var spec in a.Sheets)
        {
            var sheet = ViewSheet.Create(document, titleBlock?.Id ?? ElementId.InvalidElementId);
            sheet.SheetNumber = spec.Number.Trim();
            if (!string.IsNullOrWhiteSpace(spec.Name)) sheet.Name = spec.Name.Trim();
            created.Add(new { sheetId = ToolUtil.L(sheet.Id), number = sheet.SheetNumber, name = sheet.Name });
        }
        return new { count = created.Count, titleBlock = titleBlock == null ? "none" : titleBlock.FamilyName + ": " + titleBlock.Name, sheets = created };
    }
}

public sealed class ChangeTitleBlockTool : WriteToolBase<ChangeTitleBlockArguments>
{
    public override string Id => McpProtocol.ChangeTitleBlockToolId;
    public override string Description => McpProtocol.ChangeTitleBlockDescription;
    protected override string Summary => "Title blocks changed.";
    protected override object Apply(Document document, ChangeTitleBlockArguments a)
    {
        if (a.SheetIds == null || a.SheetIds.Count == 0) throw new ToolException("INVALID_ARGUMENT", "sheetIds must not be empty.");
        var symbol = SheetSupport.TitleBlock(document, a.TitleBlockTypeId, a.TitleBlockTypeName, false)!;
        if (!symbol.IsActive) symbol.Activate();
        int changed = 0, added = 0;
        foreach (var id in a.SheetIds.Distinct())
        {
            var sheet = SheetSupport.Sheet(document, id);
            var blocks = new FilteredElementCollector(document, sheet.Id).OfCategory(BuiltInCategory.OST_TitleBlocks).WhereElementIsNotElementType().ToList();
            if (blocks.Count == 0)
            {
                if (a.AddIfMissing ?? true) { document.Create.NewFamilyInstance(XYZ.Zero, symbol, sheet); added++; }
                continue;
            }
            foreach (var block in blocks)
                if (block.GetTypeId() != symbol.Id) { block.ChangeTypeId(symbol.Id); changed++; }
        }
        return new { changed, added, titleBlock = symbol.FamilyName + ": " + symbol.Name };
    }
}

public sealed class AlignViewportsTool : WriteToolBase<AlignViewportsArguments>
{
    public override string Id => McpProtocol.AlignViewportsToolId;
    public override string Description => McpProtocol.AlignViewportsDescription;
    protected override string Summary => "Viewports aligned.";
    protected override object Apply(Document document, AlignViewportsArguments a)
    {
        if (a.ViewportIds == null || a.ViewportIds.Count < 2) throw new ToolException("INVALID_ARGUMENT", "Give at least two viewports.");
        var viewports = a.ViewportIds.Distinct().Select(id => document.GetElement(ToolUtil.Eid(id)) as Viewport ?? throw new ToolException("NOT_FOUND", $"Element {id} is not a viewport.")).ToList();
        if (viewports.Select(v => ToolUtil.L(v.SheetId)).Distinct().Count() != 1) throw new ToolException("INVALID_ARGUMENT", "All viewports must be on the same sheet.");
        var reference = a.ReferenceViewportId.HasValue
            ? viewports.FirstOrDefault(v => ToolUtil.L(v.Id) == a.ReferenceViewportId.Value) ?? throw new ToolException("INVALID_ARGUMENT", "The reference viewport must be in viewportIds.")
            : viewports[0];
        var mode = (a.Alignment ?? "left").Trim().ToLowerInvariant();
        var box = reference.GetBoxOutline();
        double Target() => mode switch
        {
            "left" => box.MinimumPoint.X, "right" => box.MaximumPoint.X, "hcenter" => (box.MinimumPoint.X + box.MaximumPoint.X) / 2,
            "top" => box.MaximumPoint.Y, "bottom" => box.MinimumPoint.Y, "vcenter" => (box.MinimumPoint.Y + box.MaximumPoint.Y) / 2,
            _ => throw new ToolException("INVALID_ARGUMENT", "alignment must be left, right, top, bottom, hcenter or vcenter.")
        };
        var target = Target();
        var moved = 0;
        foreach (var viewport in viewports)
        {
            if (viewport.Id == reference.Id) continue;
            var o = viewport.GetBoxOutline();
            var current = mode switch
            {
                "left" => o.MinimumPoint.X, "right" => o.MaximumPoint.X, "hcenter" => (o.MinimumPoint.X + o.MaximumPoint.X) / 2,
                "top" => o.MaximumPoint.Y, "bottom" => o.MinimumPoint.Y, _ => (o.MinimumPoint.Y + o.MaximumPoint.Y) / 2
            };
            var delta = target - current;
            var vertical = mode is "top" or "bottom" or "vcenter";
            var center = viewport.GetBoxCenter();
            viewport.SetBoxCenter(vertical ? new XYZ(center.X, center.Y + delta, center.Z) : new XYZ(center.X + delta, center.Y, center.Z));
            moved++;
        }
        return new { alignment = mode, moved, referenceViewportId = ToolUtil.L(reference.Id) };
    }
}

public sealed class PlaceScheduleOnSheetTool : WriteToolBase<PlaceScheduleOnSheetArguments>
{
    public override string Id => McpProtocol.PlaceScheduleOnSheetToolId;
    public override string Description => McpProtocol.PlaceScheduleOnSheetDescription;
    protected override string Summary => "Schedule placed on the sheet.";
    protected override object Apply(Document document, PlaceScheduleOnSheetArguments a)
    {
        var sheet = SheetSupport.Sheet(document, a.SheetId);
        var schedules = new FilteredElementCollector(document).OfClass(typeof(ViewSchedule)).Cast<ViewSchedule>()
            .Where(s => !s.IsTemplate && !s.IsTitleblockRevisionSchedule && !s.IsInternalKeynoteSchedule).ToList();
        ViewSchedule? schedule = a.ScheduleId.HasValue ? schedules.FirstOrDefault(s => ToolUtil.L(s.Id) == a.ScheduleId.Value)
            : schedules.FirstOrDefault(s => string.Equals(s.Name, a.ScheduleName, StringComparison.OrdinalIgnoreCase));
        if (schedule == null) throw new ToolException("NOT_FOUND", "Schedule was not found. Give scheduleId or scheduleName.");
        var instance = ScheduleSheetInstance.Create(document, sheet.Id, schedule.Id, new XYZ(ToolUtil.Mm(a.XMm), ToolUtil.Mm(a.YMm), 0));
        return new { scheduleInstanceId = ToolUtil.L(instance.Id), schedule = schedule.Name, sheet = sheet.SheetNumber };
    }
}

public sealed class RenameViewsTool : WriteToolBase<RenameViewsArguments>
{
    public override string Id => McpProtocol.RenameViewsToolId;
    public override string Description => McpProtocol.RenameViewsDescription;
    protected override string Summary => "Names updated.";
    protected override object Apply(Document document, RenameViewsArguments a)
    {
        var target = (a.Target ?? "views").Trim().ToLowerInvariant();
        if (target != "views" && target != "sheet_names" && target != "sheet_numbers") throw new ToolException("INVALID_ARGUMENT", "target must be views, sheet_names or sheet_numbers.");
        if (string.IsNullOrEmpty(a.Pattern) && string.IsNullOrEmpty(a.Prefix) && string.IsNullOrEmpty(a.Suffix)) throw new ToolException("INVALID_ARGUMENT", "Give pattern, prefix or suffix.");
        Regex? regex = null;
        if (!string.IsNullOrEmpty(a.Pattern))
        {
            try { regex = new Regex(a.Pattern, (a.IgnoreCase ?? true) ? RegexOptions.IgnoreCase : RegexOptions.None, TimeSpan.FromSeconds(2)); }
            catch (ArgumentException exception) { throw new ToolException("INVALID_ARGUMENT", "The pattern is not a valid regular expression: " + exception.Message); }
        }
        List<View> items;
        if (a.ElementIds != null && a.ElementIds.Count > 0)
            items = a.ElementIds.Distinct().Select(id => document.GetElement(ToolUtil.Eid(id)) as View ?? throw new ToolException("NOT_FOUND", $"Element {id} is not a view or sheet.")).ToList();
        else if (target == "views")
            items = new FilteredElementCollector(document).OfClass(typeof(View)).Cast<View>().Where(v => !v.IsTemplate && v.ViewType != ViewType.ProjectBrowser && v.ViewType != ViewType.SystemBrowser && !(v is ViewSheet)).ToList();
        else items = new FilteredElementCollector(document).OfClass(typeof(ViewSheet)).Cast<View>().ToList();
        if (items.Count > 5000) throw new ToolException("INVALID_ARGUMENT", "More than 5000 items. Narrow the selection.");

        var changes = new List<object>();
        var failed = new List<object>();
        foreach (var item in items)
        {
            var sheet = item as ViewSheet;
            if (target != "views" && sheet == null) { failed.Add(new { elementId = ToolUtil.L(item.Id), reason = "not a sheet" }); continue; }
            if (target == "views" && sheet != null) { failed.Add(new { elementId = ToolUtil.L(item.Id), reason = "a sheet, use sheet_names" }); continue; }
            var oldName = target == "sheet_numbers" ? sheet!.SheetNumber : item.Name;
            var text = oldName;
            try
            {
                if (regex != null) text = regex.Replace(text, a.Replacement ?? "");
                text = (a.Prefix ?? "") + text + (a.Suffix ?? "");
            }
            catch (RegexMatchTimeoutException) { failed.Add(new { elementId = ToolUtil.L(item.Id), reason = "the pattern took too long" }); continue; }
            if (text == oldName) continue;
            if (text.Trim().Length == 0) { failed.Add(new { elementId = ToolUtil.L(item.Id), reason = "the new name would be empty" }); continue; }
            try
            {
                if (target == "sheet_numbers") sheet!.SheetNumber = text; else item.Name = text;
                changes.Add(new { elementId = ToolUtil.L(item.Id), from = oldName, to = text });
            }
            catch (Exception exception) { failed.Add(new { elementId = ToolUtil.L(item.Id), reason = exception.Message.Split('\n')[0] }); }
        }
        if (changes.Count == 0 && failed.Count > 0) throw new ToolException("NOTHING_RENAMED", "No name could be changed. First reason: " + failed[0]);
        return new { renamed = changes.Count, failedCount = failed.Count, changes = changes.Take(300).ToList(), changesTruncated = changes.Count > 300, failed = failed.Take(50).ToList() };
    }
}
