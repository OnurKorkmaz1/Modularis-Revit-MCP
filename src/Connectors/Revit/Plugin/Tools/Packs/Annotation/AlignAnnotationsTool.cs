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

public sealed class AlignAnnotationsTool : IMcpRevitTool, IMcpRevitSemanticValidator
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.AlignAnnotationsToolId; public string Description => McpProtocol.AlignAnnotationsDescription;
    public BridgeResponse Execute(UIApplication app, BridgeRequest request)
    {
        var doc = app.ActiveUIDocument?.Document; var uidoc = app.ActiveUIDocument; if (doc == null || uidoc == null) return RevitInspectionTools.NoDocument(Id);
        var a = JsonSerializer.Deserialize<AlignAnnotationsArguments>(request.ArgumentsJson, Options) ?? new AlignAnnotationsArguments(); var view = AnnotationRemainingSupport.GetView(doc, uidoc, a.ViewId); if (view == null) return AnnotationRemainingSupport.NoView(Id);
        var elements = a.ElementIds.Select(x => doc.GetElement(ElementIdCompat.FromInt64(x))).Where(x => x != null).ToArray(); if (elements.Length == 0) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "elementIds is required.");
        var boxes = elements.Select(x => AnnotationRemainingSupport.Bounds(x, view)).Where(x => x != null).ToArray(); var target = a.Alignment.Equals("right", StringComparison.OrdinalIgnoreCase) ? boxes.Max(x => x.Max.X) : boxes.Min(x => x.Min.X);
        using var transaction = new Transaction(doc, "Modularis MCP - Align Annotations"); transaction.Start(); var moved = 0;
        foreach (var element in elements) if (element.Location is LocationPoint point) { var box = AnnotationRemainingSupport.Bounds(element, view); var delta = new XYZ(target - (a.Alignment.Equals("right", StringComparison.OrdinalIgnoreCase) ? box.Max.X : box.Min.X), 0, 0); point.Move(delta); moved++; }
        transaction.Commit(); return RevitInspectionTools.Success(Id, $"Aligned {moved} annotation(s).", new { moved, alignment = a.Alignment });
    }
    public IReadOnlyList<ValidationCheckResult> Validate(UIApplication app, BridgeRequest request, BridgeResponse response) { var doc = app.ActiveUIDocument?.Document; var uidoc = app.ActiveUIDocument; var a = JsonSerializer.Deserialize<AlignAnnotationsArguments>(request.ArgumentsJson, Options) ?? new AlignAnnotationsArguments(); var view = doc == null || uidoc == null ? null : AnnotationRemainingSupport.GetView(doc, uidoc, a.ViewId); var boxes = doc == null || view == null ? Array.Empty<BoundingBoxXYZ>() : a.ElementIds.Select(id => doc.GetElement(ElementIdCompat.FromInt64(id))).Where(element => element != null).Select(element => AnnotationRemainingSupport.Bounds(element!, view)).Where(box => box != null).ToArray(); var values = a.Alignment.Equals("right", StringComparison.OrdinalIgnoreCase) ? boxes.Select(box => box.Max.X).ToArray() : boxes.Select(box => box.Min.X).ToArray(); var passed = values.Length > 0 && values.Max() - values.Min() < 1e-6; return new[] { AnnotationRemainingSupport.Check("annotation_alignment_matches", passed, passed ? "Annotation bounds are aligned." : "Annotation bounds are not aligned, or no targets were found.") }; }
}
