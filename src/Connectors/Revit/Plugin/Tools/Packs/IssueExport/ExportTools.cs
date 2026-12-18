using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

internal static class ExportSupport
{
    public static string Folder(string? folder)
    {
        if (string.IsNullOrWhiteSpace(folder) || !Path.IsPathRooted(folder)) throw new ToolException("INVALID_ARGUMENT", "folder must be an absolute path.");
        var full = Path.GetFullPath(folder);
        Directory.CreateDirectory(full);
        return full;
    }

    public static string FileName(string? name, string fallback)
    {
        var text = string.IsNullOrWhiteSpace(name) ? fallback : name!;
        foreach (var c in Path.GetInvalidFileNameChars()) text = text.Replace(c, '_');
        return text;
    }

    public static IList<ElementId> Views(UIApplication application, Document document, List<long>? ids)
    {
        if (ids != null && ids.Count > 0) return ids.Select(ToolUtil.Eid).ToList();
        return new List<ElementId> { application.ActiveUIDocument.ActiveView.Id };
    }
}

public abstract class ExportToolBase<TArgs> : IMcpRevitTool where TArgs : new()
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public abstract string Id { get; }
    public abstract string Description { get; }
    protected abstract object Run(UIApplication application, Document document, TArgs args, out string summary);

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = RevitInspectionTools.GetDocument(application, Id);
        if (document == null) return RevitInspectionTools.NoDocument(Id);
        try
        {
            var args = JsonSerializer.Deserialize<TArgs>(request.ArgumentsJson, JsonOptions) ?? new TArgs();
            var data = Run(application, document, args, out var summary);
            return RevitInspectionTools.Success(Id, summary, data);
        }
        catch (ToolException exception) { return BridgeResponse.Failure(Id, exception.Code, exception.Message); }
        catch (Exception exception) { return BridgeResponse.Failure(Id, "EXPORT_FAILED", exception.Message); }
    }
}

public sealed class ExportPdfTool : ExportToolBase<ExportPdfArguments>
{
    public override string Id => McpProtocol.ExportPdfToolId;
    public override string Description => McpProtocol.ExportPdfDescription;
    protected override object Run(UIApplication application, Document document, ExportPdfArguments a, out string summary)
    {
        var folder = ExportSupport.Folder(a.Folder);
        var name = ExportSupport.FileName(a.FileName, document.Title);
        var options = new PDFExportOptions { FileName = name, Combine = a.Combine };
        var ok = document.Export(folder, ExportSupport.Views(application, document, a.ViewIds), options);
        if (!ok) throw new ToolException("EXPORT_FAILED", "Revit reported that the PDF export failed.");
        summary = "PDF exported.";
        return new { folder, fileName = name, combine = a.Combine };
    }
}

public sealed class ExportIfcTool : ExportToolBase<ExportIfcArguments>
{
    public override string Id => McpProtocol.ExportIfcToolId;
    public override string Description => McpProtocol.ExportIfcDescription;
    protected override object Run(UIApplication application, Document document, ExportIfcArguments a, out string summary)
    {
        var folder = ExportSupport.Folder(a.Folder);
        var name = ExportSupport.FileName(a.FileName, "model");
        var options = new IFCExportOptions
        {
            FileVersion = string.Equals(a.Version, "IFC2x3", StringComparison.OrdinalIgnoreCase) ? IFCVersion.IFC2x3 : IFCVersion.IFC4
        };
        // IFC export needs an open transaction; nothing is kept.
        using var transaction = new Transaction(document, "Modularis MCP - Export IFC");
        transaction.Start();
        bool ok;
        try { ok = document.Export(folder, name, options); }
        finally { transaction.RollBack(); }
        if (!ok) throw new ToolException("EXPORT_FAILED", "Revit reported that the IFC export failed.");
        summary = "IFC exported.";
        return new { folder, fileName = name + ".ifc", version = options.FileVersion.ToString() };
    }
}

public sealed class ExportDwgTool : ExportToolBase<ExportDwgArguments>
{
    public override string Id => McpProtocol.ExportDwgToolId;
    public override string Description => McpProtocol.ExportDwgDescription;
    protected override object Run(UIApplication application, Document document, ExportDwgArguments a, out string summary)
    {
        var folder = ExportSupport.Folder(a.Folder);
        var name = ExportSupport.FileName(a.FileName, "export");
        var ok = document.Export(folder, name, ExportSupport.Views(application, document, a.ViewIds), new DWGExportOptions());
        if (!ok) throw new ToolException("EXPORT_FAILED", "Revit reported that the DWG export failed.");
        summary = "DWG exported.";
        return new { folder, fileName = name };
    }
}

public sealed class ExportScheduleTool : ExportToolBase<ExportScheduleArguments>
{
    public override string Id => McpProtocol.ExportScheduleToolId;
    public override string Description => McpProtocol.ExportScheduleDescription;
    protected override object Run(UIApplication application, Document document, ExportScheduleArguments a, out string summary)
    {
        var schedule = document.GetElement(ToolUtil.Eid(a.ScheduleId)) as ViewSchedule ?? throw new ToolException("ELEMENT_NOT_FOUND", $"Schedule {a.ScheduleId} was not found.");
        var folder = ExportSupport.Folder(a.Folder);
        var name = ExportSupport.FileName(a.FileName, schedule.Name) + ".csv";
        var options = new ViewScheduleExportOptions { FieldDelimiter = ",", ColumnHeaders = ExportColumnHeaders.OneRow, Title = false, HeadersFootersBlanks = false };
        schedule.Export(folder, name, options);
        summary = "Schedule exported as CSV.";
        return new { folder, fileName = name };
    }
}
