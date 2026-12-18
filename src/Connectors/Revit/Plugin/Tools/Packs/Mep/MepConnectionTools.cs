using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Electrical;
using Autodesk.Revit.DB.Plumbing;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Modularis.Revit.Mcp.Tools;

internal static class MepSupport
{
    public static List<Connector> Connectors(Element element)
    {
        ConnectorSet? set = element switch
        {
            MEPCurve curve => curve.ConnectorManager?.Connectors,
            FamilyInstance instance => instance.MEPModel?.ConnectorManager?.Connectors,
            _ => null
        };
        if (set == null) throw new ToolException("INVALID_ARGUMENT", $"Element {ToolUtil.L(element.Id)} is not a pipe, duct, conduit, cable tray or MEP family.");
        return set.Cast<Connector>().Where(c => c.ConnectorType == ConnectorType.End).ToList();
    }

    /// <summary>Closest pair of free connectors of two elements.</summary>
    public static (Connector A, Connector B, double Gap) Closest(Element first, Element second)
    {
        var a = Connectors(first).Where(c => !c.IsConnected).ToList();
        var b = Connectors(second).Where(c => !c.IsConnected).ToList();
        if (a.Count == 0 || b.Count == 0) throw new ToolException("NO_FREE_CONNECTOR", "One of the elements has no free connector end.");
        (Connector A, Connector B, double Gap)? best = null;
        foreach (var ca in a) foreach (var cb in b)
        {
            var gap = ca.Origin.DistanceTo(cb.Origin);
            if (best == null || gap < best.Value.Gap) best = (ca, cb, gap);
        }
        return best!.Value;
    }

    public static Element Get(Document document, long id) =>
        document.GetElement(ToolUtil.Eid(id)) ?? throw new ToolException("ELEMENT_NOT_FOUND", $"Element {id} was not found.");

    public static T Type<T>(Document document, long? id, string? name, string what) where T : Element => SiteSupport.Pick<T>(document, id, name, what);
}

public sealed class CreateMepFittingTool : WriteToolBase<CreateMepFittingArguments>
{
    public override string Id => McpProtocol.CreateMepFittingToolId;
    public override string Description => McpProtocol.CreateMepFittingDescription;
    protected override string Summary => "Fitting created.";
    protected override object Apply(Document document, CreateMepFittingArguments a)
    {
        var kind = (a.Kind ?? "").Trim().ToLowerInvariant();
        var need = kind == "tee" ? 3 : (kind == "elbow" || kind == "transition" || kind == "union") ? 2 : throw new ToolException("INVALID_ARGUMENT", "kind must be elbow, transition, union or tee.");
        if (a.ElementIds == null || a.ElementIds.Distinct().Count() != need) throw new ToolException("INVALID_ARGUMENT", $"A {kind} needs exactly {need} different elements.");
        var elements = a.ElementIds.Select(id => MepSupport.Get(document, id)).ToList();
        var (c1, c2, gap) = MepSupport.Closest(elements[0], elements[1]);
        FamilyInstance fitting;
        switch (kind)
        {
            case "elbow": fitting = document.Create.NewElbowFitting(c1, c2); break;
            case "transition": fitting = document.Create.NewTransitionFitting(c1, c2); break;
            case "union": fitting = document.Create.NewUnionFitting(c1, c2); break;
            default:
            {
                var middle = (c1.Origin + c2.Origin) / 2;
                var free = MepSupport.Connectors(elements[2]).Where(c => !c.IsConnected).OrderBy(c => c.Origin.DistanceTo(middle)).FirstOrDefault()
                    ?? throw new ToolException("NO_FREE_CONNECTOR", "The branch element has no free connector end.");
                fitting = document.Create.NewTeeFitting(c1, c2, free);
                break;
            }
        }
        return new { fittingId = ToolUtil.L(fitting.Id), kind, family = fitting.Symbol.FamilyName, type = fitting.Symbol.Name, endGapMm = Math.Round(UnitCompat.FromInternalLengthToMillimeters(gap), 2) };
    }
}

public sealed class ConnectMepElementsTool : WriteToolBase<ConnectMepElementsArguments>
{
    public override string Id => McpProtocol.ConnectMepElementsToolId;
    public override string Description => McpProtocol.ConnectMepElementsDescription;
    protected override string Summary => "Elements connected.";
    protected override object Apply(Document document, ConnectMepElementsArguments a)
    {
        if (a.ElementIdA == a.ElementIdB) throw new ToolException("INVALID_ARGUMENT", "Give two different elements.");
        var first = MepSupport.Get(document, a.ElementIdA);
        var second = MepSupport.Get(document, a.ElementIdB);
        var (c1, c2, gap) = MepSupport.Closest(first, second);
        if (gap > ToolUtil.Mm(a.ToleranceMm)) throw new ToolException("TOO_FAR", $"The closest ends are {Math.Round(UnitCompat.FromInternalLengthToMillimeters(gap), 1)} mm apart (limit {a.ToleranceMm} mm).");
        if (c1.Domain != c2.Domain) throw new ToolException("INVALID_ARGUMENT", "The two connectors belong to different systems (domains).");
        c1.ConnectTo(c2);
        return new { elementIdA = a.ElementIdA, elementIdB = a.ElementIdB, domain = c1.Domain.ToString(), gapMm = Math.Round(UnitCompat.FromInternalLengthToMillimeters(gap), 2) };
    }
}

public sealed class SetPipeSlopeTool : WriteToolBase<SetPipeSlopeArguments>
{
    public override string Id => McpProtocol.SetPipeSlopeToolId;
    public override string Description => McpProtocol.SetPipeSlopeDescription;
    protected override string Summary => "Pipe slope set.";
    protected override object Apply(Document document, SetPipeSlopeArguments a)
    {
        if (Math.Abs(a.SlopePercent) > 100) throw new ToolException("INVALID_ARGUMENT", "slopePercent must be between -100 and 100.");
        var pipes = ToolUtil.Elements(document, a.ElementIds, 2000);
        var changed = 0;
        var failed = new List<object>();
        foreach (var element in pipes)
        {
            if (element is not Pipe pipe) { failed.Add(new { elementId = ToolUtil.L(element.Id), reason = "not a pipe" }); continue; }
            var p = pipe.get_Parameter(BuiltInParameter.RBS_PIPE_SLOPE);
            if (p == null || p.IsReadOnly) { failed.Add(new { elementId = ToolUtil.L(pipe.Id), reason = "the slope parameter is read-only" }); continue; }
            try { if (p.Set(a.SlopePercent / 100.0)) changed++; else failed.Add(new { elementId = ToolUtil.L(pipe.Id), reason = "Revit refused the slope" }); }
            catch (Exception exception) { failed.Add(new { elementId = ToolUtil.L(pipe.Id), reason = exception.Message.Split('\n')[0] }); }
        }
        if (changed == 0) throw new ToolException("NOTHING_CHANGED", "No pipe was changed. " + (failed.Count > 0 ? failed[0].ToString() : ""));
        return new { slopePercent = a.SlopePercent, changed, failed };
    }
}

public sealed class CreateCableTrayTool : WriteToolBase<CreateCableTrayArguments>
{
    public override string Id => McpProtocol.CreateCableTrayToolId;
    public override string Description => McpProtocol.CreateCableTrayDescription;
    protected override string Summary => "Cable tray created.";
    protected override object Apply(Document document, CreateCableTrayArguments a)
    {
        var start = SiteSupport.P(a.Start); var end = SiteSupport.P(a.End);
        if (start.DistanceTo(end) < document.Application.ShortCurveTolerance) throw new ToolException("INVALID_ARGUMENT", "The run is too short.");
        var level = ToolUtil.ResolveLevel(document, a.LevelId, a.LevelName);
        var type = MepSupport.Type<CableTrayType>(document, a.TypeId, a.TypeName, "Cable tray type");
        var tray = CableTray.Create(document, type.Id, start, end, level.Id);
        if (a.WidthMm.HasValue) tray.get_Parameter(BuiltInParameter.RBS_CABLETRAY_WIDTH_PARAM)?.Set(ToolUtil.Mm(a.WidthMm.Value));
        if (a.HeightMm.HasValue) tray.get_Parameter(BuiltInParameter.RBS_CABLETRAY_HEIGHT_PARAM)?.Set(ToolUtil.Mm(a.HeightMm.Value));
        return new { cableTrayId = ToolUtil.L(tray.Id), type = type.Name, level = level.Name };
    }
}

public sealed class CreateConduitTool : WriteToolBase<CreateConduitArguments>
{
    public override string Id => McpProtocol.CreateConduitToolId;
    public override string Description => McpProtocol.CreateConduitDescription;
    protected override string Summary => "Conduit created.";
    protected override object Apply(Document document, CreateConduitArguments a)
    {
        var start = SiteSupport.P(a.Start); var end = SiteSupport.P(a.End);
        if (start.DistanceTo(end) < document.Application.ShortCurveTolerance) throw new ToolException("INVALID_ARGUMENT", "The run is too short.");
        var level = ToolUtil.ResolveLevel(document, a.LevelId, a.LevelName);
        var type = MepSupport.Type<ConduitType>(document, a.TypeId, a.TypeName, "Conduit type");
        var conduit = Conduit.Create(document, type.Id, start, end, level.Id);
        if (a.DiameterMm.HasValue) conduit.get_Parameter(BuiltInParameter.RBS_CONDUIT_DIAMETER_PARAM)?.Set(ToolUtil.Mm(a.DiameterMm.Value));
        return new { conduitId = ToolUtil.L(conduit.Id), type = type.Name, level = level.Name };
    }
}
