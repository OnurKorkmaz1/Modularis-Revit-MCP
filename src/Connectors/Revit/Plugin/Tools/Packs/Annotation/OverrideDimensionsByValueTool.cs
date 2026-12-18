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

public sealed class OverrideDimensionsByValueTool : IMcpRevitTool, IMcpRevitSemanticValidator
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.OverrideDimensionsByValueToolId; public string Description => McpProtocol.OverrideDimensionsByValueDescription;
    public BridgeResponse Execute(UIApplication app, BridgeRequest request)
    {
        var doc = app.ActiveUIDocument?.Document; var uidoc = app.ActiveUIDocument; if (doc == null || uidoc == null) return RevitInspectionTools.NoDocument(Id); var a = JsonSerializer.Deserialize<OverrideDimensionsByValueArguments>(request.ArgumentsJson, Options) ?? new OverrideDimensionsByValueArguments(); var view = AnnotationRemainingSupport.GetView(doc, uidoc, a.ViewId); if (view == null) return AnnotationRemainingSupport.NoView(Id); var dimensions = new FilteredElementCollector(doc, view.Id).OfClass(typeof(Dimension)).Cast<Dimension>().Where(d => (!a.MinValueMm.HasValue || d.Value >= a.MinValueMm.Value / 304.8) && (!a.MaxValueMm.HasValue || d.Value <= a.MaxValueMm.Value / 304.8)).ToArray(); if (a.DryRun) return RevitInspectionTools.Success(Id, "Dimension override previewed.", new { count = dimensions.Length, dryRun = true, elementIds = dimensions.Select(d => ElementIdCompat.ToInt64(d.Id)).ToArray() }); using var transaction = new Transaction(doc, "Modularis MCP - Override Dimensions"); transaction.Start(); var settings = new OverrideGraphicSettings().SetProjectionLineColor(AnnotationRemainingSupport.ParseColor(a.Color)); foreach (var dimension in dimensions) view.SetElementOverrides(dimension.Id, a.Mode.Equals("clear", StringComparison.OrdinalIgnoreCase) ? new OverrideGraphicSettings() : settings); transaction.Commit(); return RevitInspectionTools.Success(Id, $"Updated {dimensions.Length} dimension override(s).", new { count = dimensions.Length, dryRun = false });
    }
    public IReadOnlyList<ValidationCheckResult> Validate(UIApplication app, BridgeRequest request, BridgeResponse response) { var doc = app.ActiveUIDocument?.Document; var uidoc = app.ActiveUIDocument; var a = JsonSerializer.Deserialize<OverrideDimensionsByValueArguments>(request.ArgumentsJson, Options) ?? new OverrideDimensionsByValueArguments(); var view = doc == null || uidoc == null ? null : AnnotationRemainingSupport.GetView(doc, uidoc, a.ViewId); var dimensions = doc == null || view == null ? Array.Empty<Dimension>() : new FilteredElementCollector(doc, view.Id).OfClass(typeof(Dimension)).Cast<Dimension>().Where(dimension => (!a.MinValueMm.HasValue || dimension.Value >= a.MinValueMm.Value / 304.8) && (!a.MaxValueMm.HasValue || dimension.Value <= a.MaxValueMm.Value / 304.8)).ToArray(); var expected = AnnotationRemainingSupport.ParseColor(a.Color); var passed = dimensions.Length > 0 && view != null && dimensions.All(dimension => { var color = view.GetElementOverrides(dimension.Id).ProjectionLineColor; return a.Mode.Equals("clear", StringComparison.OrdinalIgnoreCase) ? !color.IsValid : color.IsValid && color.Red == expected.Red && color.Green == expected.Green && color.Blue == expected.Blue; }); return new[] { AnnotationRemainingSupport.Check("dimension_overrides_match", passed, passed ? "All dimension overrides match the request." : "One or more dimension overrides do not match, or no dimensions were found.") }; }
}
