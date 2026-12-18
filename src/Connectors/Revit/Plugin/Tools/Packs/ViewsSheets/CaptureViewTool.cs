using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Compatibility;
using Modularis.Revit.Mcp.Contracts;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

public sealed class CaptureViewTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.CaptureViewToolId;
    public string Description => McpProtocol.CaptureViewDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var uidocument = application.ActiveUIDocument;
        if (uidocument == null) return RevitInspectionTools.NoDocument(Id);
        var document = uidocument.Document;
        if (document.IsFamilyDocument) return BridgeResponse.Failure(Id, "ACTIVE_DOCUMENT_IS_FAMILY", "This tool works on the active project.");
        var args = JsonSerializer.Deserialize<CaptureViewArguments>(string.IsNullOrWhiteSpace(request.ArgumentsJson) ? "{}" : request.ArgumentsJson, JsonOptions) ?? new CaptureViewArguments();
        var view = ViewToolHelpers.ResolveView(uidocument, args.ViewId, out var failure, Id);
        if (view == null) return failure!;
        var directory = string.IsNullOrWhiteSpace(args.Directory)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Modularis", "MCP", "captures")
            : args.Directory!;
        try { Directory.CreateDirectory(directory); }
        catch (Exception exception) { return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", $"The directory cannot be created: {exception.Message}"); }
        var started = DateTime.UtcNow.AddSeconds(-1);
        var prefix = Path.Combine(directory, $"view-{ElementIdCompat.ToInt64(view.Id)}-{DateTime.Now:yyyyMMdd-HHmmss}");
        try
        {
            var options = new ImageExportOptions
            {
                ExportRange = ExportRange.SetOfViews,
                FilePath = prefix,
                HLRandWFViewsFileType = ImageFileType.PNG,
                ShadowViewsFileType = ImageFileType.PNG,
                ImageResolution = ImageResolution.DPI_150,
                ZoomType = ZoomFitType.FitToPage,
                PixelSize = Math.Max(400, Math.Min(args.PixelSize ?? 1600, 8000))
            };
            options.SetViewsAndSheets(new List<ElementId> { view.Id });
            document.ExportImage(options);
        }
        catch (Exception exception) { return BridgeResponse.Failure(Id, "CAPTURE_FAILED", exception.Message); }
        var files = new DirectoryInfo(directory).GetFiles("*.png").Where(f => f.LastWriteTimeUtc >= started && f.Name.StartsWith(Path.GetFileName(prefix), StringComparison.OrdinalIgnoreCase)).Select(f => f.FullName).ToArray();
        if (files.Length == 0) return BridgeResponse.Failure(Id, "CAPTURE_FAILED", "Revit reported no error but no image file was written.");
        return RevitInspectionTools.Success(Id, $"Saved {files.Length} image(s) on the Revit computer.", new { view = ViewToolHelpers.ViewInfo(view), files });
    }
}
