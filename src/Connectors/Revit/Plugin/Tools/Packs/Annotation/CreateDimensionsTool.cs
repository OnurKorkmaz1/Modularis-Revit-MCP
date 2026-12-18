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

public sealed class CreateDimensionsTool : IMcpRevitTool, IMcpRevitSemanticValidator
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.CreateDimensionsToolId; public string Description => McpProtocol.CreateDimensionsDescription;
    public BridgeResponse Execute(UIApplication app, BridgeRequest request)
    {
        var doc = app.ActiveUIDocument?.Document; var uidoc = app.ActiveUIDocument;
        if (doc == null || uidoc == null) return RevitInspectionTools.NoDocument(Id);
        var a = JsonSerializer.Deserialize<CreateDimensionsArguments>(request.ArgumentsJson, Options) ?? new CreateDimensionsArguments();
        var view = a.ViewId.HasValue ? doc.GetElement(ElementIdCompat.FromInt64(a.ViewId.Value)) as View : uidoc.ActiveView;
        if (view == null || a.ElementIds.Length < 2) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "A valid view and at least two element IDs are required.");
        var elements = a.ElementIds.Select(id => doc.GetElement(ElementIdCompat.FromInt64(id))).Where(e => e != null).ToArray();
        if (elements.Length < 2) return BridgeResponse.Failure(Id, "ELEMENT_NOT_FOUND", "At least two referenced elements must exist.");
        var references = new ReferenceArray(); foreach (var element in elements) references.Append(new Reference(element));
        var dimensionType = a.DimensionTypeId.HasValue ? doc.GetElement(ElementIdCompat.FromInt64(a.DimensionTypeId.Value)) as DimensionType : null;
        using var transaction = new Transaction(doc, "Modularis MCP - Create Dimension"); transaction.Start();
        var line = Line.CreateBound(ToPoint(a.StartXMm, a.StartYMm, a.StartZMm), ToPoint(a.EndXMm, a.EndYMm, a.EndZMm));
        var dimension = doc.Create.NewDimension(view, line, references, dimensionType);
        transaction.Commit();
        if (dimension == null) return BridgeResponse.Failure(Id, "CREATE_FAILED", "Revit could not create the dimension from the supplied references.");
        return RevitInspectionTools.Success(Id, "Dimension created.", new { id = ElementIdCompat.ToInt64(dimension.Id), viewId = ElementIdCompat.ToInt64(view.Id), segmentCount = dimension.Segments.Size });
    }
    private static XYZ ToPoint(double x, double y, double z) => new(x / 304.8, y / 304.8, z / 304.8);
    public IReadOnlyList<ValidationCheckResult> Validate(UIApplication app, BridgeRequest request, BridgeResponse response) { var a = JsonSerializer.Deserialize<CreateDimensionsArguments>(request.ArgumentsJson, Options) ?? new CreateDimensionsArguments(); var viewId = a.ViewId ?? (app.ActiveUIDocument == null ? null : ElementIdCompat.ToInt64(app.ActiveUIDocument.ActiveView.Id)); return RevitElementPostconditions.CreatedElements(app.ActiveUIDocument?.Document, response, typeof(Dimension), viewId); }
}
