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

public sealed class Create3DViewTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.Create3DViewToolId;
    public string Description => McpProtocol.Create3DViewDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var uidocument = application.ActiveUIDocument;
        if (uidocument == null) return RevitInspectionTools.NoDocument(Id);
        var document = uidocument.Document;
        if (document.IsFamilyDocument) return BridgeResponse.Failure(Id, "ACTIVE_DOCUMENT_IS_FAMILY", "This tool works on the active project.");
        var args = JsonSerializer.Deserialize<Create3DViewArguments>(string.IsNullOrWhiteSpace(request.ArgumentsJson) ? "{}" : request.ArgumentsJson, JsonOptions) ?? new Create3DViewArguments();
        var typeId = new FilteredElementCollector(document).OfClass(typeof(ViewFamilyType)).Cast<ViewFamilyType>()
            .FirstOrDefault(t => t.ViewFamily == ViewFamily.ThreeDimensional)?.Id;
        if (typeId == null) return BridgeResponse.Failure(Id, "VIEW_TYPE_NOT_FOUND", "The project has no 3D view type.");
        var ids = ViewToolHelpers.ExistingIds(document, args.ElementIds);
        var warnings = new List<string>();
        using var transaction = new Transaction(document, "Modularis MCP - Create 3D view");
        transaction.Start();
        try
        {
            var view = View3D.CreateIsometric(document, typeId);
            var baseName = string.IsNullOrWhiteSpace(args.Name) ? $"MCP 3D {DateTime.Now:yyyyMMdd-HHmmss}" : args.Name!.Trim();
            var name = ViewToolHelpers.UniqueViewName(document, baseName);
            view.Name = name;
            var boxSet = false;
            if (ids.Count > 0)
            {
                var bounds = ViewToolHelpers.UnionBounds(document, ids);
                if (bounds != null) { view.SetSectionBox(ViewToolHelpers.Expand(bounds, args.OffsetMm ?? 300)); view.IsSectionBoxActive = true; boxSet = true; }
                else warnings.Add("None of the elements has a bounding box; no section box was set.");
            }
            transaction.Commit();
            return RevitInspectionTools.Success(Id, $"Created 3D view '{name}'. Open it with open_view.", new { view = ViewToolHelpers.ViewInfo(view), sectionBoxActive = boxSet, elements = ids.Count }, warnings);
        }
        catch (Exception exception) { transaction.RollBack(); return BridgeResponse.Failure(Id, "VIEW_CREATE_FAILED", exception.Message); }
    }
}
