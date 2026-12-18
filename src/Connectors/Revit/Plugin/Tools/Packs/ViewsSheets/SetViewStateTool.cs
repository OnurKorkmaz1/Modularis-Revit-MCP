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

public sealed class SetViewStateTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.SetViewStateToolId;
    public string Description => McpProtocol.SetViewStateDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var uidocument = application.ActiveUIDocument;
        if (uidocument == null) return RevitInspectionTools.NoDocument(Id);
        var document = uidocument.Document;
        if (document.IsFamilyDocument) return BridgeResponse.Failure(Id, "ACTIVE_DOCUMENT_IS_FAMILY", "This tool works on the active project.");
        var args = JsonSerializer.Deserialize<SetViewStateArguments>(string.IsNullOrWhiteSpace(request.ArgumentsJson) ? "{}" : request.ArgumentsJson, JsonOptions) ?? new SetViewStateArguments();
        var view = ViewToolHelpers.ResolveView(uidocument, args.ViewId, out var failure, Id);
        if (view == null) return failure!;
        var applied = new List<string>();
        var warnings = new List<string>();
        using var transaction = new Transaction(document, "Modularis MCP - Set view state");
        transaction.Start();
        try
        {
            if (!string.IsNullOrWhiteSpace(args.DisplayStyle))
            {
                DisplayStyle? style = args.DisplayStyle!.Trim().ToLowerInvariant().Replace("_", "").Replace(" ", "") switch
                {
                    "wireframe" => DisplayStyle.Wireframe,
                    "hiddenline" => DisplayStyle.HLR,
                    "shaded" => DisplayStyle.Shading,
                    "shadedwithedges" => DisplayStyle.ShadingWithEdges,
                    "consistentcolors" => DisplayStyle.FlatColors,
                    "realistic" => DisplayStyle.Textures,
                    _ => null
                };
                if (style == null) warnings.Add("displayStyle must be wireframe, hiddenLine, shaded, shadedWithEdges, consistentColors or realistic.");
                else { view.DisplayStyle = style.Value; applied.Add("displayStyle"); }
            }
            if (!string.IsNullOrWhiteSpace(args.DetailLevel))
            {
                ViewDetailLevel? level = args.DetailLevel!.Trim().ToLowerInvariant() switch { "coarse" => ViewDetailLevel.Coarse, "medium" => ViewDetailLevel.Medium, "fine" => ViewDetailLevel.Fine, _ => null };
                if (level == null) warnings.Add("detailLevel must be coarse, medium or fine.");
                else { view.DetailLevel = level.Value; applied.Add("detailLevel"); }
            }
            if (args.SectionBoxActive != null)
            {
                if (view is View3D view3D) { view3D.IsSectionBoxActive = args.SectionBoxActive.Value; applied.Add("sectionBoxActive"); }
                else warnings.Add("sectionBoxActive applies to 3D views only.");
            }
            if (args.CropBoxActive != null) { view.CropBoxActive = args.CropBoxActive.Value; applied.Add("cropBoxActive"); }
        }
        catch (Exception exception) { transaction.RollBack(); return BridgeResponse.Failure(Id, "VIEW_CHANGE_FAILED", exception.Message); }
        transaction.Commit();
        if (applied.Count == 0 && warnings.Count == 0) warnings.Add("Nothing to change: pass displayStyle, detailLevel, sectionBoxActive or cropBoxActive.");
        return RevitInspectionTools.Success(Id, $"Applied {applied.Count} view setting(s).", new { view = ViewToolHelpers.ViewInfo(view), applied }, warnings);
    }
}
