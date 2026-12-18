using Autodesk.Revit.DB;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Modularis.Revit.Mcp.Tools;

public sealed class CreateMassTool : WriteToolBase<CreateMassArguments>
{
    public override string Id => McpProtocol.CreateMassToolId;
    public override string Description => McpProtocol.CreateMassDescription;
    protected override string Summary => "Mass created.";

    protected override object Apply(Document document, CreateMassArguments a)
    {
        if (a.HeightMm <= 0) throw new ToolException("INVALID_ARGUMENT", "heightMm must be positive.");
        var level = ToolUtil.ResolveLevel(document, a.LevelId, a.LevelName);
        var z = level.Elevation + ToolUtil.Mm(a.BaseOffsetMm);
        var polygon = ArchSupport.Polygon(a.Profile, z, "profile");
        var loop = new CurveLoop();
        foreach (var edge in ArchSupport.Edges(polygon, document)) loop.Append(edge);
        var solid = GeometryCreationUtilities.CreateExtrusionGeometry(new List<CurveLoop> { loop }, XYZ.BasisZ, ToolUtil.Mm(a.HeightMm));
        var shape = DirectShape.CreateElement(document, new ElementId(BuiltInCategory.OST_Mass));
        shape.SetShape(new List<GeometryObject> { solid });
        if (!string.IsNullOrWhiteSpace(a.Name)) shape.SetName(a.Name!);
        return new
        {
            massId = ToolUtil.L(shape.Id), name = a.Name, level = level.Name,
            volumeM3 = Math.Round(solid.Volume * 0.028316846592, 3),
            surfaceAreaM2 = Math.Round(solid.SurfaceArea * ArchSupport.SqFtToM2, 3),
            heightMm = a.HeightMm,
            note = "The mass is a direct shape in the Mass category. Mass floors need a mass family instance."
        };
    }
}

public sealed class SetSunSettingsTool : WriteToolBase<SetSunSettingsArguments>
{
    public override string Id => McpProtocol.SetSunSettingsToolId;
    public override string Description => McpProtocol.SetSunSettingsDescription;
    protected override string Summary => "Sun settings changed.";

    protected override object Apply(Document document, SetSunSettingsArguments a)
    {
        var view = a.ViewId.HasValue ? document.GetElement(ToolUtil.Eid(a.ViewId.Value)) as View : document.ActiveView;
        if (view == null) throw new ToolException("NOT_FOUND", "The view was not found.");
        var settings = view.SunAndShadowSettings ?? throw new ToolException("INVALID_ARGUMENT", $"View '{view.Name}' has no sun and shadow settings. Use a 3D view or a plan, elevation or section view.");
        if (string.IsNullOrWhiteSpace(a.Mode) && a.DateTime == null && a.EndDateTime == null && !a.AzimuthDegrees.HasValue && !a.AltitudeDegrees.HasValue)
            throw new ToolException("INVALID_ARGUMENT", "Nothing to change.");
        if (!string.IsNullOrWhiteSpace(a.Mode))
        {
            if (!Enum.TryParse<SunAndShadowType>(a.Mode.Trim(), true, out var mode))
                throw new ToolException("INVALID_ARGUMENT", "mode must be StillImage, SingleDay, MultiDay or LightingAnalysis.");
            settings.SunAndShadowType = mode;
        }
        if (a.DateTime != null) settings.StartDateAndTime = Parse(a.DateTime, "dateTime");
        if (a.EndDateTime != null) settings.EndDateAndTime = Parse(a.EndDateTime, "endDateTime");
        if (a.AzimuthDegrees.HasValue) settings.Azimuth = a.AzimuthDegrees.Value * Math.PI / 180.0;
        if (a.AltitudeDegrees.HasValue) settings.Altitude = a.AltitudeDegrees.Value * Math.PI / 180.0;
        return new
        {
            viewId = ToolUtil.L(view.Id), view = view.Name, mode = settings.SunAndShadowType.ToString(),
            start = settings.StartDateAndTime.ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture),
            end = settings.EndDateAndTime.ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture),
            azimuthDegrees = Math.Round(settings.Azimuth * 180 / Math.PI, 2), altitudeDegrees = Math.Round(settings.Altitude * 180 / Math.PI, 2)
        };
    }

    private static DateTime Parse(string text, string name)
    {
        if (!DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var value))
            throw new ToolException("INVALID_ARGUMENT", $"{name} must look like 2026-06-21T14:00.");
        return value;
    }
}
