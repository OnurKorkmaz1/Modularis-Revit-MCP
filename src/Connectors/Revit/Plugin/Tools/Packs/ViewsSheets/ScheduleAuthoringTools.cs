using Autodesk.Revit.DB;
using Modularis.Revit.Mcp.Contracts;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Modularis.Revit.Mcp.Tools;

internal static class ScheduleSupport
{
    public static ScheduleFieldId? FindField(Document document, ScheduleDefinition definition, string name)
    {
        foreach (var fieldId in definition.GetFieldOrder())
            if (string.Equals(definition.GetField(fieldId).GetName(), name, StringComparison.OrdinalIgnoreCase)) return fieldId;
        return null;
    }

    public static ScheduleFieldId AddField(Document document, ScheduleDefinition definition, string name, bool hidden)
    {
        var existing = FindField(document, definition, name);
        if (existing != null) return existing;
        var schedulable = definition.GetSchedulableFields().FirstOrDefault(f => string.Equals(f.GetName(document), name, StringComparison.OrdinalIgnoreCase));
        if (schedulable == null) throw new ToolException("FIELD_NOT_FOUND", $"The category has no schedulable field '{name}'.");
        var field = definition.AddField(schedulable);
        if (hidden) field.IsHidden = true;
        return field.FieldId;
    }

    public static void Configure(Document document, ViewSchedule schedule, IList<string>? add, IList<string>? remove,
        IList<ScheduleFilterArguments>? filters, IList<ScheduleSortArguments>? sort, IList<string>? totals, bool? itemize)
    {
        var definition = schedule.Definition;
        if (remove != null)
            foreach (var name in remove)
            {
                var id = FindField(document, definition, name) ?? throw new ToolException("FIELD_NOT_FOUND", $"The schedule has no field '{name}'.");
                definition.RemoveField(id);
            }
        if (add != null) foreach (var name in add) AddField(document, definition, name, false);
        if (itemize.HasValue) definition.IsItemized = itemize.Value;
        if (sort != null)
        {
            definition.ClearSortGroupFields();
            foreach (var s in sort)
            {
                var id = AddField(document, definition, s.Field, true);
                definition.AddSortGroupField(new ScheduleSortGroupField(id, s.Descending ? ScheduleSortOrder.Descending : ScheduleSortOrder.Ascending));
            }
        }
        if (filters != null)
        {
            definition.ClearFilters();
            foreach (var f in filters)
            {
                var id = AddField(document, definition, f.Field, true);
                definition.AddFilter(MakeFilter(id, f));
            }
        }
        if (totals != null)
        {
            foreach (var name in totals)
            {
                var id = FindField(document, definition, name) ?? throw new ToolException("FIELD_NOT_FOUND", $"The schedule has no field '{name}'.");
                definition.GetField(id).DisplayType = ScheduleFieldDisplayType.Totals;
            }
            if (totals.Count > 0) definition.ShowGrandTotal = true;
        }
    }

    private static ScheduleFilter MakeFilter(ScheduleFieldId id, ScheduleFilterArguments f)
    {
        var op = (f.Op ?? "equal").Trim().ToLowerInvariant();
        var type = op switch
        {
            "equal" => ScheduleFilterType.Equal,
            "notequal" => ScheduleFilterType.NotEqual,
            "contains" => ScheduleFilterType.Contains,
            "notcontains" => ScheduleFilterType.NotContains,
            "beginswith" => ScheduleFilterType.BeginsWith,
            "endswith" => ScheduleFilterType.EndsWith,
            "greater" => ScheduleFilterType.GreaterThan,
            "greaterorequal" => ScheduleFilterType.GreaterThanOrEqual,
            "less" => ScheduleFilterType.LessThan,
            "lessorequal" => ScheduleFilterType.LessThanOrEqual,
            "hasvalue" => ScheduleFilterType.HasValue,
            "hasnovalue" => ScheduleFilterType.HasNoValue,
            _ => throw new ToolException("INVALID_ARGUMENT", $"Unknown filter operator '{f.Op}'.")
        };
        if (type is ScheduleFilterType.HasValue or ScheduleFilterType.HasNoValue) return new ScheduleFilter(id, type);
        var value = f.Value ?? string.Empty;
        var numeric = type is ScheduleFilterType.GreaterThan or ScheduleFilterType.GreaterThanOrEqual or ScheduleFilterType.LessThan or ScheduleFilterType.LessThanOrEqual;
        if (numeric)
        {
            if (!double.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var number))
                throw new ToolException("INVALID_ARGUMENT", $"Filter value '{value}' is not a number.");
            return new ScheduleFilter(id, type, number);
        }
        return new ScheduleFilter(id, type, value);
    }

    public static object Describe(Document document, ViewSchedule schedule)
    {
        var definition = schedule.Definition;
        var fields = definition.GetFieldOrder().Select(id => definition.GetField(id)).Where(f => !f.IsHidden).Select(f => f.GetName()).ToList();
        var rows = 0;
        try { rows = schedule.GetTableData().GetSectionData(SectionType.Body).NumberOfRows; } catch { /* a schedule without a table is still valid */ }
        return new { scheduleId = ToolUtil.L(schedule.Id), name = schedule.Name, fields, bodyRows = rows };
    }
}

public sealed class CreateScheduleTool : WriteToolBase<CreateScheduleArguments>
{
    public override string Id => McpProtocol.CreateScheduleToolId;
    public override string Description => McpProtocol.CreateScheduleDescription;
    protected override string Summary => "Schedule created.";

    protected override object Apply(Document document, CreateScheduleArguments a)
    {
        if (a.Fields == null || a.Fields.Count == 0) throw new ToolException("INVALID_ARGUMENT", "fields must list at least one field.");
        var category = ToolUtil.Category(a.Category);
        var schedule = ViewSchedule.CreateSchedule(document, ElementIdCompat_Category(category));
        if (!string.IsNullOrWhiteSpace(a.Name)) schedule.Name = a.Name!;
        ScheduleSupport.Configure(document, schedule, a.Fields, null, a.Filters, a.SortBy, a.TotalFields, a.Itemize ?? true);
        return ScheduleSupport.Describe(document, schedule);
    }

    private static ElementId ElementIdCompat_Category(BuiltInCategory category) => Compatibility.ElementIdCompat.FromBuiltInCategory(category);
}

public sealed class ModifyScheduleTool : WriteToolBase<ModifyScheduleArguments>
{
    public override string Id => McpProtocol.ModifyScheduleToolId;
    public override string Description => McpProtocol.ModifyScheduleDescription;
    protected override string Summary => "Schedule modified.";

    protected override object Apply(Document document, ModifyScheduleArguments a)
    {
        var schedule = document.GetElement(ToolUtil.Eid(a.ScheduleId)) as ViewSchedule
            ?? throw new ToolException("ELEMENT_NOT_FOUND", $"Schedule {a.ScheduleId} was not found.");
        if (!string.IsNullOrWhiteSpace(a.Name)) schedule.Name = a.Name!;
        ScheduleSupport.Configure(document, schedule, a.AddFields, a.RemoveFields, a.Filters, a.SortBy, a.TotalFields, a.Itemize);
        return ScheduleSupport.Describe(document, schedule);
    }
}
