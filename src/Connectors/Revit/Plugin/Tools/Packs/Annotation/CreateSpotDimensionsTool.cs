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

public sealed class CreateSpotDimensionsTool : IMcpRevitTool, IMcpRevitSemanticValidator
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.CreateSpotDimensionsToolId; public string Description => McpProtocol.CreateSpotDimensionsDescription;
    public BridgeResponse Execute(UIApplication app, BridgeRequest request)
    {
        var doc = app.ActiveUIDocument?.Document; var uidoc = app.ActiveUIDocument; if (doc == null || uidoc == null) return RevitInspectionTools.NoDocument(Id); var a = JsonSerializer.Deserialize<CreateSpotDimensionsArguments>(request.ArgumentsJson, Options) ?? new CreateSpotDimensionsArguments(); var view = AnnotationRemainingSupport.GetView(doc, uidoc, a.ViewId); if (view == null || !a.ElementId.HasValue) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "view and elementId are required."); var element = doc.GetElement(ElementIdCompat.FromInt64(a.ElementId.Value)); if (element == null) return BridgeResponse.Failure(Id, "ELEMENT_NOT_FOUND", "The element was not found.");
        using var transaction = new Transaction(doc, "Modularis MCP - Create Spot Dimension"); transaction.Start(); var reference = new Reference(element); var origin = AnnotationRemainingSupport.Point(a.XMm, a.YMm, a.ZMm); var bend = origin + new XYZ(0.5, 0.5, 0); var end = origin + new XYZ(1, 0.5, 0); var spot = doc.Create.NewSpotElevation(view, reference, origin, bend, end, origin, a.AddLeader); transaction.Commit(); return RevitInspectionTools.Success(Id, "Spot dimension created.", new { id = ElementIdCompat.ToInt64(spot.Id), text = spot.ValueString });
    }
    public IReadOnlyList<ValidationCheckResult> Validate(UIApplication app, BridgeRequest request, BridgeResponse response) { var a = JsonSerializer.Deserialize<CreateSpotDimensionsArguments>(request.ArgumentsJson, Options) ?? new CreateSpotDimensionsArguments(); var viewId = a.ViewId ?? (app.ActiveUIDocument == null ? null : ElementIdCompat.ToInt64(app.ActiveUIDocument.ActiveView.Id)); return RevitElementPostconditions.CreatedElements(app.ActiveUIDocument?.Document, response, typeof(SpotDimension), viewId); }
}
