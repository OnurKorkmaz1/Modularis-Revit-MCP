using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Mechanical;
using Autodesk.Revit.DB.Plumbing;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using System;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

public sealed class CreatePipeTool : WriteToolBase<CreatePipeArguments>
{
    public override string Id => McpProtocol.CreatePipeToolId;
    public override string Description => McpProtocol.CreatePipeDescription;
    protected override string Summary => "Pipe created.";
    protected override object Apply(Document document, CreatePipeArguments a)
    {
        var level = ToolUtil.ResolveLevel(document, a.LevelId, a.LevelName);
        var type = ToolUtil.Resolve<PipeType>(document, a.PipeTypeId, a.PipeTypeName, "Pipe type");
        var system = ToolUtil.Resolve<PipingSystemType>(document, a.SystemTypeId, a.SystemTypeName, "Piping system type");
        var start = new XYZ(ToolUtil.Mm(a.StartXMm), ToolUtil.Mm(a.StartYMm), ToolUtil.Mm(a.StartZMm));
        var end = new XYZ(ToolUtil.Mm(a.EndXMm), ToolUtil.Mm(a.EndYMm), ToolUtil.Mm(a.EndZMm));
        if (start.DistanceTo(end) < document.Application.ShortCurveTolerance) throw new ToolException("INVALID_ARGUMENT", "The pipe is too short.");
        var pipe = Pipe.Create(document, system.Id, type.Id, level.Id, start, end);
        if (a.DiameterMm.HasValue) pipe.get_Parameter(BuiltInParameter.RBS_PIPE_DIAMETER_PARAM)?.Set(ToolUtil.Mm(a.DiameterMm.Value));
        return new { pipeId = ToolUtil.L(pipe.Id), type = type.Name, system = system.Name, lengthMm = Math.Round(start.DistanceTo(end) * 304.8, 1) };
    }
}

public sealed class CreateDuctTool : WriteToolBase<CreateDuctArguments>
{
    public override string Id => McpProtocol.CreateDuctToolId;
    public override string Description => McpProtocol.CreateDuctDescription;
    protected override string Summary => "Duct created.";
    protected override object Apply(Document document, CreateDuctArguments a)
    {
        var level = ToolUtil.ResolveLevel(document, a.LevelId, a.LevelName);
        var type = ToolUtil.Resolve<DuctType>(document, a.DuctTypeId, a.DuctTypeName, "Duct type");
        var system = ToolUtil.Resolve<MechanicalSystemType>(document, a.SystemTypeId, a.SystemTypeName, "Mechanical system type");
        var start = new XYZ(ToolUtil.Mm(a.StartXMm), ToolUtil.Mm(a.StartYMm), ToolUtil.Mm(a.StartZMm));
        var end = new XYZ(ToolUtil.Mm(a.EndXMm), ToolUtil.Mm(a.EndYMm), ToolUtil.Mm(a.EndZMm));
        if (start.DistanceTo(end) < document.Application.ShortCurveTolerance) throw new ToolException("INVALID_ARGUMENT", "The duct is too short.");
        var duct = Duct.Create(document, system.Id, type.Id, level.Id, start, end);
        if (a.DiameterMm.HasValue) duct.get_Parameter(BuiltInParameter.RBS_CURVE_DIAMETER_PARAM)?.Set(ToolUtil.Mm(a.DiameterMm.Value));
        if (a.WidthMm.HasValue) duct.get_Parameter(BuiltInParameter.RBS_CURVE_WIDTH_PARAM)?.Set(ToolUtil.Mm(a.WidthMm.Value));
        if (a.HeightMm.HasValue) duct.get_Parameter(BuiltInParameter.RBS_CURVE_HEIGHT_PARAM)?.Set(ToolUtil.Mm(a.HeightMm.Value));
        return new { ductId = ToolUtil.L(duct.Id), type = type.Name, system = system.Name, lengthMm = Math.Round(start.DistanceTo(end) * 304.8, 1) };
    }
}

/// <summary>Lists MEP systems (piping, duct, electrical) with their element counts.</summary>
public sealed class GetMepSystemsTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.GetMepSystemsToolId;
    public string Description => McpProtocol.GetMepSystemsDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = RevitInspectionTools.GetDocument(application, Id);
        if (document == null) return RevitInspectionTools.NoDocument(Id);
        var a = JsonSerializer.Deserialize<GetMepSystemsArguments>(request.ArgumentsJson, JsonOptions) ?? new GetMepSystemsArguments();
        var systems = new FilteredElementCollector(document).OfClass(typeof(Autodesk.Revit.DB.MEPSystem)).Cast<Autodesk.Revit.DB.MEPSystem>()
            .Take(Math.Max(1, a.Limit))
            .Select(s => new
            {
                systemId = ToolUtil.L(s.Id), name = s.Name, kind = s.GetType().Name,
                elementCount = s.Elements?.Size ?? 0,
                baseEquipmentId = s.BaseEquipment != null ? ToolUtil.L(s.BaseEquipment.Id) : (long?)null
            }).ToList();
        return RevitInspectionTools.Success(Id, $"{systems.Count} MEP system(s).", new { count = systems.Count, systems });
    }
}
