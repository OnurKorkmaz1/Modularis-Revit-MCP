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

public sealed class ModifyDetailLinesTool : IMcpRevitTool, IMcpRevitSemanticValidator
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.ModifyDetailLinesToolId; public string Description => McpProtocol.ModifyDetailLinesDescription;
    public BridgeResponse Execute(UIApplication app, BridgeRequest request)
    {
        var doc = app.ActiveUIDocument?.Document; if (doc == null) return RevitInspectionTools.NoDocument(Id); var a = JsonSerializer.Deserialize<ModifyDetailLinesArguments>(request.ArgumentsJson, Options) ?? new ModifyDetailLinesArguments(); if (a.ElementIds.Length == 0) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "elementIds is required."); using var transaction = new Transaction(doc, "Modularis MCP - Modify Detail Lines"); transaction.Start(); var changed = 0; foreach (var id in a.ElementIds) { if (doc.GetElement(ElementIdCompat.FromInt64(id)) is not DetailCurve detail || detail.Location is not LocationCurve location) continue; if (a.EndXMm.HasValue && a.EndYMm.HasValue) { var line = location.Curve as Line; if (line != null) location.Curve = Line.CreateBound(line.GetEndPoint(0), AnnotationRemainingSupport.Point(a.EndXMm.Value, a.EndYMm.Value, a.EndZMm ?? 0)); } if (a.LineStyleId.HasValue && doc.GetElement(ElementIdCompat.FromInt64(a.LineStyleId.Value)) is GraphicsStyle style) detail.LineStyle = style; changed++; } transaction.Commit(); return RevitInspectionTools.Success(Id, $"Modified {changed} detail line(s).", new { changed });
    }
    public IReadOnlyList<ValidationCheckResult> Validate(UIApplication app, BridgeRequest request, BridgeResponse response) { var doc = app.ActiveUIDocument?.Document; var a = JsonSerializer.Deserialize<ModifyDetailLinesArguments>(request.ArgumentsJson, Options) ?? new ModifyDetailLinesArguments(); var lines = doc == null ? Array.Empty<DetailCurve>() : a.ElementIds.Select(id => doc.GetElement(ElementIdCompat.FromInt64(id))).OfType<DetailCurve>().ToArray(); var expectedEnd = a.EndXMm.HasValue && a.EndYMm.HasValue ? AnnotationRemainingSupport.Point(a.EndXMm.Value, a.EndYMm.Value, a.EndZMm ?? 0) : null; var passed = lines.Length > 0 && lines.All(line => (!a.LineStyleId.HasValue || ElementIdCompat.ToInt64(line.LineStyle.Id) == a.LineStyleId.Value) && (expectedEnd == null || line.Location is LocationCurve location && location.Curve.GetEndPoint(1).DistanceTo(expectedEnd) < 1e-6)); return new[] { AnnotationRemainingSupport.Check("detail_line_changes_match", passed, passed ? "All detail line changes match the request." : "One or more detail line changes do not match, or no detail lines were found.") }; }
}
