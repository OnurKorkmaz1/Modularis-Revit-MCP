using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Structure;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Modularis.Revit.Mcp.Tools;

internal static class LoadOps
{
    public static double KN(double internalForce) => Math.Round(UnitUtils.ConvertFromInternalUnits(internalForce, UnitTypeId.Kilonewtons), 4);
    public static double KNm(double internalMoment) => Math.Round(UnitUtils.ConvertFromInternalUnits(internalMoment, UnitTypeId.KilonewtonMeters), 4);
    public static double ToInternalKN(double v) => UnitUtils.ConvertToInternalUnits(v, UnitTypeId.Kilonewtons);
    public static double ToInternalKNm(double v) => UnitUtils.ConvertToInternalUnits(v, UnitTypeId.KilonewtonMeters);
}

public sealed class GetStructuralLoadsTool : DirectToolBase<GetStructuralLoadsArguments>
{
    public override string Id => McpProtocol.GetStructuralLoadsToolId;
    public override string Description => McpProtocol.GetStructuralLoadsDescription;

    protected override object Run(UIApplication application, Document document, GetStructuralLoadsArguments a, out string summary)
    {
        var kind = (a.Kind ?? "").Trim().ToLowerInvariant();
        if (kind.Length > 0 && kind is not ("point" or "line" or "area")) throw new ToolException("INVALID_ARGUMENT", "kind must be point, line or area.");
        var hosts = a.HostIds == null || a.HostIds.Count == 0 ? null : new HashSet<long>(a.HostIds);
        var rows = new List<object>();
        var total = 0;
        void Add(string k, Element e, ElementId host, XYZ? force, XYZ? moment)
        {
            if (hosts != null && !hosts.Contains(ToolUtil.L(host))) return;
            total++;
            if (rows.Count >= Math.Clamp(a.MaxItems, 1, 2000)) return;
            var type = document.GetElement(e.GetTypeId())?.Name;
            var nature = e.get_Parameter(BuiltInParameter.LOAD_CASE_NAME)?.AsString() ?? e.get_Parameter(BuiltInParameter.LOAD_USAGE_NAME)?.AsString();
            rows.Add(new
            {
                id = ToolUtil.L(e.Id), kind = k, hostId = ToolUtil.L(host), type, loadCase = nature,
                forceKN = force == null ? null : new { x = LoadOps.KN(force.X), y = LoadOps.KN(force.Y), z = LoadOps.KN(force.Z) },
                momentKNm = moment == null ? null : new { x = LoadOps.KNm(moment.X), y = LoadOps.KNm(moment.Y), z = LoadOps.KNm(moment.Z) }
            });
        }
        if (kind is "" or "point")
            foreach (var l in new FilteredElementCollector(document).OfClass(typeof(PointLoad)).Cast<PointLoad>()) Add("point", l, l.HostElementId, l.ForceVector, l.MomentVector);
        if (kind is "" or "line")
            foreach (var l in new FilteredElementCollector(document).OfClass(typeof(LineLoad)).Cast<LineLoad>()) Add("line", l, l.HostElementId, l.ForceVector1, l.MomentVector1);
        if (kind is "" or "area")
            foreach (var l in new FilteredElementCollector(document).OfClass(typeof(AreaLoad)).Cast<AreaLoad>()) Add("area", l, l.HostElementId, l.ForceVector1, null);
        summary = $"{total} loads.";
        return new { total, listed = rows.Count, loads = rows };
    }
}

public sealed class SetStructuralLoadTool : WriteToolBase<SetStructuralLoadArguments>
{
    public override string Id => McpProtocol.SetStructuralLoadToolId;
    public override string Description => McpProtocol.SetStructuralLoadDescription;
    protected override string Summary => "Structural load created.";

    protected override object Apply(Document document, SetStructuralLoadArguments a)
    {
        var host = document.GetElement(ToolUtil.Eid(a.HostElementId)) ?? throw new ToolException("NOT_FOUND", "hostElementId was not found.");
        var force = new XYZ(LoadOps.ToInternalKN(a.ForceXkN), LoadOps.ToInternalKN(a.ForceYkN), LoadOps.ToInternalKN(a.ForceZkN));
        var moment = new XYZ(LoadOps.ToInternalKNm(a.MomentXkNm), LoadOps.ToInternalKNm(a.MomentYkNm), LoadOps.ToInternalKNm(a.MomentZkNm));
        var kind = (a.Kind ?? "point").Trim().ToLowerInvariant();
        if (kind == "point")
        {
            if (!a.XMm.HasValue || !a.YMm.HasValue || !a.ZMm.HasValue) throw new ToolException("INVALID_ARGUMENT", "Point loads need xMm, yMm and zMm.");
            var type = Pick<PointLoadType>(document, a.LoadTypeName);
            var load = PointLoad.Create(document, host.Id, new XYZ(ToolUtil.Mm(a.XMm.Value), ToolUtil.Mm(a.YMm.Value), ToolUtil.Mm(a.ZMm.Value)), force, moment, type);
            return new { id = ToolUtil.L(load.Id), kind, hostId = a.HostElementId };
        }
        if (kind == "line")
        {
            if (!a.XMm.HasValue || !a.YMm.HasValue || !a.ZMm.HasValue || !a.EndXMm.HasValue || !a.EndYMm.HasValue || !a.EndZMm.HasValue)
                throw new ToolException("INVALID_ARGUMENT", "Line loads need start and end coordinates.");
            var start = new XYZ(ToolUtil.Mm(a.XMm.Value), ToolUtil.Mm(a.YMm.Value), ToolUtil.Mm(a.ZMm.Value));
            var end = new XYZ(ToolUtil.Mm(a.EndXMm.Value), ToolUtil.Mm(a.EndYMm.Value), ToolUtil.Mm(a.EndZMm.Value));
            if (start.DistanceTo(end) < document.Application.ShortCurveTolerance) throw new ToolException("INVALID_ARGUMENT", "The line load is too short.");
            var type = Pick<LineLoadType>(document, a.LoadTypeName);
            var load = LineLoad.Create(document, host.Id, Line.CreateBound(start, end), force, moment, type);
            return new { id = ToolUtil.L(load.Id), kind, hostId = a.HostElementId };
        }
        throw new ToolException("INVALID_ARGUMENT", "kind must be point or line.");
    }

    private static T Pick<T>(Document document, string? name) where T : ElementType
    {
        var all = new FilteredElementCollector(document).OfClass(typeof(T)).Cast<T>().ToList();
        var type = string.IsNullOrWhiteSpace(name) ? all.FirstOrDefault() : all.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));
        return type ?? throw new ToolException("NOT_FOUND", string.IsNullOrWhiteSpace(name) ? "The project has no load symbol of this kind." : $"Load symbol '{name}' was not found.");
    }
}

public sealed class AnalyzeStructuralConnectionsTool : DirectToolBase<AnalyzeStructuralConnectionsArguments>
{
    public override string Id => McpProtocol.AnalyzeStructuralConnectionsToolId;
    public override string Description => McpProtocol.AnalyzeStructuralConnectionsDescription;

    protected override object Run(UIApplication application, Document document, AnalyzeStructuralConnectionsArguments a, out string summary)
    {
        ElementId? levelId = string.IsNullOrWhiteSpace(a.LevelName) ? null : ToolUtil.ResolveLevel(document, null, a.LevelName).Id;
        var handlers = new FilteredElementCollector(document).OfClass(typeof(StructuralConnectionHandler)).Cast<StructuralConnectionHandler>().ToList();
        var connectedFraming = new HashSet<long>();
        var rows = new List<object>();
        foreach (var h in handlers)
        {
            var ids = h.GetConnectedElementIds().ToList();
            foreach (var id in ids) connectedFraming.Add(ToolUtil.L(id));
            if (rows.Count >= Math.Clamp(a.MaxItems, 1, 2000)) continue;
            rows.Add(new
            {
                id = ToolUtil.L(h.Id), type = document.GetElement(h.GetTypeId())?.Name,
                connectedCount = ids.Count,
                connected = ids.Select(i => new { id = ToolUtil.L(i), category = document.GetElement(i)?.Category?.Name }).Take(20).ToList()
            });
        }
        var framing = new FilteredElementCollector(document).OfCategory(BuiltInCategory.OST_StructuralFraming).WhereElementIsNotElementType()
            .Where(e => levelId == null || e.get_Parameter(BuiltInParameter.INSTANCE_REFERENCE_LEVEL_PARAM)?.AsElementId() == levelId).ToList();
        var without = framing.Where(f => !connectedFraming.Contains(ToolUtil.L(f.Id))).ToList();
        summary = $"{handlers.Count} connections, {without.Count} framing members without one.";
        return new
        {
            connectionCount = handlers.Count, framingCount = framing.Count, framingWithoutConnection = without.Count,
            byType = handlers.GroupBy(h => document.GetElement(h.GetTypeId())?.Name ?? "").Select(g => new { type = g.Key, count = g.Count() }).OrderByDescending(x => x.count).ToList(),
            connections = rows,
            framingWithoutConnectionIds = without.Take(200).Select(e => ToolUtil.L(e.Id)).ToList()
        };
    }
}

public sealed class ListRebarTool : DirectToolBase<ListRebarArguments>
{
    public override string Id => McpProtocol.ListRebarToolId;
    public override string Description => McpProtocol.ListRebarDescription;

    protected override object Run(UIApplication application, Document document, ListRebarArguments a, out string summary)
    {
        var hosts = a.HostIds == null || a.HostIds.Count == 0 ? null : new HashSet<long>(a.HostIds);
        ElementId? levelId = string.IsNullOrWhiteSpace(a.LevelName) ? null : ToolUtil.ResolveLevel(document, null, a.LevelName).Id;
        var bars = new FilteredElementCollector(document).OfClass(typeof(Rebar)).Cast<Rebar>().ToList();
        var groups = new Dictionary<long, (int bars, double length, double volume, Dictionary<string, (int n, double len)> byType)>();
        double totalLength = 0, totalVolume = 0; var counted = 0;
        foreach (var r in bars)
        {
            var hostId = r.GetHostId();
            var host = document.GetElement(hostId);
            if (hosts != null && !hosts.Contains(ToolUtil.L(hostId))) continue;
            if (levelId != null && host?.LevelId != levelId && host?.get_Parameter(BuiltInParameter.SCHEDULE_LEVEL_PARAM)?.AsElementId() != levelId) continue;
            var type = document.GetElement(r.GetTypeId());
            var diameter = type?.get_Parameter(BuiltInParameter.REBAR_BAR_DIAMETER)?.AsDouble() ?? 0;
            var quantity = Math.Max(1, r.Quantity);
            var length = r.TotalLength;
            var volume = Math.PI * diameter * diameter / 4.0 * length;
            counted++; totalLength += length; totalVolume += volume;
            var key = ToolUtil.L(hostId);
            groups.TryGetValue(key, out var g);
            g.byType ??= new Dictionary<string, (int, double)>();
            var tn = type?.Name ?? "";
            g.byType.TryGetValue(tn, out var t);
            g.byType[tn] = (t.n + quantity, t.len + length);
            groups[key] = (g.bars + quantity, g.length + length, g.volume + volume, g.byType);
        }
        var rows = groups.OrderByDescending(kv => kv.Value.length).Take(Math.Clamp(a.MaxHosts, 1, 1000)).Select(kv => new
        {
            hostId = kv.Key, hostCategory = document.GetElement(ToolUtil.Eid(kv.Key))?.Category?.Name,
            barCount = kv.Value.bars, totalLengthM = Math.Round(kv.Value.length * 0.3048, 2),
            steelKg = Math.Round(kv.Value.volume * 0.028316846592 * 7850, 1),
            byBarType = kv.Value.byType.Select(b => new { barType = b.Key, count = b.Value.n, lengthM = Math.Round(b.Value.len * 0.3048, 2) }).OrderBy(x => x.barType, StringComparer.OrdinalIgnoreCase).ToList()
        }).ToList();
        summary = $"{counted} rebar sets in {groups.Count} hosts.";
        return new
        {
            rebarSets = counted, hostCount = groups.Count,
            totalLengthM = Math.Round(totalLength * 0.3048, 2), totalSteelKg = Math.Round(totalVolume * 0.028316846592 * 7850, 1),
            note = "Steel mass is estimated from nominal bar diameter and centreline length at 7850 kg/m3. Bar counts include array quantities.",
            hosts = rows
        };
    }
}
