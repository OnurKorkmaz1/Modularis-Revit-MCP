using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;
using Autodesk.Revit.DB.Mechanical;
using Autodesk.Revit.DB.Plumbing;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

/// <summary>Drops warnings while a stair is committed so a missing railing or similar does not block the edit scope.</summary>
internal sealed class StairsFailureCleaner : IFailuresPreprocessor
{
    public FailureProcessingResult PreprocessFailures(FailuresAccessor accessor)
    {
        foreach (var message in accessor.GetFailureMessages())
            if (message.GetSeverity() == FailureSeverity.Warning) accessor.DeleteWarning(message);
        return FailureProcessingResult.Continue;
    }
}

/// <summary>Straight stair run between two levels. Uses a StairsEditScope, so it does not use WriteToolBase.</summary>
public sealed class CreateStairsTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.CreateStairsToolId;
    public string Description => McpProtocol.CreateStairsDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = RevitInspectionTools.GetDocument(application, Id);
        if (document == null) return RevitInspectionTools.NoDocument(Id);
        CreateStairsArguments a;
        try { a = JsonSerializer.Deserialize<CreateStairsArguments>(request.ArgumentsJson, JsonOptions) ?? new CreateStairsArguments(); }
        catch (JsonException exception) { return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", exception.Message); }

        StairsEditScope? scope = null;
        try
        {
            var baseLevel = ToolUtil.ResolveLevel(document, a.BaseLevelId, a.BaseLevelName);
            var topLevel = ToolUtil.ResolveLevel(document, a.TopLevelId, a.TopLevelName);
            if (topLevel.Elevation <= baseLevel.Elevation + 1e-6) throw new ToolException("INVALID_ARGUMENT", "The top level must be above the base level.");
            if (a.WidthMm <= 0) throw new ToolException("INVALID_ARGUMENT", "widthMm must be positive.");
            var z = baseLevel.Elevation;
            var start = new XYZ(ToolUtil.Mm(a.Start.XMm), ToolUtil.Mm(a.Start.YMm), z);
            var end = new XYZ(ToolUtil.Mm(a.End.XMm), ToolUtil.Mm(a.End.YMm), z);
            if (start.DistanceTo(end) < document.Application.ShortCurveTolerance) throw new ToolException("INVALID_ARGUMENT", "The run is too short.");
            StairsType? type = null;
            if (a.StairsTypeId.HasValue || !string.IsNullOrWhiteSpace(a.StairsTypeName))
                type = ToolUtil.Resolve<StairsType>(document, a.StairsTypeId, a.StairsTypeName, "Stairs type");

            scope = new StairsEditScope(document, "Modularis MCP - " + Id);
            var stairsId = scope.Start(baseLevel.Id, topLevel.Id);
            long runId;
            using (var transaction = new Transaction(document, "Stairs run"))
            {
                transaction.Start();
                if (type != null) (document.GetElement(stairsId) as Stairs)?.ChangeTypeId(type.Id);
                var run = StairsRun.CreateStraightRun(document, stairsId, Line.CreateBound(start, end), StairsRunJustification.Center);
                run.ActualRunWidth = ToolUtil.Mm(a.WidthMm);
                runId = ToolUtil.L(run.Id);
                transaction.Commit();
            }
            if (a.DryRun)
            {
                scope.Cancel();
                scope.Dispose();
                return RevitInspectionTools.Success(Id, "Dry run (cancelled): stairs would be created.", new { baseLevel = baseLevel.Name, topLevel = topLevel.Name });
            }
            scope.Commit(new StairsFailureCleaner());
            scope.Dispose();
            scope = null;
            return RevitInspectionTools.Success(Id, "Stairs created.", new { stairsId = ToolUtil.L(stairsId), runId, baseLevel = baseLevel.Name, topLevel = topLevel.Name });
        }
        catch (ToolException exception)
        {
            Abort(scope);
            return BridgeResponse.Failure(Id, exception.Code, exception.Message);
        }
        catch (Exception exception)
        {
            Abort(scope);
            return BridgeResponse.Failure(Id, "OPERATION_FAILED", exception.Message);
        }
    }

    private static void Abort(StairsEditScope? scope)
    {
        if (scope == null) return;
        try { if (scope.IsActive) scope.Cancel(); } catch (Exception) { }
        try { scope.Dispose(); } catch (Exception) { }
    }
}

public sealed class AlignElementsTool : WriteToolBase<AlignElementsArguments>
{
    public override string Id => McpProtocol.AlignElementsToolId;
    public override string Description => McpProtocol.AlignElementsDescription;
    protected override string Summary => "Elements aligned.";

    private static double Pick(BoundingBoxXYZ box, int axis, string mode)
    {
        double min = axis == 0 ? box.Min.X : axis == 1 ? box.Min.Y : box.Min.Z;
        double max = axis == 0 ? box.Max.X : axis == 1 ? box.Max.Y : box.Max.Z;
        return mode == "min" ? min : mode == "max" ? max : (min + max) / 2.0;
    }

    protected override object Apply(Document document, AlignElementsArguments a)
    {
        var axisName = (a.Axis ?? "x").Trim().ToLowerInvariant();
        var axis = axisName == "x" ? 0 : axisName == "y" ? 1 : axisName == "z" ? 2 : throw new ToolException("INVALID_ARGUMENT", "axis must be x, y or z.");
        var mode = (a.Mode ?? "center").Trim().ToLowerInvariant();
        if (mode != "min" && mode != "max" && mode != "center") throw new ToolException("INVALID_ARGUMENT", "mode must be min, center or max.");
        var elements = ToolUtil.Elements(document, a.ElementIds, 2000);

        double target;
        if (a.ReferenceElementId.HasValue)
        {
            var reference = document.GetElement(ToolUtil.Eid(a.ReferenceElementId.Value)) ?? throw new ToolException("ELEMENT_NOT_FOUND", "Reference element was not found.");
            var box = reference.get_BoundingBox(null) ?? throw new ToolException("INVALID_ARGUMENT", "The reference element has no geometry.");
            target = Pick(box, axis, mode);
        }
        else if (a.ValueMm.HasValue) target = ToolUtil.Mm(a.ValueMm.Value);
        else throw new ToolException("INVALID_ARGUMENT", "Give referenceElementId or valueMm.");

        var moved = 0;
        var skipped = new List<object>();
        foreach (var element in elements)
        {
            if (element.Id.Equals(a.ReferenceElementId.HasValue ? ToolUtil.Eid(a.ReferenceElementId.Value) : ElementId.InvalidElementId)) continue;
            if (element.Pinned) { skipped.Add(new { elementId = ToolUtil.L(element.Id), reason = "pinned" }); continue; }
            var box = element.get_BoundingBox(null);
            if (box == null) { skipped.Add(new { elementId = ToolUtil.L(element.Id), reason = "no geometry" }); continue; }
            var delta = target - Pick(box, axis, mode);
            if (Math.Abs(delta) < 1e-9) continue;
            var vector = axis == 0 ? new XYZ(delta, 0, 0) : axis == 1 ? new XYZ(0, delta, 0) : new XYZ(0, 0, delta);
            ElementTransformUtils.MoveElement(document, element.Id, vector);
            moved++;
        }
        return new { moved, skipped };
    }
}

public sealed class SplitElementTool : WriteToolBase<SplitElementArguments>
{
    public override string Id => McpProtocol.SplitElementToolId;
    public override string Description => McpProtocol.SplitElementDescription;
    protected override string Summary => "Element split.";
    protected override object Apply(Document document, SplitElementArguments a)
    {
        var element = document.GetElement(ToolUtil.Eid(a.ElementId)) ?? throw new ToolException("ELEMENT_NOT_FOUND", "Element was not found.");
        if (element.Pinned) throw new ToolException("ELEMENT_PINNED", "The element is pinned. Unpin it first.");
        if (element.Location is not LocationCurve location || location.Curve is not Line line)
            throw new ToolException("INVALID_ARGUMENT", "Only elements with a straight location line can be split (walls, beams, pipes, ducts).");
        var length = line.Length;
        double ratio;
        if (a.Ratio.HasValue) ratio = a.Ratio.Value;
        else if (a.DistanceMm.HasValue) ratio = ToolUtil.Mm(a.DistanceMm.Value) / length;
        else throw new ToolException("INVALID_ARGUMENT", "Give distanceMm or ratio.");
        var minimum = document.Application.ShortCurveTolerance * 2 / length;
        if (ratio <= minimum || ratio >= 1 - minimum) throw new ToolException("INVALID_ARGUMENT", "The split point is too close to an end of the element.");
        var point = line.Evaluate(ratio, true);

        long newId;
        if (element is Pipe) newId = ToolUtil.L(PlumbingUtils.BreakCurve(document, element.Id, point));
        else if (element is Duct) newId = ToolUtil.L(MechanicalUtils.BreakCurve(document, element.Id, point));
        else if (element is Wall || element is FamilyInstance)
        {
            var start = line.GetEndPoint(0);
            var end = line.GetEndPoint(1);
            var copyId = ElementTransformUtils.CopyElement(document, element.Id, XYZ.Zero).FirstOrDefault() ?? throw new ToolException("OPERATION_FAILED", "The element could not be copied.");
            var copy = document.GetElement(copyId);
            location.Curve = Line.CreateBound(start, point);
            ((LocationCurve)copy.Location).Curve = Line.CreateBound(point, end);
            newId = ToolUtil.L(copyId);
        }
        else throw new ToolException("INVALID_ARGUMENT", "This element type cannot be split.");
        return new { originalId = a.ElementId, newElementId = newId, ratio = Math.Round(ratio, 5) };
    }
}

public sealed class TrimExtendElementsTool : WriteToolBase<TrimExtendElementsArguments>
{
    public override string Id => McpProtocol.TrimExtendElementsToolId;
    public override string Description => McpProtocol.TrimExtendElementsDescription;
    protected override string Summary => "Elements trimmed or extended to their corner.";

    private static Line LineOf(Element element)
    {
        if (element.Pinned) throw new ToolException("ELEMENT_PINNED", $"Element {ToolUtil.L(element.Id)} is pinned.");
        if (element.Location is LocationCurve lc && lc.Curve is Line line) return line;
        throw new ToolException("INVALID_ARGUMENT", $"Element {ToolUtil.L(element.Id)} has no straight location line.");
    }

    private static void Move(Element element, Line line, XYZ corner)
    {
        var start = line.GetEndPoint(0);
        var end = line.GetEndPoint(1);
        var c = new XYZ(corner.X, corner.Y, 0);
        var moveStart = new XYZ(start.X, start.Y, 0).DistanceTo(c) <= new XYZ(end.X, end.Y, 0).DistanceTo(c);
        var newStart = moveStart ? new XYZ(corner.X, corner.Y, start.Z) : start;
        var newEnd = moveStart ? end : new XYZ(corner.X, corner.Y, end.Z);
        ((LocationCurve)element.Location).Curve = Line.CreateBound(newStart, newEnd);
    }

    protected override object Apply(Document document, TrimExtendElementsArguments a)
    {
        if (a.ElementIdA == a.ElementIdB) throw new ToolException("INVALID_ARGUMENT", "Give two different elements.");
        var elementA = document.GetElement(ToolUtil.Eid(a.ElementIdA)) ?? throw new ToolException("ELEMENT_NOT_FOUND", "Element A was not found.");
        var elementB = document.GetElement(ToolUtil.Eid(a.ElementIdB)) ?? throw new ToolException("ELEMENT_NOT_FOUND", "Element B was not found.");
        var lineA = LineOf(elementA);
        var lineB = LineOf(elementB);

        var p = lineA.GetEndPoint(0);
        var r = lineA.GetEndPoint(1) - p;
        var q = lineB.GetEndPoint(0);
        var s = lineB.GetEndPoint(1) - q;
        var denominator = r.X * s.Y - r.Y * s.X;
        if (Math.Abs(denominator) < 1e-9 * Math.Max(1, r.GetLength() * s.GetLength()))
            throw new ToolException("INVALID_ARGUMENT", "The two lines are parallel in plan, so there is no corner.");
        var t = ((q.X - p.X) * s.Y - (q.Y - p.Y) * s.X) / denominator;
        var corner = new XYZ(p.X + t * r.X, p.Y + t * r.Y, 0);

        Move(elementA, lineA, corner);
        Move(elementB, lineB, corner);
        return new
        {
            elementIdA = a.ElementIdA, elementIdB = a.ElementIdB,
            cornerXMm = Math.Round(UnitCompat.FromInternalLengthToMillimeters(corner.X), 2),
            cornerYMm = Math.Round(UnitCompat.FromInternalLengthToMillimeters(corner.Y), 2)
        };
    }
}

public sealed class PinElementsTool : WriteToolBase<PinElementsArguments>
{
    public override string Id => McpProtocol.PinElementsToolId;
    public override string Description => McpProtocol.PinElementsDescription;
    protected override string Summary => "Pin state updated.";
    protected override object Apply(Document document, PinElementsArguments a)
    {
        var elements = ToolUtil.Elements(document, a.ElementIds, 5000);
        var changed = 0;
        var failed = new List<object>();
        foreach (var element in elements)
        {
            try
            {
                if (element.Pinned == a.Pinned) continue;
                element.Pinned = a.Pinned;
                changed++;
            }
            catch (Exception exception) { failed.Add(new { elementId = ToolUtil.L(element.Id), reason = exception.Message }); }
        }
        return new { pinned = a.Pinned, changed, failed };
    }
}
