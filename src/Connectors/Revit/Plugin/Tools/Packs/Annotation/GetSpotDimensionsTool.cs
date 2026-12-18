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

public sealed class GetSpotDimensionsTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.GetSpotDimensionsToolId; public string Description => McpProtocol.GetSpotDimensionsDescription;
    public BridgeResponse Execute(UIApplication app, BridgeRequest request) { var doc = app.ActiveUIDocument?.Document; var uidoc = app.ActiveUIDocument; if (doc == null || uidoc == null) return RevitInspectionTools.NoDocument(Id); var a = JsonSerializer.Deserialize<GetSpotDimensionsArguments>(request.ArgumentsJson, Options) ?? new GetSpotDimensionsArguments(); var view = a.ViewId.HasValue ? doc.GetElement(ElementIdCompat.FromInt64(a.ViewId.Value)) as View : uidoc.ActiveView; if (view == null) return BridgeResponse.Failure(Id, "VIEW_NOT_FOUND", "The requested view was not found."); var spots = new FilteredElementCollector(doc, view.Id).OfClass(typeof(SpotDimension)).Cast<SpotDimension>().Take(RevitInspectionTools.Limit(a.Limit)).Select(spot => new { id = ElementIdCompat.ToInt64(spot.Id), text = spot.ValueString, origin = RevitInspectionTools.Point(spot.Origin), viewId = ElementIdCompat.ToInt64(spot.OwnerViewId) }).ToArray(); return RevitInspectionTools.Success(Id, $"Returned {spots.Length} spot dimension(s).", new { count = spots.Length, spots }); }
}
