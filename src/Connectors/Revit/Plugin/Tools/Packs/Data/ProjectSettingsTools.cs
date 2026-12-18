using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Modularis.Revit.Mcp.Tools;

internal static class LocationSupport
{
    public static double ToMm(double internalLength) => Math.Round(UnitCompat.FromInternalLengthToMillimeters(internalLength), 3);

    public static object Point(BasePoint? point)
    {
        if (point == null) return new { found = false };
        return new
        {
            found = true,
            elementId = ToolUtil.L(point.Id),
            isShared = point.IsShared,
            positionMm = new[] { ToMm(point.Position.X), ToMm(point.Position.Y), ToMm(point.Position.Z) },
            sharedPositionMm = new[] { ToMm(point.SharedPosition.X), ToMm(point.SharedPosition.Y), ToMm(point.SharedPosition.Z) }
        };
    }

    public static bool SetLength(Element element, BuiltInParameter parameter, double? millimetres, List<string> changed, string label)
    {
        if (!millimetres.HasValue) return true;
        var p = element.get_Parameter(parameter);
        if (p == null || p.IsReadOnly) throw new ToolException("READ_ONLY", $"{label} cannot be changed here. It may be clipped, so unclip it first.");
        p.Set(ToolUtil.Mm(millimetres.Value));
        changed.Add(label);
        return true;
    }
}

public sealed class GetProjectLocationTool : DirectToolBase<EmptyArguments>
{
    public override string Id => McpProtocol.GetProjectLocationToolId;
    public override string Description => McpProtocol.GetProjectLocationDescription;
    protected override object Run(UIApplication application, Document document, EmptyArguments args, out string summary)
    {
        var site = document.SiteLocation;
        var location = document.ActiveProjectLocation;
        var position = location.GetProjectPosition(XYZ.Zero);
        summary = "Project location read.";
        return new
        {
            site = new
            {
                placeName = site.PlaceName,
                latitudeDeg = Math.Round(site.Latitude * 180.0 / Math.PI, 6),
                longitudeDeg = Math.Round(site.Longitude * 180.0 / Math.PI, 6),
                timeZoneHours = site.TimeZone
            },
            activeLocation = location.Name,
            projectPosition = new
            {
                eastWestMm = LocationSupport.ToMm(position.EastWest),
                northSouthMm = LocationSupport.ToMm(position.NorthSouth),
                elevationMm = LocationSupport.ToMm(position.Elevation),
                angleDeg = Math.Round(position.Angle * 180.0 / Math.PI, 6)
            },
            projectBasePoint = LocationSupport.Point(BasePoint.GetProjectBasePoint(document)),
            surveyPoint = LocationSupport.Point(BasePoint.GetSurveyPoint(document)),
            locations = document.ProjectLocations.Cast<ProjectLocation>().Select(l => l.Name).ToList()
        };
    }
}

public sealed class SetProjectPositionTool : WriteToolBase<SetProjectPositionArguments>
{
    public override string Id => McpProtocol.SetProjectPositionToolId;
    public override string Description => McpProtocol.SetProjectPositionDescription;
    protected override string Summary => "Project position updated.";
    protected override object Apply(Document document, SetProjectPositionArguments a)
    {
        if (!a.EastWestMm.HasValue && !a.NorthSouthMm.HasValue && !a.ElevationMm.HasValue && !a.AngleDeg.HasValue)
            throw new ToolException("INVALID_ARGUMENT", "Give at least one value.");
        var location = document.ActiveProjectLocation;
        var current = location.GetProjectPosition(XYZ.Zero);
        var updated = new ProjectPosition(
            a.EastWestMm.HasValue ? ToolUtil.Mm(a.EastWestMm.Value) : current.EastWest,
            a.NorthSouthMm.HasValue ? ToolUtil.Mm(a.NorthSouthMm.Value) : current.NorthSouth,
            a.ElevationMm.HasValue ? ToolUtil.Mm(a.ElevationMm.Value) : current.Elevation,
            a.AngleDeg.HasValue ? a.AngleDeg.Value * Math.PI / 180.0 : current.Angle);
        location.SetProjectPosition(XYZ.Zero, updated);
        var after = location.GetProjectPosition(XYZ.Zero);
        return new
        {
            eastWestMm = LocationSupport.ToMm(after.EastWest),
            northSouthMm = LocationSupport.ToMm(after.NorthSouth),
            elevationMm = LocationSupport.ToMm(after.Elevation),
            angleDeg = Math.Round(after.Angle * 180.0 / Math.PI, 6)
        };
    }
}

public sealed class SetBasePointTool : WriteToolBase<SetBasePointArguments>
{
    public override string Id => McpProtocol.SetBasePointToolId;
    public override string Description => McpProtocol.SetBasePointDescription;
    protected override string Summary => "Base point updated.";
    protected override object Apply(Document document, SetBasePointArguments a)
    {
        var kind = (a.Kind ?? "project").Trim().ToLowerInvariant();
        BasePoint? point = kind == "project" ? BasePoint.GetProjectBasePoint(document)
            : kind == "survey" ? BasePoint.GetSurveyPoint(document)
            : throw new ToolException("INVALID_ARGUMENT", "kind must be project or survey.");
        if (point == null) throw new ToolException("NOT_FOUND", "The base point was not found in this project.");
        if (!a.EastWestMm.HasValue && !a.NorthSouthMm.HasValue && !a.ElevationMm.HasValue && !a.AngleDeg.HasValue)
            throw new ToolException("INVALID_ARGUMENT", "Give at least one value.");
        var changed = new List<string>();
        LocationSupport.SetLength(point, BuiltInParameter.BASEPOINT_EASTWEST_PARAM, a.EastWestMm, changed, "East/West");
        LocationSupport.SetLength(point, BuiltInParameter.BASEPOINT_NORTHSOUTH_PARAM, a.NorthSouthMm, changed, "North/South");
        LocationSupport.SetLength(point, BuiltInParameter.BASEPOINT_ELEVATION_PARAM, a.ElevationMm, changed, "Elevation");
        if (a.AngleDeg.HasValue)
        {
            if (kind != "project") throw new ToolException("INVALID_ARGUMENT", "angleDeg applies to the project base point only.");
            var angle = point.get_Parameter(BuiltInParameter.BASEPOINT_ANGLETON_PARAM);
            if (angle == null || angle.IsReadOnly) throw new ToolException("READ_ONLY", "The angle cannot be changed here.");
            angle.Set(a.AngleDeg.Value * Math.PI / 180.0);
            changed.Add("Angle to true north");
        }
        return new { kind, changed, point = LocationSupport.Point(point) };
    }
}

public sealed class SetProjectInfoTool : WriteToolBase<SetProjectInfoArguments>
{
    public override string Id => McpProtocol.SetProjectInfoToolId;
    public override string Description => McpProtocol.SetProjectInfoDescription;
    protected override string Summary => "Project information updated.";
    protected override object Apply(Document document, SetProjectInfoArguments a)
    {
        if (a.Values == null || a.Values.Count == 0) throw new ToolException("INVALID_ARGUMENT", "values must not be empty.");
        var info = document.ProjectInformation;
        var updated = new List<string>();
        var missing = new List<string>();
        foreach (var pair in a.Values)
        {
            var key = pair.Key.Trim();
            var done = true;
            switch (key.Replace(" ", "").ToLowerInvariant())
            {
                case "name": case "projectname": info.Name = pair.Value; break;
                case "number": case "projectnumber": info.Number = pair.Value; break;
                case "address": info.Address = pair.Value; break;
                case "clientname": case "client": info.ClientName = pair.Value; break;
                case "status": case "projectstatus": info.Status = pair.Value; break;
                case "issuedate": case "projectissuedate": info.IssueDate = pair.Value; break;
                case "buildingname": info.BuildingName = pair.Value; break;
                case "author": info.Author = pair.Value; break;
                case "organizationname": info.OrganizationName = pair.Value; break;
                case "organizationdescription": info.OrganizationDescription = pair.Value; break;
                default:
                    var parameter = info.LookupParameter(key);
                    if (parameter == null || parameter.IsReadOnly || parameter.StorageType != StorageType.String) done = false;
                    else parameter.Set(pair.Value);
                    break;
            }
            if (done) updated.Add(key); else missing.Add(key);
        }
        if (updated.Count == 0) throw new ToolException("NOT_FOUND", "None of the fields exist or can be written as text: " + string.Join(", ", missing));
        return new { updated, notWritten = missing };
    }
}

public sealed class SetProjectUnitsTool : WriteToolBase<SetProjectUnitsArguments>
{
    public override string Id => McpProtocol.SetProjectUnitsToolId;
    public override string Description => McpProtocol.SetProjectUnitsDescription;
    protected override string Summary => "Project units updated.";

    private static readonly Dictionary<string, ForgeTypeId> Lengths = new()
    {
        ["mm"] = UnitTypeId.Millimeters, ["cm"] = UnitTypeId.Centimeters, ["m"] = UnitTypeId.Meters, ["ft"] = UnitTypeId.Feet, ["in"] = UnitTypeId.Inches
    };
    private static readonly Dictionary<string, ForgeTypeId> Areas = new()
    {
        ["mm2"] = UnitTypeId.SquareMillimeters, ["cm2"] = UnitTypeId.SquareCentimeters, ["m2"] = UnitTypeId.SquareMeters, ["ft2"] = UnitTypeId.SquareFeet
    };
    private static readonly Dictionary<string, ForgeTypeId> Volumes = new()
    {
        ["mm3"] = UnitTypeId.CubicMillimeters, ["cm3"] = UnitTypeId.CubicCentimeters, ["m3"] = UnitTypeId.CubicMeters, ["ft3"] = UnitTypeId.CubicFeet
    };
    private static readonly Dictionary<string, ForgeTypeId> Angles = new() { ["deg"] = UnitTypeId.Degrees };

    protected override object Apply(Document document, SetProjectUnitsArguments a)
    {
        var spec = (a.Spec ?? "length").Trim().ToLowerInvariant();
        var unit = (a.Unit ?? "").Trim().ToLowerInvariant();
        ForgeTypeId specId;
        Dictionary<string, ForgeTypeId> table;
        switch (spec)
        {
            case "length": specId = SpecTypeId.Length; table = Lengths; break;
            case "area": specId = SpecTypeId.Area; table = Areas; break;
            case "volume": specId = SpecTypeId.Volume; table = Volumes; break;
            case "angle": specId = SpecTypeId.Angle; table = Angles; break;
            default: throw new ToolException("INVALID_ARGUMENT", "spec must be length, area, volume or angle.");
        }
        if (!table.TryGetValue(unit, out var unitId))
            throw new ToolException("INVALID_ARGUMENT", $"unit '{a.Unit}' is not valid for {spec}. Use: {string.Join(", ", table.Keys)}.");
        if (a.Accuracy.HasValue && a.Accuracy.Value <= 0) throw new ToolException("INVALID_ARGUMENT", "accuracy must be positive.");

        var units = document.GetUnits();
        var options = new FormatOptions(unitId);
        if (a.Accuracy.HasValue) options.Accuracy = a.Accuracy.Value;
        else options.Accuracy = units.GetFormatOptions(specId).Accuracy;
        units.SetFormatOptions(specId, options);
        document.SetUnits(units);
        return new { spec, unit, accuracy = options.Accuracy };
    }
}
