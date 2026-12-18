using System;
using System.Collections.Generic;
using System.ComponentModel;

namespace Modularis.Revit.Mcp.Contracts;

public sealed class SetCropRegionArguments : WriteArgumentsBase
{
    [Description("Plan, section, elevation or drafting view. For 3D views use set_section_box.")] public long ViewId { get; set; }
    public bool? CropActive { get; set; }
    public bool? CropVisible { get; set; }
    [Description("Crop to the bounding box of these elements.")] public List<long>? ElementIds { get; set; }
    [Description("Extra margin around the elements, millimetres. Default 0.")] public double MarginMm { get; set; }
    [Description("Alternative to elementIds: two opposite corners of a box in model coordinates, millimetres.")] public Point3Arguments? Min { get; set; }
    public Point3Arguments? Max { get; set; }
}

public sealed class SetWorksetVisibilityArguments : WriteArgumentsBase
{
    public List<long> ViewIds { get; set; } = new();
    [Description("User workset names. Alternative: allUserWorksets.")] public List<string>? WorksetNames { get; set; }
    public bool AllUserWorksets { get; set; }
    [Description("visible, hidden or use_global.")] public string Visibility { get; set; } = "visible";
}

public sealed class CreateRevisionCloudArguments : WriteArgumentsBase
{
    public long ViewId { get; set; }
    [Description("Closed polygon in millimetres. The points are projected onto the view plane.")] public List<Point3Arguments> Points { get; set; } = new();
    [Description("Revision element ID. Default: the latest revision. It must not be issued.")] public long? RevisionId { get; set; }
}

public sealed class PlaceDetailComponentArguments : WriteArgumentsBase
{
    public long ViewId { get; set; }
    public string? FamilyName { get; set; }
    public string? TypeName { get; set; }
    public long? SymbolId { get; set; }
    [Description("Positions in view coordinates, millimetres. Up to 500.")] public List<Point3Arguments> Points { get; set; } = new();
    public double RotationDeg { get; set; }
}

public sealed class CreateMepFittingArguments : WriteArgumentsBase
{
    [Description("elbow, transition or union (2 elements), tee (3 elements: two along the run, then the branch).")] public string Kind { get; set; } = "elbow";
    [Description("Pipes, ducts, conduits or cable trays whose ends meet.")] public List<long> ElementIds { get; set; } = new();
}

public sealed class ConnectMepElementsArguments : WriteArgumentsBase
{
    public long ElementIdA { get; set; }
    public long ElementIdB { get; set; }
    [Description("Largest allowed gap between the two ends, millimetres. Default 5.")] public double ToleranceMm { get; set; } = 5;
}

public sealed class SetPipeSlopeArguments : WriteArgumentsBase
{
    public List<long> ElementIds { get; set; } = new();
    [Description("Slope in percent, for example 1 for 1 %.")] public double SlopePercent { get; set; }
}

public sealed class CreateCableTrayArguments : WriteArgumentsBase
{
    public Point3Arguments Start { get; set; } = new();
    public Point3Arguments End { get; set; } = new();
    public long? LevelId { get; set; }
    public string? LevelName { get; set; }
    public long? TypeId { get; set; }
    public string? TypeName { get; set; }
    public double? WidthMm { get; set; }
    public double? HeightMm { get; set; }
}

public sealed class CreateConduitArguments : WriteArgumentsBase
{
    public Point3Arguments Start { get; set; } = new();
    public Point3Arguments End { get; set; } = new();
    public long? LevelId { get; set; }
    public string? LevelName { get; set; }
    public long? TypeId { get; set; }
    public string? TypeName { get; set; }
    public double? DiameterMm { get; set; }
}

public sealed class CreateToposolidArguments : WriteArgumentsBase
{
    [Description("Closed boundary polygon in plan, millimetres.")] public List<PlanPointArguments> Boundary { get; set; } = new();
    [Description("Surface points with heights, millimetres. At least 3.")] public List<Point3Arguments> Points { get; set; } = new();
    public long? LevelId { get; set; }
    public string? LevelName { get; set; }
    public long? TypeId { get; set; }
    public string? TypeName { get; set; }
}

public sealed class LinkPointCloudArguments : WriteArgumentsBase
{
    [Description("Absolute path of an .rcp or .rcs file.")] public string Path { get; set; } = "";
    [Description("Placement offset of the cloud origin, millimetres. Default 0.")] public double XMm { get; set; }
    public double YMm { get; set; }
    public double ZMm { get; set; }
    [Description("Rotation about the vertical axis in degrees. Default 0.")] public double RotationDeg { get; set; }
}
