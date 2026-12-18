using Autodesk.Revit.DB;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Modularis.Revit.Mcp.Tools;

internal static class ParameterSupport
{
    /// <summary>Writes text into a parameter, converting by storage type. Returns null on success or an error text.</summary>
    public static string? TrySet(Parameter p, string text)
    {
        if (p.IsReadOnly) return "read-only";
        try
        {
            switch (p.StorageType)
            {
                case StorageType.String: return p.Set(text) ? null : "Revit refused the value";
                case StorageType.Integer:
                {
                    var t = text.Trim().ToLowerInvariant();
                    if (t == "yes" || t == "true" || t == "evet") return p.Set(1) ? null : "Revit refused the value";
                    if (t == "no" || t == "false" || t == "hayır" || t == "hayir") return p.Set(0) ? null : "Revit refused the value";
                    if (int.TryParse(t, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number)) return p.Set(number) ? null : "Revit refused the value";
                    return p.SetValueString(text) ? null : $"'{text}' is not a valid whole number";
                }
                case StorageType.Double:
                    return p.SetValueString(text) ? null : $"'{text}' is not a valid value for this parameter (it is read in the project display units)";
                case StorageType.ElementId:
                    if (long.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var id)) return p.Set(ToolUtil.Eid(id)) ? null : "Revit refused the element";
                    return "an element ID number is needed";
                default: return "unsupported parameter type";
            }
        }
        catch (Exception exception) { return exception.Message; }
    }

    public static Parameter? Find(Element element, string name, bool includeType, out bool onType)
    {
        onType = false;
        var p = element.LookupParameter(name);
        if (p != null) return p;
        if (!includeType) return null;
        if (element.Document.GetElement(element.GetTypeId()) is Element type)
        {
            var tp = type.LookupParameter(name);
            if (tp != null) { onType = true; return tp; }
        }
        return null;
    }

    public static List<List<string>> ParseCsv(string text)
    {
        var rows = new List<List<string>>();
        var firstLine = text.Split('\n').FirstOrDefault() ?? "";
        var delimiter = firstLine.Count(c => c == ';') > firstLine.Count(c => c == ',') ? ';' : ',';
        var row = new List<string>();
        var field = new StringBuilder();
        var quoted = false;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (quoted)
            {
                if (c == '"') { if (i + 1 < text.Length && text[i + 1] == '"') { field.Append('"'); i++; } else quoted = false; }
                else field.Append(c);
            }
            else if (c == '"') quoted = true;
            else if (c == delimiter) { row.Add(field.ToString()); field.Clear(); }
            else if (c == '\n' || c == '\r')
            {
                if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                row.Add(field.ToString()); field.Clear();
                if (row.Any(x => x.Length > 0)) rows.Add(row);
                row = new List<string>();
            }
            else field.Append(c);
        }
        row.Add(field.ToString());
        if (row.Any(x => x.Length > 0)) rows.Add(row);
        return rows;
    }
}

public sealed class ImportParameterDataTool : WriteToolBase<ImportParameterDataArguments>
{
    public override string Id => McpProtocol.ImportParameterDataToolId;
    public override string Description => McpProtocol.ImportParameterDataDescription;
    protected override string Summary => "Parameter data imported.";

    protected override object Apply(Document document, ImportParameterDataArguments a)
    {
        var rows = new List<Dictionary<string, string>>();
        if (!string.IsNullOrWhiteSpace(a.CsvPath))
        {
            var full = Path.GetFullPath(a.CsvPath!.Trim());
            if (!File.Exists(full)) throw new ToolException("FILE_NOT_FOUND", $"File not found: {full}");
            var table = ParameterSupport.ParseCsv(File.ReadAllText(full, Encoding.UTF8));
            if (table.Count < 2) throw new ToolException("INVALID_ARGUMENT", "The CSV needs a header row and at least one data row.");
            var header = table[0].Select(h => h.Trim().TrimStart('﻿')).ToList();
            foreach (var line in table.Skip(1))
            {
                var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                for (var i = 0; i < header.Count && i < line.Count; i++) if (header[i].Length > 0) map[header[i]] = line[i];
                rows.Add(map);
            }
        }
        else if (a.Rows != null && a.Rows.Count > 0)
            rows = a.Rows.Select(r => new Dictionary<string, string>(r, StringComparer.OrdinalIgnoreCase)).ToList();
        else throw new ToolException("INVALID_ARGUMENT", "Give csvPath or rows.");
        if (rows.Count > 10000) throw new ToolException("INVALID_ARGUMENT", "At most 10000 rows per call.");

        var kind = (a.KeyKind ?? "elementId").Trim().ToLowerInvariant();
        if (kind != "elementid" && kind != "uniqueid" && kind != "parameter") throw new ToolException("INVALID_ARGUMENT", "keyKind must be elementId, uniqueId or parameter.");
        if (kind == "parameter" && string.IsNullOrWhiteSpace(a.KeyParameter)) throw new ToolException("INVALID_ARGUMENT", "keyParameter is required when keyKind is parameter.");
        if (string.IsNullOrWhiteSpace(a.KeyColumn) || !rows[0].ContainsKey(a.KeyColumn)) throw new ToolException("INVALID_ARGUMENT", $"The key column '{a.KeyColumn}' was not found. Columns: {string.Join(", ", rows[0].Keys)}");
        var columns = (a.Columns != null && a.Columns.Count > 0 ? a.Columns : rows[0].Keys.Where(k => !string.Equals(k, a.KeyColumn, StringComparison.OrdinalIgnoreCase)).ToList());
        var skipEmpty = a.SkipEmpty ?? true;

        Dictionary<string, List<Element>>? byParameter = null;
        if (kind == "parameter")
        {
            byParameter = new Dictionary<string, List<Element>>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in new FilteredElementCollector(document).WhereElementIsNotElementType())
            {
                var key = e.LookupParameter(a.KeyParameter!)?.AsString();
                if (string.IsNullOrEmpty(key)) continue;
                if (!byParameter.TryGetValue(key!, out var list)) byParameter[key!] = list = new List<Element>();
                list.Add(e);
            }
        }

        var updated = new HashSet<long>();
        var written = 0;
        var errors = new List<string>();
        void Error(string message) { if (errors.Count < 50) errors.Add(message); }
        var rowNumber = 1;
        foreach (var row in rows)
        {
            rowNumber++;
            var key = row[a.KeyColumn].Trim();
            if (key.Length == 0) { Error($"Row {rowNumber}: the key is empty."); continue; }
            List<Element> targets = new();
            if (kind == "elementid")
            {
                if (long.TryParse(key, NumberStyles.Integer, CultureInfo.InvariantCulture, out var id) && document.GetElement(ToolUtil.Eid(id)) is Element found) targets.Add(found);
            }
            else if (kind == "uniqueid") { if (document.GetElement(key) is Element found) targets.Add(found); }
            else if (byParameter!.TryGetValue(key, out var list)) targets = list;
            if (targets.Count == 0) { Error($"Row {rowNumber}: no element for key '{key}'."); continue; }
            foreach (var element in targets)
            {
                foreach (var column in columns)
                {
                    if (!row.TryGetValue(column, out var value)) { Error($"Row {rowNumber}: column '{column}' is missing."); continue; }
                    if (skipEmpty && string.IsNullOrWhiteSpace(value)) continue;
                    var p = ParameterSupport.Find(element, column, a.IncludeTypeParameters, out _);
                    if (p == null) { Error($"Row {rowNumber}: element {ToolUtil.L(element.Id)} has no parameter '{column}'."); continue; }
                    var error = ParameterSupport.TrySet(p, value);
                    if (error != null) { Error($"Row {rowNumber}: '{column}' on {ToolUtil.L(element.Id)}: {error}."); continue; }
                    written++;
                    updated.Add(ToolUtil.L(element.Id));
                }
            }
        }
        if (written == 0) throw new ToolException("NOTHING_WRITTEN", "No value was written. " + string.Join(" ", errors.Take(5)));
        return new { rows = rows.Count, elementsUpdated = updated.Count, valuesWritten = written, errorCount = errors.Count, errors };
    }
}

public sealed class CopyParameterValuesTool : WriteToolBase<CopyParameterValuesArguments>
{
    public override string Id => McpProtocol.CopyParameterValuesToolId;
    public override string Description => McpProtocol.CopyParameterValuesDescription;
    protected override string Summary => "Parameter values copied.";
    protected override object Apply(Document document, CopyParameterValuesArguments a)
    {
        if (string.IsNullOrWhiteSpace(a.SourceParameter) || string.IsNullOrWhiteSpace(a.TargetParameter)) throw new ToolException("INVALID_ARGUMENT", "sourceParameter and targetParameter are required.");
        List<Element> elements;
        if (a.ElementIds != null && a.ElementIds.Count > 0) elements = ToolUtil.Elements(document, a.ElementIds, 20000);
        else
        {
            var category = ToolUtil.Category(a.Category);
            elements = new FilteredElementCollector(document).OfCategory(category).WhereElementIsNotElementType().ToList();
            if (elements.Count == 0) throw new ToolException("NOT_FOUND", "No elements in that category.");
            if (elements.Count > 20000) throw new ToolException("INVALID_ARGUMENT", "More than 20000 elements. Narrow the selection.");
        }
        var overwrite = a.Overwrite ?? true;
        int copied = 0, skipped = 0;
        var errors = new List<string>();
        foreach (var element in elements)
        {
            var source = element.LookupParameter(a.SourceParameter);
            var target = element.LookupParameter(a.TargetParameter);
            if (source == null || target == null) { skipped++; continue; }
            if (!source.HasValue) { skipped++; continue; }
            if (!overwrite && target.HasValue && (target.StorageType != StorageType.String || !string.IsNullOrEmpty(target.AsString()))) { skipped++; continue; }
            if (target.IsReadOnly) { skipped++; if (errors.Count < 20) errors.Add($"{ToolUtil.L(element.Id)}: target is read-only"); continue; }
            var ok = false;
            if (source.StorageType == target.StorageType)
            {
                switch (source.StorageType)
                {
                    case StorageType.String: ok = target.Set(source.AsString() ?? ""); break;
                    case StorageType.Integer: ok = target.Set(source.AsInteger()); break;
                    case StorageType.ElementId: ok = target.Set(source.AsElementId()); break;
                    case StorageType.Double:
                        if (source.Definition.GetDataType() == target.Definition.GetDataType()) ok = target.Set(source.AsDouble());
                        else if (errors.Count < 20) errors.Add($"{ToolUtil.L(element.Id)}: the two number parameters have different unit types");
                        break;
                }
            }
            else if (target.StorageType == StorageType.String) ok = target.Set(source.AsValueString() ?? source.AsString() ?? "");
            else if (errors.Count < 20) errors.Add($"{ToolUtil.L(element.Id)}: '{a.SourceParameter}' and '{a.TargetParameter}' have incompatible types");
            if (ok) copied++; else skipped++;
        }
        if (copied == 0) throw new ToolException("NOTHING_COPIED", "No value was copied. " + string.Join(" ", errors.Take(3)));
        return new { copied, skipped, errors };
    }
}

public sealed class SetGlobalParameterTool : WriteToolBase<SetGlobalParameterArguments>
{
    public override string Id => McpProtocol.SetGlobalParameterToolId;
    public override string Description => McpProtocol.SetGlobalParameterDescription;
    protected override string Summary => "Global parameter saved.";

    private static ForgeTypeId Spec(string kind) => kind switch
    {
        "length" => SpecTypeId.Length, "angle" => SpecTypeId.Angle, "number" => SpecTypeId.Number,
        "integer" => SpecTypeId.Int.Integer, "text" => SpecTypeId.String.Text, "yesno" => SpecTypeId.Boolean.YesNo,
        _ => throw new ToolException("INVALID_ARGUMENT", "kind must be length, angle, number, integer, text or yesno.")
    };

    protected override object Apply(Document document, SetGlobalParameterArguments a)
    {
        if (string.IsNullOrWhiteSpace(a.Name)) throw new ToolException("INVALID_ARGUMENT", "name is required.");
        if (!GlobalParametersManager.AreGlobalParametersAllowed(document)) throw new ToolException("NOT_SUPPORTED", "Global parameters are not allowed in this document.");
        var name = a.Name.Trim();
        var id = GlobalParametersManager.FindByName(document, name);
        GlobalParameter parameter;
        var created = false;
        if (id == ElementId.InvalidElementId)
        {
            if (string.IsNullOrWhiteSpace(a.Kind)) throw new ToolException("INVALID_ARGUMENT", "The parameter does not exist. Give kind to create it.");
            parameter = GlobalParameter.Create(document, name, Spec(a.Kind!.Trim().ToLowerInvariant()));
            created = true;
        }
        else parameter = (GlobalParameter)document.GetElement(id);

        var spec = parameter.GetDefinition().GetDataType();
        if (a.Value != null)
        {
            var text = a.Value.Trim();
            var inv = CultureInfo.InvariantCulture;
            ParameterValue value;
            if (spec == SpecTypeId.String.Text) value = new StringParameterValue(a.Value);
            else if (spec == SpecTypeId.Boolean.YesNo)
            {
                var t = text.ToLowerInvariant();
                if (t is "yes" or "true" or "1") value = new IntegerParameterValue(1);
                else if (t is "no" or "false" or "0") value = new IntegerParameterValue(0);
                else throw new ToolException("INVALID_ARGUMENT", "A yes/no value must be yes or no.");
            }
            else if (spec == SpecTypeId.Int.Integer)
            {
                if (!int.TryParse(text, NumberStyles.Integer, inv, out var n)) throw new ToolException("INVALID_ARGUMENT", "The value must be a whole number.");
                value = new IntegerParameterValue(n);
            }
            else
            {
                if (!double.TryParse(text, NumberStyles.Float, inv, out var d)) throw new ToolException("INVALID_ARGUMENT", "The value must be a number (use a dot as the decimal separator).");
                if (spec == SpecTypeId.Length) d = ToolUtil.Mm(d);
                else if (spec == SpecTypeId.Angle) d = d * Math.PI / 180.0;
                value = new DoubleParameterValue(d);
            }
            parameter.SetValue(value);
        }
        else if (created) throw new ToolException("INVALID_ARGUMENT", "Give a value for the new parameter.");
        return new { globalParameterId = ToolUtil.L(parameter.Id), name, created };
    }
}

public sealed class BindParameterToCategoriesTool : WriteToolBase<BindParameterToCategoriesArguments>
{
    public override string Id => McpProtocol.BindParameterToCategoriesToolId;
    public override string Description => McpProtocol.BindParameterToCategoriesDescription;
    protected override string Summary => "Parameter binding extended.";
    protected override object Apply(Document document, BindParameterToCategoriesArguments a)
    {
        if (string.IsNullOrWhiteSpace(a.ParameterName)) throw new ToolException("INVALID_ARGUMENT", "parameterName is required.");
        if (a.Categories == null || a.Categories.Count == 0) throw new ToolException("INVALID_ARGUMENT", "categories must not be empty.");
        var map = document.ParameterBindings;
        var iterator = map.ForwardIterator();
        Definition? definition = null;
        ElementBinding? binding = null;
        while (iterator.MoveNext())
        {
            if (string.Equals(iterator.Key.Name, a.ParameterName.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                definition = iterator.Key;
                binding = iterator.Current as ElementBinding;
                break;
            }
        }
        if (definition == null || binding == null) throw new ToolException("NOT_FOUND", $"'{a.ParameterName}' is not a bound project parameter. Create it first with create_shared_parameter.");

        var categories = document.Application.Create.NewCategorySet();
        foreach (Category existing in binding.Categories) categories.Insert(existing);
        var added = new List<string>();
        foreach (var name in a.Categories)
        {
            var builtIn = ToolUtil.Category(name);
            var category = Category.GetCategory(document, builtIn) ?? throw new ToolException("NOT_FOUND", $"Category '{name}' is not available in this project.");
            if (!category.AllowsBoundParameters) throw new ToolException("INVALID_ARGUMENT", $"Category '{category.Name}' does not accept project parameters.");
            if (categories.Contains(category)) continue;
            categories.Insert(category);
            added.Add(category.Name);
        }
        if (added.Count == 0) return new { parameter = definition.Name, added, message = "All categories were already bound." };
        ElementBinding replacement = binding is InstanceBinding ? document.Application.Create.NewInstanceBinding(categories) : document.Application.Create.NewTypeBinding(categories);
        if (!map.ReInsert(definition, replacement)) throw new ToolException("OPERATION_FAILED", "Revit could not update the binding.");
        return new { parameter = definition.Name, kind = binding is InstanceBinding ? "instance" : "type", added };
    }
}
