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

public sealed class OverrideGraphicsTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.OverrideGraphicsToolId;
    public string Description => McpProtocol.OverrideGraphicsDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var uidocument = application.ActiveUIDocument;
        if (uidocument == null) return RevitInspectionTools.NoDocument(Id);
        var document = uidocument.Document;
        if (document.IsFamilyDocument) return BridgeResponse.Failure(Id, "ACTIVE_DOCUMENT_IS_FAMILY", "This tool works on the active project.");
        var args = JsonSerializer.Deserialize<OverrideGraphicsArguments>(string.IsNullOrWhiteSpace(request.ArgumentsJson) ? "{}" : request.ArgumentsJson, JsonOptions) ?? new OverrideGraphicsArguments();
        var view = ViewToolHelpers.ResolveView(uidocument, args.ViewId, out var failure, Id);
        if (view == null) return failure!;
        var ids = ViewToolHelpers.ExistingIds(document, args.ElementIds);
        if (ids.Count == 0) return BridgeResponse.Failure(Id, "ELEMENT_NOT_FOUND", "No valid element IDs were provided.");
        var warnings = new List<string>();
        var settings = new OverrideGraphicSettings();
        if (!args.Reset)
        {
            var color = ViewToolHelpers.ParseColor(args.Color);
            if (args.Color != null && color == null) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "color must be a hex value like #FF0000.");
            if (color == null && args.Transparency == null && args.Halftone == null) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "Pass color, transparency, halftone or reset.");
            if (color != null)
            {
                settings.SetProjectionLineColor(color);
                settings.SetCutLineColor(color);
                var solid = new FilteredElementCollector(document).OfClass(typeof(FillPatternElement)).Cast<FillPatternElement>()
                    .FirstOrDefault(p => p.GetFillPattern().IsSolidFill && p.GetFillPattern().Target == FillPatternTarget.Drafting);
                if (solid != null)
                {
                    settings.SetSurfaceForegroundPatternId(solid.Id);
                    settings.SetSurfaceForegroundPatternColor(color);
                    settings.SetCutForegroundPatternId(solid.Id);
                    settings.SetCutForegroundPatternColor(color);
                }
                else warnings.Add("No solid fill pattern was found; only line colors were overridden.");
            }
            if (args.Transparency != null) settings.SetSurfaceTransparency(Math.Max(0, Math.Min(100, args.Transparency.Value)));
            if (args.Halftone != null) settings.SetHalftone(args.Halftone.Value);
        }
        using var transaction = new Transaction(document, "Modularis MCP - Override graphics");
        transaction.Start();
        try { foreach (var id in ids) view.SetElementOverrides(id, settings); }
        catch (Exception exception) { transaction.RollBack(); return BridgeResponse.Failure(Id, "VIEW_CHANGE_FAILED", exception.Message); }
        transaction.Commit();
        return RevitInspectionTools.Success(Id, args.Reset ? $"Reset overrides on {ids.Count} element(s)." : $"Overrode graphics on {ids.Count} element(s).", new { view = ViewToolHelpers.ViewInfo(view), elements = ids.Count, reset = args.Reset }, warnings);
    }
}
