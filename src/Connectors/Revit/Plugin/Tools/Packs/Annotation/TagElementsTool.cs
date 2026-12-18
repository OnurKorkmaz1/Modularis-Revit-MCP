using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Modularis.MCP.Validation;
using Modularis.Revit.Mcp.Validation;

namespace Modularis.Revit.Mcp.Tools;

public sealed class TagElementsTool : IMcpRevitTool, IMcpRevitSemanticValidator
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.TagElementsToolId; public string Description => McpProtocol.TagElementsDescription;
    public BridgeResponse Execute(UIApplication app, BridgeRequest request)
    {
        var doc = app.ActiveUIDocument?.Document; var uidoc = app.ActiveUIDocument;
        if (doc == null || uidoc == null) return RevitInspectionTools.NoDocument(Id);
        var a = JsonSerializer.Deserialize<TagElementsArguments>(request.ArgumentsJson, Options) ?? new TagElementsArguments();
        var view = a.ViewId.HasValue ? doc.GetElement(ElementIdCompat.FromInt64(a.ViewId.Value)) as View : uidoc.ActiveView;
        if (view == null || a.Elements.Length == 0) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "A valid view and at least one element are required.");
        var results = new List<object>(); var tagIds = new List<long>(); var createdCount = 0;
        using var transaction = new Transaction(doc, "Modularis MCP - Tag Elements"); transaction.Start();
        foreach (var item in a.Elements)
        {
            var element = doc.GetElement(ElementIdCompat.FromInt64(item.ElementId));
            if (element == null) { results.Add(new { elementId = item.ElementId, status = "not_found" }); continue; }
            var tag = IndependentTag.Create(doc, view.Id, new Reference(element), a.AddLeader, TagMode.TM_ADDBY_CATEGORY, TagOrientation.Horizontal, ToPoint(item.XMm, item.YMm, item.ZMm));
            var tagTypeId = item.TagTypeId ?? a.TagTypeId;
            if (tagTypeId.HasValue && doc.GetElement(ElementIdCompat.FromInt64(tagTypeId.Value)) is FamilySymbol) tag.ChangeTypeId(ElementIdCompat.FromInt64(tagTypeId.Value));
            var tid = ElementIdCompat.ToInt64(tag.Id);
            tagIds.Add(tid);
            results.Add(new { elementId = item.ElementId, tagId = tid, status = "created" });
            createdCount++;
        }
        transaction.Commit();
        return RevitInspectionTools.Success(Id, $"Created {createdCount} tag(s).", new { viewId = ElementIdCompat.ToInt64(view.Id), tagIds, results });
    }
    private static XYZ ToPoint(double x, double y, double z) => new(x / 304.8, y / 304.8, z / 304.8);
    public IReadOnlyList<ValidationCheckResult> Validate(UIApplication app, BridgeRequest request, BridgeResponse response) { var a = JsonSerializer.Deserialize<TagElementsArguments>(request.ArgumentsJson, Options) ?? new TagElementsArguments(); var viewId = a.ViewId ?? (app.ActiveUIDocument == null ? null : ElementIdCompat.ToInt64(app.ActiveUIDocument.ActiveView.Id)); return RevitElementPostconditions.CreatedElements(app.ActiveUIDocument?.Document, response, typeof(IndependentTag), viewId); }
}
