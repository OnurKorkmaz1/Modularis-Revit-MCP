using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Modularis.Revit.Mcp.Tools;

public sealed class ExportNwcTool : ExportToolBase<ExportNwcArguments>
{
    public override string Id => McpProtocol.ExportNwcToolId;
    public override string Description => McpProtocol.ExportNwcDescription;
    protected override object Run(UIApplication application, Document document, ExportNwcArguments a, out string summary)
    {
        var folder = ExportSupport.Folder(a.Folder);
        var name = ExportSupport.FileName(a.FileName, "model");
        var scope = (a.Scope ?? "model").Trim().ToLowerInvariant();
        var options = new NavisworksExportOptions
        {
            ExportScope = scope == "view" ? NavisworksExportScope.View : scope == "model" ? NavisworksExportScope.Model
                : throw new ToolException("INVALID_ARGUMENT", "scope must be model or view."),
            Coordinates = string.Equals(a.Coordinates, "internal", StringComparison.OrdinalIgnoreCase) ? NavisworksCoordinates.Internal : NavisworksCoordinates.Shared,
            ExportLinks = a.ExportLinks,
            ExportRoomGeometry = a.ExportRoomGeometry,
            DivideFileIntoLevels = a.DivideByLevels,
            ConvertElementProperties = a.ConvertProperties ?? true
        };
        if (scope == "view")
        {
            var view = a.ViewId.HasValue ? document.GetElement(ToolUtil.Eid(a.ViewId.Value)) as View : application.ActiveUIDocument.ActiveView;
            if (view is not View3D) throw new ToolException("INVALID_ARGUMENT", "scope view needs a 3D view.");
            options.ViewId = view.Id;
        }
        try { document.Export(folder, name, options); }
        catch (Exception exception) when (exception is not ToolException)
        {
            throw new ToolException("EXPORT_FAILED", "NWC export failed. Check that the Navisworks exporter add-in is installed in this Revit. " + exception.Message);
        }
        var path = Path.Combine(folder, name + ".nwc");
        summary = "NWC exported.";
        return new { folder, fileName = name + ".nwc", exists = File.Exists(path), sizeBytes = File.Exists(path) ? new FileInfo(path).Length : 0 };
    }
}

public sealed class ExportImagesTool : ExportToolBase<ExportImagesArguments>
{
    public override string Id => McpProtocol.ExportImagesToolId;
    public override string Description => McpProtocol.ExportImagesDescription;
    protected override object Run(UIApplication application, Document document, ExportImagesArguments a, out string summary)
    {
        var folder = ExportSupport.Folder(a.Folder);
        if (a.PixelSize < 256 || a.PixelSize > 8192) throw new ToolException("INVALID_ARGUMENT", "pixelSize must be between 256 and 8192.");
        var format = (a.Format ?? "png").Trim().ToLowerInvariant();
        ImageFileType type = format switch
        {
            "png" => ImageFileType.PNG, "jpg" or "jpeg" => ImageFileType.JPEGLossless, "tiff" or "tif" => ImageFileType.TIFF, "bmp" => ImageFileType.BMP,
            _ => throw new ToolException("INVALID_ARGUMENT", "format must be png, jpg, tiff or bmp.")
        };
        ImageResolution dpi = a.Dpi switch
        {
            72 => ImageResolution.DPI_72, 150 => ImageResolution.DPI_150, 300 => ImageResolution.DPI_300, 600 => ImageResolution.DPI_600,
            _ => throw new ToolException("INVALID_ARGUMENT", "dpi must be 72, 150, 300 or 600.")
        };
        var prefix = ExportSupport.FileName(a.FileName, document.Title);
        var before = new HashSet<string>(Directory.GetFiles(folder), StringComparer.OrdinalIgnoreCase);
        var options = new ImageExportOptions
        {
            ExportRange = ExportRange.SetOfViews,
            FilePath = Path.Combine(folder, prefix),
            HLRandWFViewsFileType = type,
            ShadowViewsFileType = type,
            ImageResolution = dpi,
            ZoomType = ZoomFitType.FitToPage,
            PixelSize = a.PixelSize
        };
        options.SetViewsAndSheets(ExportSupport.Views(application, document, a.ViewIds));
        document.ExportImage(options);
        var created = Directory.GetFiles(folder).Where(f => !before.Contains(f)).Select(Path.GetFileName).ToList();
        if (created.Count == 0) throw new ToolException("EXPORT_FAILED", "Revit did not write any image.");
        summary = $"{created.Count} image(s) exported.";
        return new { folder, files = created };
    }
}
