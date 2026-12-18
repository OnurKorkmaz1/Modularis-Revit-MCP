using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Modularis.Revit.Mcp.Tools;

public sealed class CheckNamingTool : DirectToolBase<CheckNamingArguments>
{
    public override string Id => McpProtocol.CheckNamingToolId;
    public override string Description => McpProtocol.CheckNamingDescription;

    private static IEnumerable<(long Id, string Name)> Names(Document document, NamingRuleArguments rule)
    {
        switch ((rule.Target ?? "").Trim().ToLowerInvariant())
        {
            case "view":
                return new FilteredElementCollector(document).OfClass(typeof(View)).Cast<View>().Where(v => !v.IsTemplate && !(v is ViewSheet) && v.ViewType != ViewType.ProjectBrowser && v.ViewType != ViewType.SystemBrowser && v.ViewType != ViewType.Internal)
                    .Select(v => (ToolUtil.L(v.Id), v.Name));
            case "view_template":
                return new FilteredElementCollector(document).OfClass(typeof(View)).Cast<View>().Where(v => v.IsTemplate).Select(v => (ToolUtil.L(v.Id), v.Name));
            case "sheet_number":
                return new FilteredElementCollector(document).OfClass(typeof(ViewSheet)).Cast<ViewSheet>().Select(s => (ToolUtil.L(s.Id), s.SheetNumber));
            case "sheet_name":
                return new FilteredElementCollector(document).OfClass(typeof(ViewSheet)).Cast<ViewSheet>().Select(s => (ToolUtil.L(s.Id), s.Name));
            case "level":
                return new FilteredElementCollector(document).OfClass(typeof(Level)).Select(l => (ToolUtil.L(l.Id), l.Name));
            case "grid":
                return new FilteredElementCollector(document).OfClass(typeof(Grid)).Select(g => (ToolUtil.L(g.Id), g.Name));
            case "workset":
                if (!document.IsWorkshared) throw new ToolException("NOT_WORKSHARED", "The model is not workshared.");
                return new FilteredWorksetCollector(document).OfKind(WorksetKind.UserWorkset).Select(w => ((long)w.Id.IntegerValue, w.Name));
            case "material":
                return new FilteredElementCollector(document).OfClass(typeof(Material)).Select(m => (ToolUtil.L(m.Id), m.Name));
            case "family":
            {
                var q = new FilteredElementCollector(document).OfClass(typeof(Family)).Cast<Family>();
                if (!string.IsNullOrWhiteSpace(rule.Category)) { var c = ToolUtil.Category(rule.Category); q = q.Where(f => f.FamilyCategory != null && ElementIdCompat.ToInt64(f.FamilyCategory.Id) == (long)c); }
                return q.Select(f => (ToolUtil.L(f.Id), f.Name));
            }
            case "type":
            {
                var q = new FilteredElementCollector(document).WhereElementIsElementType();
                if (!string.IsNullOrWhiteSpace(rule.Category)) q = q.OfCategory(ToolUtil.Category(rule.Category));
                return q.Select(t => (ToolUtil.L(t.Id), t.Name));
            }
            default:
                throw new ToolException("INVALID_ARGUMENT", "target must be view, view_template, sheet_number, sheet_name, level, grid, workset, material, family or type.");
        }
    }

    protected override object Run(UIApplication application, Document document, CheckNamingArguments a, out string summary)
    {
        if (a.Rules == null || a.Rules.Count == 0) throw new ToolException("INVALID_ARGUMENT", "rules must not be empty.");
        var limit = Math.Max(1, Math.Min(a.Limit, 1000));
        var results = new List<object>();
        var total = 0;
        foreach (var rule in a.Rules)
        {
            if (string.IsNullOrEmpty(rule.Pattern)) throw new ToolException("INVALID_ARGUMENT", "Every rule needs a pattern.");
            Regex regex;
            try { regex = new Regex("^(?:" + rule.Pattern + ")$", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(2)); }
            catch (ArgumentException exception) { throw new ToolException("INVALID_ARGUMENT", $"Invalid pattern '{rule.Pattern}': {exception.Message}"); }
            var checkedCount = 0;
            var violations = new List<object>();
            var count = 0;
            foreach (var (id, name) in Names(document, rule))
            {
                checkedCount++;
                bool ok;
                try { ok = regex.IsMatch(name ?? ""); } catch (RegexMatchTimeoutException) { ok = false; }
                if (ok) continue;
                count++;
                if (violations.Count < limit) violations.Add(new { elementId = id, name });
            }
            total += count;
            results.Add(new { target = rule.Target, pattern = rule.Pattern, category = rule.Category, checkedCount, violationCount = count, violations, truncated = count > violations.Count });
        }
        summary = total == 0 ? "All names follow the rules." : $"{total} naming violation(s).";
        return new { totalViolations = total, rules = results };
    }
}

public sealed class AuditViewsTool : DirectToolBase<AuditViewsArguments>
{
    public override string Id => McpProtocol.AuditViewsToolId;
    public override string Description => McpProtocol.AuditViewsDescription;
    protected override object Run(UIApplication application, Document document, AuditViewsArguments a, out string summary)
    {
        var limit = Math.Max(1, Math.Min(a.Limit, 1000));
        var onSheet = new HashSet<long>();
        var emptySheets = new List<object>();
        var sheets = new FilteredElementCollector(document).OfClass(typeof(ViewSheet)).Cast<ViewSheet>().ToList();
        foreach (var sheet in sheets)
        {
            var ids = sheet.GetAllPlacedViews();
            foreach (var id in ids) onSheet.Add(ToolUtil.L(id));
            var schedules = new FilteredElementCollector(document, sheet.Id).OfClass(typeof(ScheduleSheetInstance)).GetElementCount();
            if (ids.Count == 0 && schedules == 0 && !sheet.IsPlaceholder) emptySheets.Add(new { sheetId = ToolUtil.L(sheet.Id), number = sheet.SheetNumber, name = sheet.Name });
        }
        var views = new FilteredElementCollector(document).OfClass(typeof(View)).Cast<View>()
            .Where(v => !v.IsTemplate && !(v is ViewSheet) && v.ViewType != ViewType.ProjectBrowser && v.ViewType != ViewType.SystemBrowser && v.ViewType != ViewType.Internal && v.ViewType != ViewType.Undefined).ToList();
        if (!a.IncludeSchedules) views = views.Where(v => v.ViewType != ViewType.Schedule && v.ViewType != ViewType.Legend && v.ViewType != ViewType.PanelSchedule).ToList();
        var notOnSheet = views.Where(v => !onSheet.Contains(ToolUtil.L(v.Id)) && v.GetPrimaryViewId() == ElementId.InvalidElementId || (!onSheet.Contains(ToolUtil.L(v.Id)) && v.ViewType != ViewType.EngineeringPlan && false)).ToList();
        notOnSheet = views.Where(v => !onSheet.Contains(ToolUtil.L(v.Id))).ToList();
        var noTemplate = views.Where(v => v.ViewType != ViewType.Schedule && v.ViewType != ViewType.Legend && v.ViewType != ViewType.DrawingSheet && v.ViewTemplateId == ElementId.InvalidElementId && v.CanBePrinted).ToList();
        var dependent = views.Count(v => v.GetPrimaryViewId() != ElementId.InvalidElementId);
        object Row(View v) => new { viewId = ToolUtil.L(v.Id), name = v.Name, type = v.ViewType.ToString() };
        summary = $"{notOnSheet.Count} view(s) not on a sheet, {emptySheets.Count} empty sheet(s).";
        return new
        {
            totals = new { views = views.Count, sheets = sheets.Count, viewsOnSheets = views.Count - notOnSheet.Count, dependentViews = dependent },
            notOnSheet = new { count = notOnSheet.Count, items = notOnSheet.Take(limit).Select(Row).ToList() },
            withoutViewTemplate = new { count = noTemplate.Count, items = noTemplate.Take(limit).Select(Row).ToList() },
            emptySheets = new { count = emptySheets.Count, items = emptySheets.Take(limit).ToList() }
        };
    }
}

public sealed class AuditFamiliesTool : DirectToolBase<AuditFamiliesArguments>
{
    public override string Id => McpProtocol.AuditFamiliesToolId;
    public override string Description => McpProtocol.AuditFamiliesDescription;
    protected override object Run(UIApplication application, Document document, AuditFamiliesArguments a, out string summary)
    {
        var limit = Math.Max(1, Math.Min(a.Limit, 1000));
        var families = new FilteredElementCollector(document).OfClass(typeof(Family)).Cast<Family>().ToList();
        var used = new Dictionary<long, int>();
        foreach (var instance in new FilteredElementCollector(document).OfClass(typeof(FamilyInstance)).Cast<FamilyInstance>())
        {
            var symbol = instance.Symbol;
            if (symbol == null) continue;
            var key = ToolUtil.L(symbol.Family.Id);
            used[key] = used.TryGetValue(key, out var n) ? n + 1 : 1;
        }
        var inPlace = families.Where(f => f.IsInPlace).Select(f => new { familyId = ToolUtil.L(f.Id), name = f.Name, category = f.FamilyCategory?.Name, instances = used.TryGetValue(ToolUtil.L(f.Id), out var n) ? n : 0 }).ToList();
        var unused = families.Where(f => !f.IsInPlace && !used.ContainsKey(ToolUtil.L(f.Id)) && f.FamilyCategory != null && f.FamilyCategory.CategoryType == CategoryType.Model)
            .Select(f => new { familyId = ToolUtil.L(f.Id), name = f.Name, category = f.FamilyCategory?.Name }).OrderBy(x => x.category).ThenBy(x => x.name).ToList();
        summary = $"{inPlace.Count} in-place and {unused.Count} unused family/families.";
        return new
        {
            totals = new { families = families.Count, inPlace = inPlace.Count, unusedModelFamilies = unused.Count },
            inPlaceFamilies = new { count = inPlace.Count, items = inPlace.OrderByDescending(x => x.instances).Take(limit).ToList() },
            unusedFamilies = new { count = unused.Count, items = unused.Take(limit).ToList(), note = "Hosted and system families that other families nest are not counted as used." }
        };
    }
}

public sealed class AuditCadImportsTool : DirectToolBase<AuditCadImportsArguments>
{
    public override string Id => McpProtocol.AuditCadImportsToolId;
    public override string Description => McpProtocol.AuditCadImportsDescription;
    protected override object Run(UIApplication application, Document document, AuditCadImportsArguments a, out string summary)
    {
        var limit = Math.Max(1, Math.Min(a.Limit, 1000));
        var rows = new FilteredElementCollector(document).OfClass(typeof(ImportInstance)).Cast<ImportInstance>().Select(i =>
        {
            var type = document.GetElement(i.GetTypeId());
            var owner = i.OwnerViewId != ElementId.InvalidElementId ? document.GetElement(i.OwnerViewId)?.Name : null;
            return new { elementId = ToolUtil.L(i.Id), name = type?.Name ?? i.Name, isLinked = i.IsLinked, viewSpecific = i.ViewSpecific, ownerView = owner, pinned = i.Pinned };
        }).ToList();
        var imported = rows.Where(r => !r.isLinked).ToList();
        summary = $"{rows.Count} CAD file(s): {imported.Count} imported, {rows.Count - imported.Count} linked.";
        return new
        {
            total = rows.Count, imported = imported.Count, linked = rows.Count - imported.Count,
            viewSpecific = rows.Count(r => r.viewSpecific),
            note = imported.Count > 0 ? "Imported CAD files bloat the model. Prefer links, or remove them with remove_cad_links." : null,
            items = rows.OrderBy(r => r.isLinked).ThenBy(r => r.name).Take(limit).ToList(), truncated = rows.Count > limit
        };
    }
}

public sealed class GetModelFileReportTool : DirectToolBase<GetModelFileReportArguments>
{
    public override string Id => McpProtocol.GetModelFileReportToolId;
    public override string Description => McpProtocol.GetModelFileReportDescription;

    private static object FileInfoOf(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return new { path, exists = false };
        try { var f = new FileInfo(path); return new { path, exists = f.Exists, sizeMb = f.Exists ? Math.Round(f.Length / 1048576.0, 2) : (double?)null, modified = f.Exists ? f.LastWriteTime.ToString("yyyy-MM-dd HH:mm") : null }; }
        catch (Exception) { return new { path, exists = false }; }
    }

    protected override object Run(UIApplication application, Document document, GetModelFileReportArguments args, out string summary)
    {
        string? central = null;
        if (document.IsWorkshared)
        {
            try { central = ModelPathUtils.ConvertModelPathToUserVisiblePath(document.GetWorksharingCentralModelPath()); } catch (Exception) { }
        }
        var links = new FilteredElementCollector(document).OfClass(typeof(RevitLinkType)).Cast<RevitLinkType>().Select(t =>
        {
            string? path = null;
            try { var r = t.GetExternalFileReference(); if (r != null) path = ModelPathUtils.ConvertModelPathToUserVisiblePath(r.GetAbsolutePath()); } catch (Exception) { }
            return new { name = t.Name, loaded = RevitLinkType.IsLoaded(document, t.Id), file = FileInfoOf(path) };
        }).ToList();
        var warnings = document.GetWarnings().Count;
        var elements = new FilteredElementCollector(document).WhereElementIsNotElementType().GetElementCount();
        var inPlace = new FilteredElementCollector(document).OfClass(typeof(Family)).Cast<Family>().Count(f => f.IsInPlace);
        var cad = new FilteredElementCollector(document).OfClass(typeof(ImportInstance)).Cast<ImportInstance>().ToList();
        var views = new FilteredElementCollector(document).OfClass(typeof(View)).Cast<View>().Count(v => !v.IsTemplate);
        summary = $"{elements} elements, {warnings} warning(s).";
        return new
        {
            title = document.Title, revitVersion = document.Application.VersionNumber,
            file = FileInfoOf(document.PathName), isWorkshared = document.IsWorkshared, central = central == null ? null : FileInfoOf(central),
            counts = new
            {
                elements, warnings, inPlaceFamilies = inPlace, importedCad = cad.Count(c => !c.IsLinked), linkedCad = cad.Count(c => c.IsLinked), revitLinks = links.Count,
                views, viewTemplates = new FilteredElementCollector(document).OfClass(typeof(View)).Cast<View>().Count(v => v.IsTemplate),
                sheets = new FilteredElementCollector(document).OfClass(typeof(ViewSheet)).GetElementCount(),
                groupTypes = new FilteredElementCollector(document).OfClass(typeof(GroupType)).GetElementCount(),
                materials = new FilteredElementCollector(document).OfClass(typeof(Material)).GetElementCount()
            },
            links
        };
    }
}
