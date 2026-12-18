using Autodesk.Revit.DB;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Linq;

namespace Modularis.Revit.Mcp.Tools;

public sealed class AcquireCoordinatesFromLinkTool : WriteToolBase<AcquireCoordinatesFromLinkArguments>
{
    public override string Id => McpProtocol.AcquireCoordinatesFromLinkToolId;
    public override string Description => McpProtocol.AcquireCoordinatesFromLinkDescription;
    protected override string Summary => "Coordinates acquired from link.";

    protected override object Apply(Document document, AcquireCoordinatesFromLinkArguments a)
    {
        RevitLinkInstance? link;
        if (a.LinkInstanceId.HasValue) link = document.GetElement(ToolUtil.Eid(a.LinkInstanceId.Value)) as RevitLinkInstance;
        else
        {
            var all = new FilteredElementCollector(document).OfClass(typeof(RevitLinkInstance)).Cast<RevitLinkInstance>()
                .Where(l => string.IsNullOrWhiteSpace(a.LinkName) || l.Name.IndexOf(a.LinkName, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            if (all.Count > 1) throw new ToolException("INVALID_ARGUMENT", $"{all.Count} links match. Give linkInstanceId.");
            link = all.FirstOrDefault();
        }
        if (link == null) throw new ToolException("NOT_FOUND", "Link instance was not found.");
        document.AcquireCoordinates(link.Id);
        return new { linkInstanceId = ToolUtil.L(link.Id), link = link.Name, location = document.ActiveProjectLocation.Name };
    }
}

public sealed class PublishCoordinatesToLinkTool : WriteToolBase<PublishCoordinatesArguments>
{
    public override string Id => McpProtocol.PublishCoordinatesToLinkToolId;
    public override string Description => McpProtocol.PublishCoordinatesToLinkDescription;
    protected override string Summary => "Coordinates published.";

    protected override object Apply(Document document, PublishCoordinatesArguments a)
    {
        var location = document.ActiveProjectLocation;
        if (!string.IsNullOrWhiteSpace(a.LocationName))
        {
            location = document.ProjectLocations.Cast<ProjectLocation>().FirstOrDefault(l => string.Equals(l.Name, a.LocationName, StringComparison.OrdinalIgnoreCase))
                ?? throw new ToolException("NOT_FOUND", $"Project location '{a.LocationName}' was not found.");
        }
        document.PublishCoordinates(new LinkElementId(location.Id));
        return new { location = location.Name };
    }
}

public sealed class ImportCadToViewTool : WriteToolBase<ImportCadToViewArguments>
{
    public override string Id => McpProtocol.ImportCadToViewToolId;
    public override string Description => McpProtocol.ImportCadToViewDescription;
    protected override string Summary => "CAD imported into the view.";

    protected override object Apply(Document document, ImportCadToViewArguments a)
    {
        if (string.IsNullOrWhiteSpace(a.Path) || !System.IO.File.Exists(a.Path)) throw new ToolException("NOT_FOUND", "The CAD file does not exist on the Revit computer.");
        var ext = System.IO.Path.GetExtension(a.Path).ToLowerInvariant();
        if (ext is not (".dwg" or ".dxf")) throw new ToolException("INVALID_ARGUMENT", "Only DWG and DXF files are supported.");
        var view = document.GetElement(ToolUtil.Eid(a.ViewId)) as View ?? throw new ToolException("NOT_FOUND", "viewId was not found.");
        var unit = (a.Unit ?? "mm").Trim().ToLowerInvariant() switch
        {
            "mm" => ImportUnit.Millimeter, "cm" => ImportUnit.Centimeter, "m" => ImportUnit.Meter,
            "ft" => ImportUnit.Foot, "in" => ImportUnit.Inch,
            _ => throw new ToolException("INVALID_ARGUMENT", "unit must be mm, cm, m, ft or in.")
        };
        var placement = (a.Placement ?? "origin").Trim().ToLowerInvariant() switch
        {
            "origin" => ImportPlacement.Origin, "shared" => ImportPlacement.Shared,
            _ => throw new ToolException("INVALID_ARGUMENT", "placement must be origin or shared.")
        };
        var colors = (a.Colors ?? "preserved").Trim().ToLowerInvariant() switch
        {
            "preserved" => ImportColorMode.Preserved, "blackandwhite" => ImportColorMode.BlackAndWhite, "inverted" => ImportColorMode.Inverted,
            _ => throw new ToolException("INVALID_ARGUMENT", "colors must be preserved, blackandwhite or inverted.")
        };
        var options = new DWGImportOptions { ThisViewOnly = true, Unit = unit, Placement = placement, ColorMode = colors, OrientToView = false };
        if (!document.Import(a.Path, options, view, out var id)) throw new ToolException("IMPORT_FAILED", "Revit could not import the file.");
        return new { importedId = ToolUtil.L(id), view = view.Name };
    }
}
