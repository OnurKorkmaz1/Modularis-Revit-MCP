using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

internal static class TableSupport
{
    public static string CsvCell(string? value)
    {
        value ??= "";
        return value.IndexOfAny(new[] { ',', '"', '\n', '\r', ';' }) >= 0 ? "\"" + value.Replace("\"", "\"\"") + "\"" : value;
    }

    public static object Write(string folder, string baseName, string? format, IList<string> headers, IList<IList<string>> rows)
    {
        var json = string.Equals(format, "json", StringComparison.OrdinalIgnoreCase);
        if (!json && !string.IsNullOrWhiteSpace(format) && !string.Equals(format, "csv", StringComparison.OrdinalIgnoreCase)) throw new ToolException("INVALID_ARGUMENT", "format must be csv or json.");
        var path = Path.Combine(folder, baseName + (json ? ".json" : ".csv"));
        if (json)
        {
            var objects = rows.Select(r => headers.Select((h, i) => (h, v: i < r.Count ? r[i] : "")).ToDictionary(t => t.h, t => t.v)).ToList();
            File.WriteAllText(path, JsonSerializer.Serialize(objects, new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
        }
        else
        {
            var text = new StringBuilder();
            text.Append('﻿').AppendLine(string.Join(",", headers.Select(CsvCell)));
            foreach (var r in rows) text.AppendLine(string.Join(",", r.Select(CsvCell)));
            File.WriteAllText(path, text.ToString(), new UTF8Encoding(false));
        }
        return new { path, rowCount = rows.Count, columnCount = headers.Count, format = json ? "json" : "csv" };
    }
}

internal static class FormatExport
{
    public static ViewSet ViewSet(Document document, IEnumerable<ElementId> ids)
    {
        var set = new ViewSet();
        foreach (var id in ids) if (document.GetElement(id) is View view) set.Insert(view);
        return set;
    }

    public static object Done(string folder, string name, string extension, string label, out string summary)
    {
        summary = label + " exported.";
        var path = Path.Combine(folder, name + extension);
        return new { folder, fileName = name, path, exists = File.Exists(path), sizeBytes = File.Exists(path) ? new FileInfo(path).Length : 0 };
    }
}

public sealed class ExportDgnTool : ExportToolBase<ExportDgnArguments>
{
    public override string Id => McpProtocol.ExportDgnToolId;
    public override string Description => McpProtocol.ExportDgnDescription;
    protected override object Run(UIApplication application, Document document, ExportDgnArguments a, out string summary)
    {
        var folder = ExportSupport.Folder(a.Folder);
        var name = ExportSupport.FileName(a.FileName, "export");
        if (!document.Export(folder, name, ExportSupport.Views(application, document, a.ViewIds), new DGNExportOptions())) throw new ToolException("EXPORT_FAILED", "Revit reported that the DGN export failed.");
        return FormatExport.Done(folder, name, ".dgn", "DGN", out summary);
    }
}

public sealed class ExportDwfTool : ExportToolBase<ExportDwfArguments>
{
    public override string Id => McpProtocol.ExportDwfToolId;
    public override string Description => McpProtocol.ExportDwfDescription;
    protected override object Run(UIApplication application, Document document, ExportDwfArguments a, out string summary)
    {
        var folder = ExportSupport.Folder(a.Folder);
        var name = ExportSupport.FileName(a.FileName, "export");
        if (!document.Export(folder, name, FormatExport.ViewSet(document, ExportSupport.Views(application, document, a.ViewIds)), new DWFExportOptions())) throw new ToolException("EXPORT_FAILED", "Revit reported that the DWF export failed.");
        return FormatExport.Done(folder, name, ".dwf", "DWF", out summary);
    }
}

public sealed class ExportFbxTool : ExportToolBase<ExportFbxArguments>
{
    public override string Id => McpProtocol.ExportFbxToolId;
    public override string Description => McpProtocol.ExportFbxDescription;
    protected override object Run(UIApplication application, Document document, ExportFbxArguments a, out string summary)
    {
        var folder = ExportSupport.Folder(a.Folder);
        var name = ExportSupport.FileName(a.FileName, "export");
        var views = ExportSupport.Views(application, document, a.ViewIds);
        if (views.Any(v => document.GetElement(v) is not View3D)) throw new ToolException("INVALID_ARGUMENT", "FBX export needs 3D views. Give the ids of 3D views.");
        if (!document.Export(folder, name, FormatExport.ViewSet(document, views), new FBXExportOptions())) throw new ToolException("EXPORT_FAILED", "Revit reported that the FBX export failed.");
        return FormatExport.Done(folder, name, ".fbx", "FBX", out summary);
    }
}

public sealed class ExportGbxmlTool : ExportToolBase<ExportGbxmlArguments>
{
    public override string Id => McpProtocol.ExportGbxmlToolId;
    public override string Description => McpProtocol.ExportGbxmlDescription;
    protected override object Run(UIApplication application, Document document, ExportGbxmlArguments a, out string summary)
    {
        var folder = ExportSupport.Folder(a.Folder);
        var name = ExportSupport.FileName(a.FileName, "energy-model");
        bool ok;
        try { ok = document.Export(folder, name, new GBXMLExportOptions()); }
        catch (Exception exception) { throw new ToolException("EXPORT_FAILED", "gbXML export failed. The project needs rooms or spaces and energy settings. " + exception.Message); }
        if (!ok) throw new ToolException("EXPORT_FAILED", "Revit reported that the gbXML export failed. The project needs rooms or spaces and energy settings.");
        return FormatExport.Done(folder, name, ".xml", "gbXML", out summary);
    }
}

public sealed class ExportRoomDataTool : ExportToolBase<ExportRoomDataArguments>
{
    public override string Id => McpProtocol.ExportRoomDataToolId;
    public override string Description => McpProtocol.ExportRoomDataDescription;
    protected override object Run(UIApplication application, Document document, ExportRoomDataArguments a, out string summary)
    {
        var folder = ExportSupport.Folder(a.Folder);
        var rooms = new FilteredElementCollector(document).OfCategory(BuiltInCategory.OST_Rooms).WhereElementIsNotElementType().OfType<Autodesk.Revit.DB.Architecture.Room>()
            .Where(r => r.Location != null && r.Area > 0).ToList();
        if (!string.IsNullOrWhiteSpace(a.LevelName))
        {
            var level = ToolUtil.ResolveLevel(document, null, a.LevelName);
            rooms = rooms.Where(r => r.LevelId == level.Id).ToList();
        }
        rooms = rooms.OrderBy(r => (document.GetElement(r.LevelId) as Level)?.Elevation ?? 0).ThenBy(r => SheetOps.Natural(r.Number)).ToList();
        var extra = a.ExtraParameters ?? new List<string>();
        var headers = new List<string> { "Id", "Number", "Name", "Level", "AreaM2", "PerimeterM", "VolumeM3", "Department", "Occupancy", "FloorFinish", "WallFinish", "CeilingFinish", "BaseFinish", "Comments" };
        headers.AddRange(extra);
        string P(Element e, BuiltInParameter p) => e.get_Parameter(p) is Parameter x ? SheetOps.Text(x) : "";
        var rows = new List<IList<string>>();
        foreach (var r in rooms)
        {
            var row = new List<string>
            {
                ToolUtil.L(r.Id).ToString(), r.Number, r.Name, (document.GetElement(r.LevelId) as Level)?.Name ?? "",
                Math.Round(r.Area * ArchSupport.SqFtToM2, 3).ToString(System.Globalization.CultureInfo.InvariantCulture),
                Math.Round(UnitCompat.FromInternalLengthToMillimeters(r.Perimeter) / 1000.0, 3).ToString(System.Globalization.CultureInfo.InvariantCulture),
                Math.Round(r.Volume * 0.028316846592, 3).ToString(System.Globalization.CultureInfo.InvariantCulture),
                P(r, BuiltInParameter.ROOM_DEPARTMENT), P(r, BuiltInParameter.ROOM_OCCUPANCY),
                P(r, BuiltInParameter.ROOM_FINISH_FLOOR), P(r, BuiltInParameter.ROOM_FINISH_WALL), P(r, BuiltInParameter.ROOM_FINISH_CEILING), P(r, BuiltInParameter.ROOM_FINISH_BASE),
                P(r, BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS)
            };
            foreach (var name in extra) row.Add(r.LookupParameter(name) is Parameter x ? SheetOps.Text(x) : "");
            rows.Add(row);
        }
        summary = $"{rows.Count} rooms exported.";
        return TableSupport.Write(folder, ExportSupport.FileName(a.FileName, "rooms"), a.Format, headers, rows);
    }
}

public sealed class ExportElementsDataTool : ExportToolBase<ExportElementsDataArguments>
{
    public override string Id => McpProtocol.ExportElementsDataToolId;
    public override string Description => McpProtocol.ExportElementsDataDescription;
    protected override object Run(UIApplication application, Document document, ExportElementsDataArguments a, out string summary)
    {
        var folder = ExportSupport.Folder(a.Folder);
        var category = ToolUtil.Category(a.Category);
        var elements = new FilteredElementCollector(document).OfCategory(category).WhereElementIsNotElementType().ToList();
        if (!string.IsNullOrWhiteSpace(a.LevelName))
        {
            var level = ToolUtil.ResolveLevel(document, null, a.LevelName);
            elements = elements.Where(e => e.LevelId == level.Id).ToList();
        }
        var max = Math.Max(1, a.MaxRows);
        var truncated = elements.Count > max;
        elements = elements.Take(max).ToList();
        var names = a.Parameters != null && a.Parameters.Count > 0 ? a.Parameters : new List<string> { "Family", "Type", "Level", "Mark", "Comments" };
        var headers = new List<string> { "Id", "Category" };
        headers.AddRange(names);
        var rows = new List<IList<string>>();
        foreach (var e in elements)
        {
            var type = document.GetElement(e.GetTypeId()) as ElementType;
            var row = new List<string> { ToolUtil.L(e.Id).ToString(), e.Category?.Name ?? "" };
            foreach (var name in names)
            {
                string value;
                if (string.Equals(name, "Family", StringComparison.OrdinalIgnoreCase) && type != null) value = type.FamilyName;
                else if (string.Equals(name, "Type", StringComparison.OrdinalIgnoreCase) && type != null) value = type.Name;
                else if (string.Equals(name, "Level", StringComparison.OrdinalIgnoreCase)) value = (document.GetElement(e.LevelId) as Level)?.Name ?? "";
                else
                {
                    var p = ParameterSupport.Find(e, name, true, out _);
                    value = p == null ? "" : SheetOps.Text(p);
                }
                row.Add(value);
            }
            rows.Add(row);
        }
        summary = $"{rows.Count} elements exported.";
        var written = TableSupport.Write(folder, ExportSupport.FileName(a.FileName, category.ToString().Replace("OST_", "").ToLowerInvariant()), a.Format, headers, rows);
        return new { written, truncated };
    }
}

public sealed class CreateViewSheetSetTool : WriteToolBase<CreateViewSheetSetArguments>
{
    public override string Id => McpProtocol.CreateViewSheetSetToolId;
    public override string Description => McpProtocol.CreateViewSheetSetDescription;
    protected override string Summary => "View/sheet set created.";

    protected override object Apply(Document document, CreateViewSheetSetArguments a)
    {
        if (string.IsNullOrWhiteSpace(a.Name)) throw new ToolException("INVALID_ARGUMENT", "name is required.");
        if (a.ViewIds == null || a.ViewIds.Count == 0) throw new ToolException("INVALID_ARGUMENT", "viewIds must not be empty.");
        var views = new ViewSet();
        foreach (var id in a.ViewIds.Distinct())
        {
            var view = document.GetElement(ToolUtil.Eid(id)) as View ?? throw new ToolException("NOT_FOUND", $"View or sheet {id} was not found.");
            if (!view.CanBePrinted) throw new ToolException("INVALID_ARGUMENT", $"'{view.Name}' cannot be printed.");
            views.Insert(view);
        }
        var manager = document.PrintManager;
        manager.PrintRange = PrintRange.Select;
        var setting = manager.ViewSheetSetting;
        var existing = new FilteredElementCollector(document).OfClass(typeof(ViewSheetSet)).Cast<ViewSheetSet>().FirstOrDefault(s => string.Equals(s.Name, a.Name, StringComparison.OrdinalIgnoreCase));
        if (existing != null)
        {
            if (!a.Overwrite) throw new ToolException("INVALID_ARGUMENT", $"A view/sheet set named '{a.Name}' exists. Set overwrite to replace it.");
            setting.CurrentViewSheetSet = existing;
            setting.Delete();
        }
        setting.CurrentViewSheetSet.Views = views;
        setting.SaveAs(a.Name);
        return new { name = a.Name, viewCount = a.ViewIds.Distinct().Count(), replaced = existing != null };
    }
}

public sealed class GetPrintSettingsTool : DirectToolBase<GetPrintSettingsArguments>
{
    public override string Id => McpProtocol.GetPrintSettingsToolId;
    public override string Description => McpProtocol.GetPrintSettingsDescription;

    protected override object Run(UIApplication application, Document document, GetPrintSettingsArguments a, out string summary)
    {
        var manager = document.PrintManager;
        string? printer = null; string? range = null; bool? combined = null;
        try { printer = manager.PrinterName; } catch { }
        try { range = manager.PrintRange.ToString(); } catch { }
        try { combined = manager.CombinedFile; } catch { }
        var setups = new FilteredElementCollector(document).OfClass(typeof(PrintSetting)).Cast<PrintSetting>().Select(p =>
        {
            string? paper = null, orientation = null, zoom = null;
            try { var pp = p.PrintParameters; paper = pp.PaperSize?.Name; orientation = pp.PageOrientation.ToString(); zoom = pp.ZoomType == ZoomType.Zoom ? pp.Zoom + " %" : pp.ZoomType.ToString(); } catch { }
            return new { id = ToolUtil.L(p.Id), name = p.Name, paperSize = paper, orientation, zoom };
        }).OrderBy(p => p.name, StringComparer.OrdinalIgnoreCase).ToList();
        var sets = new FilteredElementCollector(document).OfClass(typeof(ViewSheetSet)).Cast<ViewSheetSet>()
            .Select(s => new { id = ToolUtil.L(s.Id), name = s.Name, viewCount = s.Views.Size }).OrderBy(s => s.name, StringComparer.OrdinalIgnoreCase).ToList();
        summary = $"{setups.Count} print settings, {sets.Count} view/sheet sets.";
        return new { printer, printRange = range, combinedFile = combined, printSettings = setups, viewSheetSets = sets };
    }
}
