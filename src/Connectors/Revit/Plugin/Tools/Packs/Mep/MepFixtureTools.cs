using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Electrical;
using Autodesk.Revit.DB.Mechanical;
using Autodesk.Revit.DB.Plumbing;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Modularis.Revit.Mcp.Tools;

public sealed class PlaceMepFixturesTool : WriteToolBase<PlaceMepFixturesArguments>
{
    public override string Id => McpProtocol.PlaceMepFixturesToolId;
    public override string Description => McpProtocol.PlaceMepFixturesDescription;
    protected override string Summary => "MEP fixtures placed.";

    private static readonly BuiltInCategory[] Allowed =
    {
        BuiltInCategory.OST_DuctTerminal, BuiltInCategory.OST_LightingFixtures, BuiltInCategory.OST_LightingDevices,
        BuiltInCategory.OST_ElectricalFixtures, BuiltInCategory.OST_ElectricalEquipment, BuiltInCategory.OST_MechanicalEquipment,
        BuiltInCategory.OST_PlumbingFixtures, BuiltInCategory.OST_Sprinklers, BuiltInCategory.OST_FireAlarmDevices,
        BuiltInCategory.OST_DataDevices, BuiltInCategory.OST_CommunicationDevices, BuiltInCategory.OST_SecurityDevices,
        BuiltInCategory.OST_NurseCallDevices, BuiltInCategory.OST_TelephoneDevices
    };

    protected override object Apply(Document document, PlaceMepFixturesArguments a)
    {
        if (a.Points == null || a.Points.Count == 0) throw new ToolException("INVALID_ARGUMENT", "points is required.");
        if (a.Points.Count > 2000) throw new ToolException("INVALID_ARGUMENT", "Too many points.");
        var level = ToolUtil.ResolveLevel(document, a.LevelId, a.LevelName);
        var symbol = ArchSupport.Symbol(document, a.SymbolId, a.FamilyName, a.TypeName, Allowed);
        var placed = new List<long>(); var failed = new List<object>();
        for (var i = 0; i < a.Points.Count; i++)
        {
            var p = a.Points[i];
            try
            {
                var z = level.Elevation + ToolUtil.Mm(p.ElevationMm ?? a.ElevationMm);
                var point = new XYZ(ToolUtil.Mm(p.XMm), ToolUtil.Mm(p.YMm), z);
                var instance = document.Create.NewFamilyInstance(point, symbol, level, Autodesk.Revit.DB.Structure.StructuralType.NonStructural);
                if (Math.Abs(p.RotationDegrees) > 1e-9)
                    ElementTransformUtils.RotateElement(document, instance.Id, Line.CreateBound(point, point + XYZ.BasisZ), p.RotationDegrees * Math.PI / 180.0);
                if (!string.IsNullOrWhiteSpace(p.Mark)) instance.get_Parameter(BuiltInParameter.ALL_MODEL_MARK)?.Set(p.Mark);
                placed.Add(ToolUtil.L(instance.Id));
            }
            catch (Exception ex) { failed.Add(new { index = i, error = ex.Message }); }
        }
        if (placed.Count == 0) throw new ToolException("PLACEMENT_FAILED", "No fixture could be placed. Hosted (face-based, ceiling-based) families need a host and are not supported. " + (failed.FirstOrDefault()?.ToString() ?? ""));
        return new { symbol = $"{symbol.FamilyName}: {symbol.Name}", level = level.Name, placedCount = placed.Count, placedIds = placed.Take(200).ToList(), failed };
    }
}

public sealed class FindMepDisconnectsTool : DirectToolBase<FindMepDisconnectsArguments>
{
    public override string Id => McpProtocol.FindMepDisconnectsToolId;
    public override string Description => McpProtocol.FindMepDisconnectsDescription;

    private static IEnumerable<BuiltInCategory> Cats(string kind) => kind switch
    {
        "ducts" => new[] { BuiltInCategory.OST_DuctCurves, BuiltInCategory.OST_FlexDuctCurves },
        "pipes" => new[] { BuiltInCategory.OST_PipeCurves, BuiltInCategory.OST_FlexPipeCurves },
        "cabletrays" => new[] { BuiltInCategory.OST_CableTray },
        "conduits" => new[] { BuiltInCategory.OST_Conduit },
        "fittings" => new[] { BuiltInCategory.OST_DuctFitting, BuiltInCategory.OST_PipeFitting, BuiltInCategory.OST_CableTrayFitting, BuiltInCategory.OST_ConduitFitting },
        "equipment" => new[] { BuiltInCategory.OST_MechanicalEquipment, BuiltInCategory.OST_ElectricalEquipment },
        "terminals" => new[] { BuiltInCategory.OST_DuctTerminal },
        _ => throw new ToolException("INVALID_ARGUMENT", $"Unknown kind '{kind}'. Use ducts, pipes, cabletrays, conduits, fittings, equipment or terminals.")
    };

    protected override object Run(UIApplication application, Document document, FindMepDisconnectsArguments a, out string summary)
    {
        var kinds = (a.Kinds == null || a.Kinds.Count == 0 ? new List<string> { "ducts", "pipes", "cabletrays", "conduits" } : a.Kinds).Select(k => k.Trim().ToLowerInvariant()).Distinct().ToList();
        ElementId? levelId = string.IsNullOrWhiteSpace(a.LevelName) ? null : ToolUtil.ResolveLevel(document, null, a.LevelName).Id;
        var max = Math.Clamp(a.MaxItems, 1, 2000);
        var open = new List<object>(); var openCount = 0; var elementsWithOpen = 0; var scanned = 0;
        foreach (var kind in kinds)
        {
            foreach (var bic in Cats(kind))
            {
                foreach (var e in new FilteredElementCollector(document).OfCategory(bic).WhereElementIsNotElementType())
                {
                    if (levelId != null && e.LevelId != levelId && e.get_Parameter(BuiltInParameter.RBS_START_LEVEL_PARAM)?.AsElementId() != levelId) continue;
                    scanned++;
                    ConnectorManager? manager = e switch
                    {
                        MEPCurve c => c.ConnectorManager,
                        FamilyInstance fi => fi.MEPModel?.ConnectorManager,
                        _ => null
                    };
                    if (manager == null) continue;
                    var any = false;
                    foreach (Connector c in manager.Connectors)
                    {
                        if (c.IsConnected) continue;
                        if (c.ConnectorType is ConnectorType.Logical or ConnectorType.Curve) continue;
                        any = true; openCount++;
                        if (open.Count < max)
                            open.Add(new
                            {
                                elementId = ToolUtil.L(e.Id), category = e.Category?.Name, kind,
                                domain = c.Domain.ToString(), system = c.MEPSystem?.Name,
                                xMm = Math.Round(UnitCompat.FromInternalLengthToMillimeters(c.Origin.X), 1),
                                yMm = Math.Round(UnitCompat.FromInternalLengthToMillimeters(c.Origin.Y), 1),
                                zMm = Math.Round(UnitCompat.FromInternalLengthToMillimeters(c.Origin.Z), 1)
                            });
                    }
                    if (any) elementsWithOpen++;
                }
            }
        }
        summary = $"{openCount} open connectors on {elementsWithOpen} elements.";
        return new
        {
            scanned, elementsWithOpenConnectors = elementsWithOpen, openConnectors = openCount, listed = open.Count, truncated = openCount > open.Count,
            note = "Open ends are normal at equipment stubs and at route ends; review before treating them as errors.",
            items = open
        };
    }
}

public sealed class SetMepSystemTypeTool : WriteToolBase<SetMepSystemTypeArguments>
{
    public override string Id => McpProtocol.SetMepSystemTypeToolId;
    public override string Description => McpProtocol.SetMepSystemTypeDescription;
    protected override string Summary => "System type changed.";

    protected override object Apply(Document document, SetMepSystemTypeArguments a)
    {
        if (a.ElementIds == null || a.ElementIds.Count == 0) throw new ToolException("INVALID_ARGUMENT", "elementIds is required.");
        if (string.IsNullOrWhiteSpace(a.SystemTypeName)) throw new ToolException("INVALID_ARGUMENT", "systemTypeName is required.");
        var duct = new FilteredElementCollector(document).OfClass(typeof(MechanicalSystemType)).Cast<Element>().FirstOrDefault(x => string.Equals(x.Name, a.SystemTypeName, StringComparison.OrdinalIgnoreCase));
        var pipe = new FilteredElementCollector(document).OfClass(typeof(PipingSystemType)).Cast<Element>().FirstOrDefault(x => string.Equals(x.Name, a.SystemTypeName, StringComparison.OrdinalIgnoreCase));
        if (duct == null && pipe == null) throw new ToolException("NOT_FOUND", $"System type '{a.SystemTypeName}' was not found.");
        int set = 0; var failed = new List<object>();
        foreach (var id in a.ElementIds.Distinct())
        {
            var e = document.GetElement(ToolUtil.Eid(id));
            Parameter? p; ElementId? target;
            if (e is Duct) { p = e.get_Parameter(BuiltInParameter.RBS_DUCT_SYSTEM_TYPE_PARAM); target = duct?.Id; }
            else if (e is Pipe) { p = e.get_Parameter(BuiltInParameter.RBS_PIPING_SYSTEM_TYPE_PARAM); target = pipe?.Id; }
            else { failed.Add(new { id, error = "Only ducts and pipes are supported." }); continue; }
            if (target == null) { failed.Add(new { id, error = "The system type does not match the element domain." }); continue; }
            if (p == null || p.IsReadOnly) { failed.Add(new { id, error = "The system type is read-only here (the element is connected to a system)." }); continue; }
            if (p.Set(target)) set++; else failed.Add(new { id, error = "Revit refused the value." });
        }
        return new { systemType = a.SystemTypeName, set, failedCount = failed.Count, failed = failed.Take(50).ToList() };
    }
}

public sealed class GetSystemInventoryTool : DirectToolBase<GetSystemInventoryArguments>
{
    public override string Id => McpProtocol.GetSystemInventoryToolId;
    public override string Description => McpProtocol.GetSystemInventoryDescription;

    protected override object Run(UIApplication application, Document document, GetSystemInventoryArguments a, out string summary)
    {
        var domain = (a.Domain ?? "").Trim().ToLowerInvariant();
        if (domain.Length > 0 && domain is not ("mechanical" or "piping" or "electrical")) throw new ToolException("INVALID_ARGUMENT", "domain must be mechanical, piping or electrical.");
        var rows = new List<object>();
        void Add(string kind, Element system, string typeName, int elements, double? flow, string? extra)
            => rows.Add(new { id = ToolUtil.L(system.Id), domain = kind, name = system.Name, systemType = typeName, elementCount = elements, flow, extra });
        if (domain is "" or "mechanical")
            foreach (var s in new FilteredElementCollector(document).OfClass(typeof(MechanicalSystem)).Cast<MechanicalSystem>())
                Add("mechanical", s, (document.GetElement(s.GetTypeId()) as Element)?.Name ?? "", s.DuctNetwork?.Size ?? 0, SafeFlow(() => UnitUtils.ConvertFromInternalUnits(s.get_Parameter(BuiltInParameter.RBS_DUCT_FLOW_PARAM)?.AsDouble() ?? 0, UnitTypeId.LitersPerSecond)), "flow in L/s");
        if (domain is "" or "piping")
            foreach (var s in new FilteredElementCollector(document).OfClass(typeof(PipingSystem)).Cast<PipingSystem>())
                Add("piping", s, (document.GetElement(s.GetTypeId()) as Element)?.Name ?? "", s.PipingNetwork?.Size ?? 0, SafeFlow(() => UnitUtils.ConvertFromInternalUnits(s.get_Parameter(BuiltInParameter.RBS_PIPE_FLOW_PARAM)?.AsDouble() ?? 0, UnitTypeId.LitersPerSecond)), "flow in L/s");
        if (domain is "" or "electrical")
            foreach (var s in new FilteredElementCollector(document).OfClass(typeof(ElectricalSystem)).Cast<ElectricalSystem>())
                Add("electrical", s, s.CircuitType.ToString(), s.Elements?.Size ?? 0, SafeFlow(() => s.ApparentLoad), $"panel {s.PanelName}, circuit {s.CircuitNumber}, apparent load in VA");
        var total = rows.Count;
        var max = Math.Clamp(a.MaxSystems, 1, 2000);
        summary = $"{total} systems.";
        return new { systemCount = total, listed = Math.Min(total, max), systems = rows.Take(max).ToList() };
    }

    private static double? SafeFlow(Func<double> f) { try { return Math.Round(f(), 3); } catch { return null; } }
}

public sealed class GetPanelScheduleTool : DirectToolBase<GetPanelScheduleArguments>
{
    public override string Id => McpProtocol.GetPanelScheduleToolId;
    public override string Description => McpProtocol.GetPanelScheduleDescription;

    protected override object Run(UIApplication application, Document document, GetPanelScheduleArguments a, out string summary)
    {
        IEnumerable<FamilyInstance> panels = new FilteredElementCollector(document).OfCategory(BuiltInCategory.OST_ElectricalEquipment).WhereElementIsNotElementType().OfType<FamilyInstance>();
        if (a.PanelId.HasValue) panels = panels.Where(p => ToolUtil.L(p.Id) == a.PanelId.Value);
        else if (!string.IsNullOrWhiteSpace(a.PanelName)) panels = panels.Where(p => (p.get_Parameter(BuiltInParameter.RBS_ELEC_PANEL_NAME)?.AsString() ?? p.Name).IndexOf(a.PanelName, StringComparison.OrdinalIgnoreCase) >= 0);
        var list = new List<object>();
        foreach (var panel in panels.Take(Math.Clamp(a.MaxPanels, 1, 200)))
        {
            List<ElectricalSystem> circuits;
            try { circuits = panel.MEPModel?.GetAssignedElectricalSystems()?.ToList() ?? new List<ElectricalSystem>(); } catch { circuits = new List<ElectricalSystem>(); }
            var rows = circuits.OrderBy(c => SheetOps.Natural(c.CircuitNumber ?? "")).Select(c => new
            {
                circuit = c.CircuitNumber, loadName = c.LoadName, poles = c.PolesNumber,
                voltageV = Math.Round(UnitUtils.ConvertFromInternalUnits(c.Voltage, UnitTypeId.Volts), 1),
                ratingA = Math.Round(UnitUtils.ConvertFromInternalUnits(c.Rating, UnitTypeId.Amperes), 1),
                apparentLoadVA = Math.Round(UnitUtils.ConvertFromInternalUnits(c.ApparentLoad, UnitTypeId.VoltAmperes), 1),
                elementCount = c.Elements?.Size ?? 0
            }).ToList();
            list.Add(new
            {
                panelId = ToolUtil.L(panel.Id), name = panel.get_Parameter(BuiltInParameter.RBS_ELEC_PANEL_NAME)?.AsString() ?? panel.Name,
                circuitCount = rows.Count, totalApparentLoadVA = Math.Round(rows.Sum(r => r.apparentLoadVA), 1), circuits = rows
            });
        }
        var views = new FilteredElementCollector(document).OfClass(typeof(PanelScheduleView)).GetElementCount();
        summary = $"{list.Count} panels.";
        return new { panelCount = list.Count, panelScheduleViews = views, panels = list };
    }
}
