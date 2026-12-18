using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;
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

public sealed class TagElementsInViewTool : IMcpRevitTool, IMcpRevitSemanticValidator
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.TagElementsInViewToolId; public string Description => McpProtocol.TagElementsInViewDescription;
    public BridgeResponse Execute(UIApplication app, BridgeRequest request)
    {
        var doc = app.ActiveUIDocument?.Document; var uidoc = app.ActiveUIDocument; if (doc == null || uidoc == null) return RevitInspectionTools.NoDocument(Id); var a = JsonSerializer.Deserialize<TagElementsInViewArguments>(request.ArgumentsJson, Options) ?? new TagElementsInViewArguments(); var view = AnnotationRemainingSupport.GetView(doc, uidoc, a.ViewId); if (view == null) return AnnotationRemainingSupport.NoView(Id); var categories = AnnotationRemainingSupport.Categories(a.Categories); var tagged = new FilteredElementCollector(doc, view.Id).OfClass(typeof(IndependentTag)).Cast<IndependentTag>().SelectMany(t => t.GetTaggedLocalElementIds()).ToHashSet(); var elements = new FilteredElementCollector(doc, view.Id).WhereElementIsNotElementType().Where(e => e.Category != null && (categories.Length == 0 || categories.Any(c => string.Equals(c, e.Category.Name, StringComparison.OrdinalIgnoreCase))) && !tagged.Contains(e.Id)).Take(500).ToArray(); using var transaction = new Transaction(doc, "Modularis MCP - Tag Elements In View"); transaction.Start(); var created = new List<long>(); foreach (var element in elements) { var box = AnnotationRemainingSupport.Bounds(element, view); if (box == null) continue; var tag = IndependentTag.Create(doc, view.Id, new Reference(element), a.AddLeader, TagMode.TM_ADDBY_CATEGORY, TagOrientation.Horizontal, (box.Min + box.Max) * 0.5); created.Add(ElementIdCompat.ToInt64(tag.Id)); } transaction.Commit(); return RevitInspectionTools.Success(Id, $"Created {created.Count} tag(s).", new { count = created.Count, tagIds = created });
    }
    public IReadOnlyList<ValidationCheckResult> Validate(UIApplication app, BridgeRequest request, BridgeResponse response) { var a = JsonSerializer.Deserialize<TagElementsInViewArguments>(request.ArgumentsJson, Options) ?? new TagElementsInViewArguments(); var viewId = a.ViewId ?? (app.ActiveUIDocument == null ? null : ElementIdCompat.ToInt64(app.ActiveUIDocument.ActiveView.Id)); return RevitElementPostconditions.CreatedElements(app.ActiveUIDocument?.Document, response, typeof(IndependentTag), viewId); }
}
