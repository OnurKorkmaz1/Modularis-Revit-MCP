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

public sealed class CreateFilledRegionTool : IMcpRevitTool, IMcpRevitSemanticValidator
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.CreateFilledRegionToolId; public string Description => McpProtocol.CreateFilledRegionDescription;
    public BridgeResponse Execute(UIApplication app, BridgeRequest request)
    {
        var doc = app.ActiveUIDocument?.Document; var uidoc = app.ActiveUIDocument; if (doc == null || uidoc == null) return RevitInspectionTools.NoDocument(Id); var a = JsonSerializer.Deserialize<CreateFilledRegionArguments>(request.ArgumentsJson, Options) ?? new CreateFilledRegionArguments(); var view = AnnotationRemainingSupport.GetView(doc, uidoc, a.ViewId); if (view == null) return AnnotationRemainingSupport.NoView(Id);
        var type = a.TypeId.HasValue ? doc.GetElement(ElementIdCompat.FromInt64(a.TypeId.Value)) as FilledRegionType : new FilteredElementCollector(doc).OfClass(typeof(FilledRegionType)).Cast<FilledRegionType>().FirstOrDefault(); if (type == null || a.Loops.Length == 0) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "A filled region type and at least one loop are required.");
        using var transaction = new Transaction(doc, "Modularis MCP - Create Filled Region"); transaction.Start(); var loops = new List<CurveLoop>(); foreach (var input in a.Loops) { var loop = new CurveLoop(); for (var i = 0; i < input.Points.Length; i++) { var first = input.Points[i]; var second = input.Points[(i + 1) % input.Points.Length]; loop.Append(Line.CreateBound(AnnotationRemainingSupport.Point(first.XMm, first.YMm, first.ZMm), AnnotationRemainingSupport.Point(second.XMm, second.YMm, second.ZMm))); } loops.Add(loop); } var region = FilledRegion.Create(doc, type.Id, view.Id, loops); transaction.Commit(); return RevitInspectionTools.Success(Id, "Filled region created.", new { id = ElementIdCompat.ToInt64(region.Id), viewId = ElementIdCompat.ToInt64(view.Id) });
    }
    public IReadOnlyList<ValidationCheckResult> Validate(UIApplication app, BridgeRequest request, BridgeResponse response) { var a = JsonSerializer.Deserialize<CreateFilledRegionArguments>(request.ArgumentsJson, Options) ?? new CreateFilledRegionArguments(); var viewId = a.ViewId ?? (app.ActiveUIDocument == null ? null : ElementIdCompat.ToInt64(app.ActiveUIDocument.ActiveView.Id)); return RevitElementPostconditions.CreatedElements(app.ActiveUIDocument?.Document, response, typeof(FilledRegion), viewId); }
}
