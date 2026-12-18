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

public sealed class SetDatumExtentsTool : IMcpRevitTool, IMcpRevitSemanticValidator
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.SetDatumExtentsToolId; public string Description => McpProtocol.SetDatumExtentsDescription;
    public BridgeResponse Execute(UIApplication app, BridgeRequest request)
    {
        var doc = app.ActiveUIDocument?.Document; var uidoc = app.ActiveUIDocument;
        if (doc == null || uidoc == null) return RevitInspectionTools.NoDocument(Id);
        var a = JsonSerializer.Deserialize<SetDatumExtentsArguments>(request.ArgumentsJson, Options) ?? new SetDatumExtentsArguments();
        var view = a.ViewId.HasValue ? doc.GetElement(ElementIdCompat.FromInt64(a.ViewId.Value)) as View : uidoc.ActiveView;
        if (view == null) return BridgeResponse.Failure(Id, "VIEW_NOT_FOUND", "The requested view was not found.");
        var grids = (a.GridIds.Length == 0 ? new FilteredElementCollector(doc, view.Id).OfClass(typeof(Grid)).Cast<Grid>() : a.GridIds.Select(x => doc.GetElement(ElementIdCompat.FromInt64(x))).OfType<Grid>()).ToArray();
        var target = a.Extents.Equals("3D", StringComparison.OrdinalIgnoreCase) ? DatumExtentType.Model : DatumExtentType.ViewSpecific;
        var ends = a.Side.Equals("end1", StringComparison.OrdinalIgnoreCase) ? new[] { DatumEnds.End1 } : a.Side.Equals("end0", StringComparison.OrdinalIgnoreCase) ? new[] { DatumEnds.End0 } : new[] { DatumEnds.End0, DatumEnds.End1 };
        using var transaction = new Transaction(doc, "Modularis MCP - Set Datum Extents"); transaction.Start();
        var changed = 0;
        foreach (var grid in grids) foreach (var end in ends) { grid.SetDatumExtentType(end, view, target); changed++; }
        transaction.Commit();
        return RevitInspectionTools.Success(Id, $"Updated {changed} datum extent(s).", new { viewId = ElementIdCompat.ToInt64(view.Id), count = changed, extents = target.ToString() });
    }
    public IReadOnlyList<ValidationCheckResult> Validate(UIApplication app, BridgeRequest request, BridgeResponse response) { var doc = app.ActiveUIDocument?.Document; var uidoc = app.ActiveUIDocument; var a = JsonSerializer.Deserialize<SetDatumExtentsArguments>(request.ArgumentsJson, Options) ?? new SetDatumExtentsArguments(); var view = doc == null || uidoc == null ? null : a.ViewId.HasValue ? doc.GetElement(ElementIdCompat.FromInt64(a.ViewId.Value)) as View : uidoc.ActiveView; var grids = doc == null || view == null ? Array.Empty<Grid>() : (a.GridIds.Length == 0 ? new FilteredElementCollector(doc, view.Id).OfClass(typeof(Grid)).Cast<Grid>() : a.GridIds.Select(id => doc.GetElement(ElementIdCompat.FromInt64(id))).OfType<Grid>()).ToArray(); var ends = a.Side.Equals("end1", StringComparison.OrdinalIgnoreCase) ? new[] { DatumEnds.End1 } : a.Side.Equals("end0", StringComparison.OrdinalIgnoreCase) ? new[] { DatumEnds.End0 } : new[] { DatumEnds.End0, DatumEnds.End1 }; var expected = a.Extents.Equals("3D", StringComparison.OrdinalIgnoreCase) ? DatumExtentType.Model : DatumExtentType.ViewSpecific; var passed = grids.Length > 0 && view != null && grids.All(grid => ends.All(end => grid.GetDatumExtentTypeInView(end, view) == expected)); return new[] { new ValidationCheckResult { Code = "datum_extents_match", Status = passed ? ValidationStatuses.Passed : ValidationStatuses.Failed, Message = passed ? "All datum extents match the request." : "One or more datum extents do not match, or no grids were found." } }; }
}
