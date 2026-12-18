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

public sealed class CreateDetailLinesTool : IMcpRevitTool, IMcpRevitSemanticValidator
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.CreateDetailLinesToolId; public string Description => McpProtocol.CreateDetailLinesDescription;
    public BridgeResponse Execute(UIApplication app, BridgeRequest request) { var doc = app.ActiveUIDocument?.Document; var uidoc = app.ActiveUIDocument; if (doc == null || uidoc == null) return RevitInspectionTools.NoDocument(Id); var a = JsonSerializer.Deserialize<CreateDetailLinesArguments>(request.ArgumentsJson, Options) ?? new CreateDetailLinesArguments(); var view = a.ViewId.HasValue ? doc.GetElement(ElementIdCompat.FromInt64(a.ViewId.Value)) as View : uidoc.ActiveView; if (view == null || a.Segments.Length == 0) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "A valid view and at least one segment are required."); using var transaction = new Transaction(doc, "Modularis MCP - Create Detail Lines"); transaction.Start(); var ids = a.Segments.Select(segment => doc.Create.NewDetailCurve(view, Line.CreateBound(ToPoint(segment.StartXMm, segment.StartYMm, segment.StartZMm), ToPoint(segment.EndXMm, segment.EndYMm, segment.EndZMm))).Id).ToArray(); transaction.Commit(); return RevitInspectionTools.Success(Id, $"Created {ids.Length} detail line(s).", new { count = ids.Length, elementIds = ids.Select(ElementIdCompat.ToInt64).ToArray(), viewId = ElementIdCompat.ToInt64(view.Id) }); }
    public IReadOnlyList<ValidationCheckResult> Validate(UIApplication app, BridgeRequest request, BridgeResponse response) { var a = JsonSerializer.Deserialize<CreateDetailLinesArguments>(request.ArgumentsJson, Options) ?? new CreateDetailLinesArguments(); var viewId = a.ViewId ?? (app.ActiveUIDocument == null ? null : ElementIdCompat.ToInt64(app.ActiveUIDocument.ActiveView.Id)); return RevitElementPostconditions.CreatedElements(app.ActiveUIDocument?.Document, response, typeof(DetailCurve), viewId); }
    private static XYZ ToPoint(double x, double y, double z) => new(x / 304.8, y / 304.8, z / 304.8);
}
