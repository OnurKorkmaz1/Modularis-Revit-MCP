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

public abstract class AutoDimensionToolBase : IMcpRevitTool, IMcpRevitSemanticValidator
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
    public abstract string Id { get; }
    public abstract string Description { get; }
    protected abstract bool Matches(Element element);
    public BridgeResponse Execute(UIApplication app, BridgeRequest request)
    {
        var doc = app.ActiveUIDocument?.Document; var uidoc = app.ActiveUIDocument;
        if (doc == null || uidoc == null) return RevitInspectionTools.NoDocument(Id);
        var a = JsonSerializer.Deserialize<AutoDimensionArguments>(request.ArgumentsJson, Options) ?? new AutoDimensionArguments(); var view = AnnotationRemainingSupport.GetView(doc, uidoc, a.ViewId);
        if (view == null) return AnnotationRemainingSupport.NoView(Id);
        var targets = a.ElementIds.Length > 0 ? a.ElementIds.Select(x => doc.GetElement(ElementIdCompat.FromInt64(x))).Where(x => x != null).ToArray() : new FilteredElementCollector(doc, view.Id).WhereElementIsNotElementType().Where(Matches).ToArray();
        var usable = targets.Where(x => x != null && AnnotationRemainingSupport.Bounds(x, view) != null).ToArray();
        if (usable.Length < 2) return BridgeResponse.Failure(Id, "INSUFFICIENT_REFERENCES", "At least two visible elements with bounding boxes are required.");
        if (a.DryRun) return RevitInspectionTools.Success(Id, "Dimension layout previewed.", new { dryRun = true, targetCount = usable.Length, targetIds = usable.Select(x => ElementIdCompat.ToInt64(x.Id)).ToArray() });
        var boxes = usable.Select(x => AnnotationRemainingSupport.Bounds(x, view)).ToArray(); var minX = boxes.Min(x => x.Min.X); var maxX = boxes.Max(x => x.Max.X); var minY = boxes.Min(x => x.Min.Y); var maxY = boxes.Max(x => x.Max.Y);
        var vertical = a.Direction.Equals("vertical", StringComparison.OrdinalIgnoreCase); var offset = a.OffsetMm / 304.8; var start = vertical ? new XYZ(minX - offset, minY, 0) : new XYZ(minX, minY - offset, 0); var end = vertical ? new XYZ(minX - offset, maxY, 0) : new XYZ(maxX, minY - offset, 0);
        using var transaction = new Transaction(doc, "Modularis MCP - Auto Dimension"); transaction.Start();
        var references = new ReferenceArray(); foreach (var element in usable) references.Append(new Reference(element));
        var dimension = doc.Create.NewDimension(view, Line.CreateBound(start, end), references); transaction.Commit();
        return RevitInspectionTools.Success(Id, "Automatic dimension created.", new { dimensionId = dimension == null ? 0L : ElementIdCompat.ToInt64(dimension.Id), targetCount = usable.Length, viewId = ElementIdCompat.ToInt64(view.Id) });
    }
    public IReadOnlyList<ValidationCheckResult> Validate(UIApplication app, BridgeRequest request, BridgeResponse response) { var a = JsonSerializer.Deserialize<AutoDimensionArguments>(request.ArgumentsJson, Options) ?? new AutoDimensionArguments(); var viewId = a.ViewId ?? (app.ActiveUIDocument == null ? null : ElementIdCompat.ToInt64(app.ActiveUIDocument.ActiveView.Id)); return RevitElementPostconditions.CreatedElements(app.ActiveUIDocument?.Document, response, typeof(Dimension), viewId); }
}
