using Autodesk.Revit.DB;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Modularis.Revit.Mcp.Tools;

internal static class CurtainSupport
{
    public static (Wall Wall, CurtainGrid Grid, Curve Curve, double BaseZ, double Height) Resolve(Document document, long wallId)
    {
        var wall = document.GetElement(ToolUtil.Eid(wallId)) as Wall ?? throw new ToolException("NOT_FOUND", $"Wall {wallId} was not found.");
        var grid = wall.CurtainGrid ?? throw new ToolException("INVALID_ARGUMENT", $"Wall {wallId} is not a curtain wall.");
        if (wall.Location is not LocationCurve location) throw new ToolException("INVALID_ARGUMENT", "The curtain wall has no location line.");
        var box = wall.get_BoundingBox(null) ?? throw new ToolException("OPERATION_FAILED", "The curtain wall has no geometry.");
        return (wall, grid, location.Curve, box.Min.Z, box.Max.Z - box.Min.Z);
    }

    public static bool IsVertical(Curve curve)
    {
        var d = curve.GetEndPoint(1) - curve.GetEndPoint(0);
        return Math.Abs(d.Z) > Math.Sqrt(d.X * d.X + d.Y * d.Y);
    }

    public static double DistanceAlong(Curve wallCurve, XYZ point)
    {
        var projected = wallCurve.Project(point);
        if (projected == null) return 0;
        return wallCurve.ComputeNormalizedParameter(projected.Parameter) * wallCurve.Length;
    }

    public static List<double> Positions(IEnumerable<double>? explicitMm, double? everyMm, double limitMm, string what)
    {
        var list = new List<double>();
        if (explicitMm != null) list.AddRange(explicitMm);
        if (everyMm.HasValue)
        {
            if (everyMm.Value < 50) throw new ToolException("INVALID_ARGUMENT", $"{what} spacing must be at least 50 mm.");
            if (limitMm / everyMm.Value > 500) throw new ToolException("INVALID_ARGUMENT", $"{what} spacing would create more than 500 lines.");
            for (var p = everyMm.Value; p < limitMm - 1; p += everyMm.Value) list.Add(p);
        }
        var sorted = list.Where(p => p > 1 && p < limitMm - 1).OrderBy(p => p).ToList();
        var result = new List<double>();
        foreach (var p in sorted) if (result.Count == 0 || p - result[^1] > 1) result.Add(p);
        return result;
    }

    public static string TypeName(Document document, ElementId id)
    {
        var type = document.GetElement(id) as ElementType;
        return type == null ? "" : (type.FamilyName.Length > 0 ? type.FamilyName + ": " : "") + type.Name;
    }

    public static ElementType? PanelType(Document document, long? id, string? name)
    {
        if (id.HasValue) return document.GetElement(ToolUtil.Eid(id.Value)) as ElementType;
        if (string.IsNullOrWhiteSpace(name)) return null;
        var panelCategory = (int)BuiltInCategory.OST_CurtainWallPanels;
        var symbol = new FilteredElementCollector(document).OfClass(typeof(FamilySymbol)).Cast<FamilySymbol>()
            .Where(s => s.Category != null && (int)ToolUtil.L(s.Category.Id) == panelCategory)
            .FirstOrDefault(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase) || string.Equals(s.FamilyName + ": " + s.Name, name, StringComparison.OrdinalIgnoreCase));
        if (symbol != null) { if (!symbol.IsActive) { symbol.Activate(); document.Regenerate(); } return symbol; }
        return new FilteredElementCollector(document).OfClass(typeof(WallType)).Cast<WallType>()
            .FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));
    }
}

public sealed class GetCurtainGridTool : DirectToolBase<GetCurtainGridArguments>
{
    public override string Id => McpProtocol.GetCurtainGridToolId;
    public override string Description => McpProtocol.GetCurtainGridDescription;

    protected override object Run(Autodesk.Revit.UI.UIApplication application, Document document, GetCurtainGridArguments a, out string summary)
    {
        var (wall, grid, curve, baseZ, height) = CurtainSupport.Resolve(document, a.WallId);
        double Mmv(double feet) => Math.Round(UnitCompat.FromInternalLengthToMillimeters(feet), 1);

        var lines = new List<(bool Vertical, double PositionMm)>();
        foreach (var id in grid.GetUGridLineIds().Concat(grid.GetVGridLineIds()))
        {
            if (document.GetElement(id) is not CurtainGridLine line) continue;
            var full = line.FullCurve;
            var vertical = CurtainSupport.IsVertical(full);
            var position = vertical ? CurtainSupport.DistanceAlong(curve, full.GetEndPoint(0)) : full.GetEndPoint(0).Z - baseZ;
            lines.Add((vertical, Mmv(position)));
        }

        var panels = new List<object>();
        var panelTypes = new Dictionary<string, int>();
        foreach (var id in grid.GetPanelIds())
        {
            var element = document.GetElement(id);
            if (element == null) continue;
            var typeName = CurtainSupport.TypeName(document, element.GetTypeId());
            panelTypes[typeName] = panelTypes.TryGetValue(typeName, out var n) ? n + 1 : 1;
            var box = element.get_BoundingBox(null);
            double? w = null, h = null;
            if (box != null)
            {
                w = Mmv(Math.Sqrt(Math.Pow(box.Max.X - box.Min.X, 2) + Math.Pow(box.Max.Y - box.Min.Y, 2)));
                h = Mmv(box.Max.Z - box.Min.Z);
            }
            if (panels.Count < 300) panels.Add(new { id = ToolUtil.L(id), type = typeName, approxWidthMm = w, approxHeightMm = h, isSystemPanel = element is Wall });
        }

        var mullionTypes = new Dictionary<string, int>();
        foreach (var id in grid.GetMullionIds())
        {
            var element = document.GetElement(id);
            if (element == null) continue;
            var name = CurtainSupport.TypeName(document, element.GetTypeId());
            mullionTypes[name] = mullionTypes.TryGetValue(name, out var n) ? n + 1 : 1;
        }

        summary = $"{grid.NumPanels} panels.";
        return new
        {
            wallId = a.WallId, wallType = wall.Name,
            lengthM = Math.Round(UnitCompat.FromInternalLengthToMillimeters(curve.Length) / 1000.0, 3),
            heightM = Math.Round(UnitCompat.FromInternalLengthToMillimeters(height) / 1000.0, 3),
            verticalLinesMm = lines.Where(l => l.Vertical).Select(l => l.PositionMm).OrderBy(p => p).ToList(),
            horizontalLinesMm = lines.Where(l => !l.Vertical).Select(l => l.PositionMm).OrderBy(p => p).ToList(),
            panelCount = grid.NumPanels, panelTypes, mullionCount = grid.GetMullionIds().Count, mullionTypes,
            panels, panelsTruncated = grid.NumPanels > panels.Count,
            note = "Panel sizes come from bounding boxes and are approximate."
        };
    }
}

public sealed class EditCurtainGridTool : WriteToolBase<EditCurtainGridArguments>
{
    public override string Id => McpProtocol.EditCurtainGridToolId;
    public override string Description => McpProtocol.EditCurtainGridDescription;
    protected override string Summary => "Curtain grid edited.";

    protected override object Apply(Document document, EditCurtainGridArguments a)
    {
        var (wall, grid, curve, baseZ, height) = CurtainSupport.Resolve(document, a.WallId);
        var lengthMm = UnitCompat.FromInternalLengthToMillimeters(curve.Length);
        var heightMm = UnitCompat.FromInternalLengthToMillimeters(height);
        var vertical = CurtainSupport.Positions(a.VerticalLinesMm, a.VerticalEveryMm, lengthMm, "Vertical");
        var horizontal = CurtainSupport.Positions(a.HorizontalLinesMm, a.HorizontalEveryMm, heightMm, "Horizontal");

        MullionType? mullionType = null;
        if (a.MullionTypeId.HasValue || !string.IsNullOrWhiteSpace(a.MullionTypeName))
            mullionType = ToolUtil.Resolve<MullionType>(document, a.MullionTypeId, a.MullionTypeName, "Mullion type");
        ElementType? panelType = null;
        if (a.PanelTypeId.HasValue || !string.IsNullOrWhiteSpace(a.PanelTypeName))
            panelType = CurtainSupport.PanelType(document, a.PanelTypeId, a.PanelTypeName) ?? throw new ToolException("NOT_FOUND", "Panel type was not found. Use a curtain panel family type or a basic wall type.");
        if (!a.ClearGrid && vertical.Count == 0 && horizontal.Count == 0 && mullionType == null && panelType == null)
            throw new ToolException("INVALID_ARGUMENT", "Nothing to do. Give grid line positions or spacing, a mullion type, a panel type or clearGrid.");

        var removed = 0;
        var notRemoved = 0;
        if (a.ClearGrid)
        {
            foreach (var id in grid.GetUGridLineIds().Concat(grid.GetVGridLineIds()).ToList())
            {
                if (document.GetElement(id) == null) continue;
                try { document.Delete(id); removed++; } catch { notRemoved++; }
            }
            document.Regenerate();
        }

        var skipped = new List<string>();
        var addedVertical = 0; var addedHorizontal = 0;
        bool? uIsVertical = null;
        CurtainGridLine? Add(bool wantVertical, XYZ position)
        {
            var useU = uIsVertical.HasValue ? wantVertical == uIsVertical.Value : true;
            var line = grid.AddGridLine(useU, position, false);
            if (line == null) return null;
            var isVertical = CurtainSupport.IsVertical(line.FullCurve);
            if (!uIsVertical.HasValue) uIsVertical = useU == isVertical;
            if (isVertical == wantVertical) return line;
            // The first guess of the U/V direction was wrong: remove the line and add it in the other direction.
            document.Delete(line.Id);
            return grid.AddGridLine(!useU, position, false);
        }

        foreach (var u in vertical)
        {
            try
            {
                var along = UnitCompat.FromMillimetersToInternalLength(u) / curve.Length;
                var p = curve.Evaluate(along, true);
                if (Add(true, new XYZ(p.X, p.Y, baseZ + height / 2)) != null) addedVertical++;
            }
            catch (Exception exception) { skipped.Add($"vertical {u:0} mm: {exception.Message}"); }
        }
        foreach (var v in horizontal)
        {
            try
            {
                var p = curve.Evaluate(0.5, true);
                if (Add(false, new XYZ(p.X, p.Y, baseZ + UnitCompat.FromMillimetersToInternalLength(v))) != null) addedHorizontal++;
            }
            catch (Exception exception) { skipped.Add($"horizontal {v:0} mm: {exception.Message}"); }
        }
        if (addedVertical + addedHorizontal > 0) document.Regenerate();

        var mullionsAdded = 0;
        if (mullionType != null)
        {
            foreach (var id in grid.GetUGridLineIds().Concat(grid.GetVGridLineIds()).ToList())
            {
                if (document.GetElement(id) is not CurtainGridLine line) continue;
                foreach (Curve segment in line.ExistingSegmentCurves)
                {
                    try { line.AddMullions(segment, mullionType, true); mullionsAdded++; }
                    catch { /* the segment already has a mullion */ }
                }
            }
        }

        var panelsChanged = 0;
        if (panelType != null)
        {
            var wanted = a.PanelIds != null && a.PanelIds.Count > 0 ? new HashSet<long>(a.PanelIds) : null;
            foreach (var id in grid.GetPanelIds().ToList())
            {
                if (wanted != null && !wanted.Contains(ToolUtil.L(id))) continue;
                var element = document.GetElement(id);
                try
                {
                    if (element is Panel panel) { grid.ChangePanelType(panel, panelType); panelsChanged++; }
                    else if (element != null && panelType is WallType) { element.ChangeTypeId(panelType.Id); panelsChanged++; }
                    else skipped.Add($"panel {ToolUtil.L(id)}: cannot take this panel type");
                }
                catch (Exception exception) { skipped.Add($"panel {ToolUtil.L(id)}: {exception.Message}"); }
            }
        }

        return new
        {
            wallId = a.WallId, removedGridLines = removed, gridLinesNotRemoved = notRemoved,
            verticalLinesAdded = addedVertical, horizontalLinesAdded = addedHorizontal,
            mullionsAdded, panelsChanged, panelCount = grid.NumPanels,
            skipped = skipped.Count == 0 ? null : skipped
        };
    }
}
