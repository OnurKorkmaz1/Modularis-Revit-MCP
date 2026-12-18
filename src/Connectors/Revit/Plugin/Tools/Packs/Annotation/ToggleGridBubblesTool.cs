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

public sealed class ToggleGridBubblesTool : IMcpRevitTool, IMcpRevitStatefulSemanticValidator
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.ToggleGridBubblesToolId; public string Description => McpProtocol.ToggleGridBubblesDescription;
    public BridgeResponse Execute(UIApplication app, BridgeRequest request)
    {
        var doc = app.ActiveUIDocument?.Document; var uidoc = app.ActiveUIDocument;
        if (doc == null || uidoc == null) return RevitInspectionTools.NoDocument(Id);
        var a = JsonSerializer.Deserialize<ToggleGridBubblesArguments>(request.ArgumentsJson, Options) ?? new ToggleGridBubblesArguments();
        var view = a.ViewId.HasValue ? doc.GetElement(ElementIdCompat.FromInt64(a.ViewId.Value)) as View : uidoc.ActiveView;
        if (view == null) return BridgeResponse.Failure(Id, "VIEW_NOT_FOUND", "The requested view was not found.");
        var grids = (a.GridIds.Length == 0 ? new FilteredElementCollector(doc, view.Id).OfClass(typeof(Grid)).Cast<Grid>() : a.GridIds.Select(x => doc.GetElement(ElementIdCompat.FromInt64(x))).OfType<Grid>()).ToArray();
        if (grids.Length == 0) return RevitInspectionTools.Success(Id, "No grids found in the view.", new { count = 0 });
        var state = a.State.ToLowerInvariant(); var both = a.Side.Equals("both", StringComparison.OrdinalIgnoreCase);
        using var transaction = new Transaction(doc, "Modularis MCP - Toggle Grid Bubbles"); transaction.Start();
        var changed = new List<object>();
        foreach (var grid in grids)
        {
            foreach (var end in both ? new[] { DatumEnds.End0, DatumEnds.End1 } : new[] { a.Side.Equals("end1", StringComparison.OrdinalIgnoreCase) ? DatumEnds.End1 : DatumEnds.End0 })
            {
                var visible = grid.IsBubbleVisibleInView(end, view);
                var target = state == "show" || state == "hide" ? state == "show" : !visible;
                if (target && !visible) grid.ShowBubbleInView(end, view);
                if (!target && visible) grid.HideBubbleInView(end, view);
                changed.Add(new { gridId = ElementIdCompat.ToInt64(grid.Id), end = end.ToString(), before = visible, after = target });
            }
        }
        transaction.Commit();
        return RevitInspectionTools.Success(Id, $"Updated {changed.Count} grid bubble state(s).", new { viewId = ElementIdCompat.ToInt64(view.Id), changed });
    }
    public object? CaptureBefore(UIApplication app, BridgeRequest request) { var doc = app.ActiveUIDocument?.Document; var uidoc = app.ActiveUIDocument; if (doc == null || uidoc == null) return new Dictionary<string, bool>(); var a = JsonSerializer.Deserialize<ToggleGridBubblesArguments>(request.ArgumentsJson, Options) ?? new ToggleGridBubblesArguments(); var view = a.ViewId.HasValue ? doc.GetElement(ElementIdCompat.FromInt64(a.ViewId.Value)) as View : uidoc.ActiveView; if (view == null) return new Dictionary<string, bool>(); var grids = (a.GridIds.Length == 0 ? new FilteredElementCollector(doc, view.Id).OfClass(typeof(Grid)).Cast<Grid>() : a.GridIds.Select(id => doc.GetElement(ElementIdCompat.FromInt64(id))).OfType<Grid>()).ToArray(); return grids.SelectMany(grid => Ends(a.Side).Select(end => new { key = Key(grid, end), value = grid.IsBubbleVisibleInView(end, view) })).ToDictionary(item => item.key, item => item.value); }
    public IReadOnlyList<ValidationCheckResult> ValidateAfter(UIApplication app, BridgeRequest request, BridgeResponse response, object? beforeState) { var before = beforeState as Dictionary<string, bool> ?? new Dictionary<string, bool>(); var doc = app.ActiveUIDocument?.Document; var uidoc = app.ActiveUIDocument; var a = JsonSerializer.Deserialize<ToggleGridBubblesArguments>(request.ArgumentsJson, Options) ?? new ToggleGridBubblesArguments(); var view = doc == null || uidoc == null ? null : a.ViewId.HasValue ? doc.GetElement(ElementIdCompat.FromInt64(a.ViewId.Value)) as View : uidoc.ActiveView; var passed = before.Count > 0 && view != null && before.All(item => { var parts = item.Key.Split(':'); var grid = doc!.GetElement(ElementIdCompat.FromInt64(long.Parse(parts[0]))) as Grid; var end = parts[1] == nameof(DatumEnds.End1) ? DatumEnds.End1 : DatumEnds.End0; var expected = a.State.Equals("show", StringComparison.OrdinalIgnoreCase) || a.State.Equals("hide", StringComparison.OrdinalIgnoreCase) ? a.State.Equals("show", StringComparison.OrdinalIgnoreCase) : !item.Value; return grid != null && grid.IsBubbleVisibleInView(end, view) == expected; }); return new[] { Check("grid_bubble_state_matches", passed, passed ? "All grid bubble states match the request." : "One or more grid bubble states do not match the request, or no grids were captured.") }; }
    private static DatumEnds[] Ends(string side) => side.Equals("both", StringComparison.OrdinalIgnoreCase) ? new[] { DatumEnds.End0, DatumEnds.End1 } : new[] { side.Equals("end1", StringComparison.OrdinalIgnoreCase) ? DatumEnds.End1 : DatumEnds.End0 };
    private static string Key(Grid grid, DatumEnds end) => $"{ElementIdCompat.ToInt64(grid.Id)}:{end}";
    private static ValidationCheckResult Check(string code, bool passed, string message) => new() { Code = code, Status = passed ? ValidationStatuses.Passed : ValidationStatuses.Failed, Message = message };
}
