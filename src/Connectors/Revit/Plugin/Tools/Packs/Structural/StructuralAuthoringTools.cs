using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Structure;
using Modularis.Revit.Mcp.Contracts;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Modularis.Revit.Mcp.Tools;

public sealed class CreateStructuralElementTool : WriteToolBase<CreateStructuralElementArguments>
{
    public override string Id => McpProtocol.CreateStructuralElementToolId;
    public override string Description => McpProtocol.CreateStructuralElementDescription;
    protected override string Summary => "Structural element created.";
    protected override object Apply(Document document, CreateStructuralElementArguments a)
    {
        var kind = (a.Kind ?? "column").Trim().ToLowerInvariant();
        var category = kind switch
        {
            "column" => BuiltInCategory.OST_StructuralColumns,
            "beam" => BuiltInCategory.OST_StructuralFraming,
            "foundation" => BuiltInCategory.OST_StructuralFoundation,
            _ => throw new ToolException("INVALID_ARGUMENT", "kind must be column, beam or foundation.")
        };
        var symbol = a.SymbolId.HasValue
            ? document.GetElement(ToolUtil.Eid(a.SymbolId.Value)) as FamilySymbol
            : new FilteredElementCollector(document).OfCategory(category).WhereElementIsElementType().Cast<FamilySymbol>()
                .FirstOrDefault(s => string.Equals(s.Name, a.SymbolName, StringComparison.OrdinalIgnoreCase) || string.Equals(s.FamilyName + ": " + s.Name, a.SymbolName, StringComparison.OrdinalIgnoreCase));
        if (symbol == null) throw new ToolException("TYPE_NOT_FOUND", $"No {kind} family type found. Give a valid symbolId or symbolName.");
        var level = ToolUtil.ResolveLevel(document, a.LevelId, a.LevelName);
        if (!symbol.IsActive) symbol.Activate();

        var start = new XYZ(ToolUtil.Mm(a.XMm), ToolUtil.Mm(a.YMm), ToolUtil.Mm(a.ZMm));
        FamilyInstance instance;
        if (kind == "beam")
        {
            var end = new XYZ(ToolUtil.Mm(a.EndXMm), ToolUtil.Mm(a.EndYMm), ToolUtil.Mm(a.EndZMm));
            if (start.DistanceTo(end) < document.Application.ShortCurveTolerance) throw new ToolException("INVALID_ARGUMENT", "The beam is too short.");
            instance = document.Create.NewFamilyInstance(Line.CreateBound(start, end), symbol, level, StructuralType.Beam);
        }
        else
        {
            instance = document.Create.NewFamilyInstance(start, symbol, level, kind == "column" ? StructuralType.Column : StructuralType.Footing);
            if (kind == "column" && a.TopLevelId.HasValue)
                instance.get_Parameter(BuiltInParameter.FAMILY_TOP_LEVEL_PARAM)?.Set(ToolUtil.Eid(a.TopLevelId.Value));
        }
        return new { elementId = ToolUtil.L(instance.Id), kind, type = symbol.Name, level = level.Name };
    }
}

public sealed class CreateRebarTool : WriteToolBase<CreateRebarArguments>
{
    public override string Id => McpProtocol.CreateRebarToolId;
    public override string Description => McpProtocol.CreateRebarDescription;
    protected override string Summary => "Rebar created.";
    protected override object Apply(Document document, CreateRebarArguments a)
    {
        if (a.Points == null || a.Points.Count < 2) throw new ToolException("INVALID_ARGUMENT", "points needs at least 2 points.");
        var host = document.GetElement(ToolUtil.Eid(a.HostId)) ?? throw new ToolException("ELEMENT_NOT_FOUND", $"Host {a.HostId} was not found.");
        var barType = ToolUtil.Resolve<RebarBarType>(document, a.BarTypeId, a.BarTypeName, "Rebar bar type");
        var curves = new List<Curve>();
        for (var i = 0; i < a.Points.Count - 1; i++)
        {
            var p = a.Points[i]; var q = a.Points[i + 1];
            curves.Add(Line.CreateBound(new XYZ(ToolUtil.Mm(p.XMm), ToolUtil.Mm(p.YMm), ToolUtil.Mm(p.ZMm)), new XYZ(ToolUtil.Mm(q.XMm), ToolUtil.Mm(q.YMm), ToolUtil.Mm(q.ZMm))));
        }
        var normal = new XYZ(a.NormalX, a.NormalY, a.NormalZ);
        if (normal.IsZeroLength()) throw new ToolException("INVALID_ARGUMENT", "The bar plane normal is zero.");
#if REVIT2026_OR_GREATER
        var rebar = Rebar.CreateFromCurves(document, RebarStyle.Standard, barType, host, normal.Normalize(), curves, new BarTerminationsData(document), true, true);
#else
        var rebar = Rebar.CreateFromCurves(document, RebarStyle.Standard, barType, null, null, host, normal.Normalize(), curves,
            RebarHookOrientation.Right, RebarHookOrientation.Right, true, true);
#endif
        if (rebar == null) throw new ToolException("CREATE_FAILED", "Revit did not create the rebar. Check that the curves lie inside the host.");
        return new { elementId = ToolUtil.L(rebar.Id), barType = barType.Name, segments = curves.Count };
    }
}
