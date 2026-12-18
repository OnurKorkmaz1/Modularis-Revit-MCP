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

public sealed class SetSectionBoxTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.SetSectionBoxToolId;
    public string Description => McpProtocol.SetSectionBoxDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var uidocument = application.ActiveUIDocument;
        if (uidocument == null) return RevitInspectionTools.NoDocument(Id);
        var document = uidocument.Document;
        if (document.IsFamilyDocument) return BridgeResponse.Failure(Id, "ACTIVE_DOCUMENT_IS_FAMILY", "This tool works on the active project.");
        var args = JsonSerializer.Deserialize<SetSectionBoxArguments>(string.IsNullOrWhiteSpace(request.ArgumentsJson) ? "{}" : request.ArgumentsJson, JsonOptions) ?? new SetSectionBoxArguments();
        if (ViewToolHelpers.ResolveView(uidocument, args.ViewId, out var failure, Id) is not { } resolved) return failure!;
        if (resolved is not View3D view3D) return BridgeResponse.Failure(Id, "VIEW_NOT_SUPPORTED", "A section box needs a 3D view. Use create_3d_view or open_view first.");
        using var transaction = new Transaction(document, "Modularis MCP - Section box");
        transaction.Start();
        try
        {
            if (args.Disable)
            {
                view3D.IsSectionBoxActive = false;
                transaction.Commit();
                return RevitInspectionTools.Success(Id, "Section box turned off.", new { view = ViewToolHelpers.ViewInfo(view3D), sectionBoxActive = false });
            }
            var ids = ViewToolHelpers.ExistingIds(document, args.ElementIds);
            var bounds = ViewToolHelpers.UnionBounds(document, ids);
            if (bounds == null) { transaction.RollBack(); return BridgeResponse.Failure(Id, "ELEMENT_NOT_FOUND", "None of the elements has a bounding box."); }
            var box = ViewToolHelpers.Expand(bounds, args.OffsetMm ?? 300);
            view3D.SetSectionBox(box);
            view3D.IsSectionBoxActive = true;
            transaction.Commit();
            return RevitInspectionTools.Success(Id, $"Section box set around {ids.Count} element(s).", new
            {
                view = ViewToolHelpers.ViewInfo(view3D), sectionBoxActive = true, elements = ids.Count,
                minMm = new[] { box.Min.X * ViewToolHelpers.FeetToMm, box.Min.Y * ViewToolHelpers.FeetToMm, box.Min.Z * ViewToolHelpers.FeetToMm },
                maxMm = new[] { box.Max.X * ViewToolHelpers.FeetToMm, box.Max.Y * ViewToolHelpers.FeetToMm, box.Max.Z * ViewToolHelpers.FeetToMm }
            });
        }
        catch (Exception exception) { transaction.RollBack(); return BridgeResponse.Failure(Id, "VIEW_CHANGE_FAILED", exception.Message); }
    }
}
