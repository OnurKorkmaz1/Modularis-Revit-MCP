using System;
using System.Collections.Generic;
using System.ComponentModel;

namespace Modularis.Revit.Mcp.Contracts;

public sealed class Point3Arguments
{
    [Description("X in millimetres.")] public double XMm { get; set; }
    [Description("Y in millimetres.")] public double YMm { get; set; }
    [Description("Z in millimetres.")] public double ZMm { get; set; }
}

// ---- Tunnel and metro work ----
public sealed class CreateAdaptiveInstanceArguments : WriteArgumentsBase
{
    [Description("Family name of an adaptive component family loaded in the project.")] public string? FamilyName { get; set; }
    [Description("Type name. Optional when the family has one type.")] public string? TypeName { get; set; }
    [Description("Family type (symbol) element ID. Alternative to familyName/typeName.")] public long? SymbolId { get; set; }
    [Description("Placement points in order, one per adaptive placement point of the family, in millimetres.")] public List<Point3Arguments> Points { get; set; } = new();
}

public sealed class CreateOpeningArguments : WriteArgumentsBase
{
    [Description("wall (rectangular, two corners), floor (sketch profile in a floor, roof or ceiling) or shaft (between two levels).")] public string Kind { get; set; } = "wall";
    [Description("Host element ID for wall and floor openings.")] public long? HostId { get; set; }
    [Description("Wall opening: the two opposite corners in millimetres.")] public List<Point3Arguments>? Corners { get; set; }
    [Description("Floor and shaft openings: closed polygon in millimetres.")] public List<Point3Arguments>? Profile { get; set; }
    [Description("Floor opening: cut perpendicular to the face (default true).")] public bool? Perpendicular { get; set; }
    public long? BaseLevelId { get; set; }
    public string? BaseLevelName { get; set; }
    public long? TopLevelId { get; set; }
    public string? TopLevelName { get; set; }
}

public sealed class CreateReferencePlaneArguments : WriteArgumentsBase
{
    public Point3Arguments BubbleEnd { get; set; } = new();
    public Point3Arguments FreeEnd { get; set; } = new();
    [Description("Direction that sets the plane orientation (cut vector). Default 0,0,1 (vertical plane).")] public Point3Arguments? CutVector { get; set; }
    [Description("Plan view that shows the plane. Default: the first plan view.")] public long? ViewId { get; set; }
    public string? Name { get; set; }
}

public sealed class ModelLineSegmentArguments
{
    public Point3Arguments Start { get; set; } = new();
    public Point3Arguments End { get; set; } = new();
    [Description("A point on the arc between start and end. Omit for a straight line.")] public Point3Arguments? Mid { get; set; }
}

public sealed class CreateModelLinesArguments : WriteArgumentsBase
{
    [Description("Lines or arcs in millimetres. Up to 500.")] public List<ModelLineSegmentArguments> Segments { get; set; } = new();
}

public sealed class CreateWorkPlaneArguments : WriteArgumentsBase
{
    public Point3Arguments Origin { get; set; } = new();
    [Description("Plane normal. Default 0,0,1.")] public Point3Arguments? Normal { get; set; }
    public string? Name { get; set; }
}

// ---- Model elements ----
public sealed class CreateRoofArguments : WriteArgumentsBase
{
    [Description("Closed footprint polygon in plan, millimetres.")] public List<PlanPointArguments> Profile { get; set; } = new();
    public long? LevelId { get; set; }
    public string? LevelName { get; set; }
    public long? RoofTypeId { get; set; }
    public string? RoofTypeName { get; set; }
    [Description("Slope in degrees on every edge. 0 makes a flat roof.")] public double SlopeDeg { get; set; }
}

public sealed class CreateCeilingArguments : WriteArgumentsBase
{
    [Description("Closed plan polygon in millimetres.")] public List<PlanPointArguments> Profile { get; set; } = new();
    public long? LevelId { get; set; }
    public string? LevelName { get; set; }
    public long? CeilingTypeId { get; set; }
    public string? CeilingTypeName { get; set; }
    [Description("Height above the level in millimetres.")] public double HeightMm { get; set; } = 2700;
}

public sealed class CreateStairsArguments : WriteArgumentsBase
{
    public long? BaseLevelId { get; set; }
    public string? BaseLevelName { get; set; }
    public long? TopLevelId { get; set; }
    public string? TopLevelName { get; set; }
    [Description("Start of the run centre line in plan, millimetres.")] public PlanPointArguments Start { get; set; } = new();
    public PlanPointArguments End { get; set; } = new();
    [Description("Run width in millimetres. Default 1200.")] public double WidthMm { get; set; } = 1200;
    public long? StairsTypeId { get; set; }
    public string? StairsTypeName { get; set; }
}

public sealed class CreateRailingArguments : WriteArgumentsBase
{
    [Description("Railing path as a continuous polyline in millimetres (at least 2 points).")] public List<Point3Arguments> Path { get; set; } = new();
    public long? LevelId { get; set; }
    public string? LevelName { get; set; }
    public long? RailingTypeId { get; set; }
    public string? RailingTypeName { get; set; }
}

public sealed class CreateTopographyArguments : WriteArgumentsBase
{
    [Description("Surface points in millimetres (at least 3).")] public List<Point3Arguments> Points { get; set; } = new();
}

// ---- Editing ----
public sealed class AlignElementsArguments : WriteArgumentsBase
{
    public List<long> ElementIds { get; set; } = new();
    [Description("x, y or z.")] public string Axis { get; set; } = "x";
    [Description("Which part of the bounding box to align: min, center or max. Default center.")] public string? Mode { get; set; }
    [Description("Align to this element's bounding box (same mode). Alternative: valueMm.")] public long? ReferenceElementId { get; set; }
    [Description("Align to this coordinate in millimetres.")] public double? ValueMm { get; set; }
}

public sealed class SplitElementArguments : WriteArgumentsBase
{
    public long ElementId { get; set; }
    [Description("Split distance from the start of the element in millimetres. Alternative: ratio.")] public double? DistanceMm { get; set; }
    [Description("Split position as a ratio between 0 and 1 from the start.")] public double? Ratio { get; set; }
}

public sealed class TrimExtendElementsArguments : WriteArgumentsBase
{
    [Description("First straight element (wall, beam) with a location line.")] public long ElementIdA { get; set; }
    public long ElementIdB { get; set; }
}

public sealed class PinElementsArguments : WriteArgumentsBase
{
    public List<long> ElementIds { get; set; } = new();
    [Description("true pins, false unpins.")] public bool Pinned { get; set; } = true;
}

// ---- Project settings and coordinates ----
public sealed class SetProjectPositionArguments : WriteArgumentsBase
{
    [Description("Shared coordinates of the project origin, millimetres. Omitted values stay unchanged.")] public double? EastWestMm { get; set; }
    public double? NorthSouthMm { get; set; }
    public double? ElevationMm { get; set; }
    [Description("Angle to true north in degrees.")] public double? AngleDeg { get; set; }
}

public sealed class SetBasePointArguments : WriteArgumentsBase
{
    [Description("project or survey.")] public string Kind { get; set; } = "project";
    public double? EastWestMm { get; set; }
    public double? NorthSouthMm { get; set; }
    public double? ElevationMm { get; set; }
    [Description("Angle to true north in degrees (project base point only).")] public double? AngleDeg { get; set; }
}

public sealed class SetProjectInfoArguments : WriteArgumentsBase
{
    [Description("Field name and value, for example Name, Number, Address, ClientName, Status, IssueDate, BuildingName, Author or any project information parameter.")]
    public Dictionary<string, string> Values { get; set; } = new();
}

public sealed class SetProjectUnitsArguments : WriteArgumentsBase
{
    [Description("length, area, volume or angle.")] public string Spec { get; set; } = "length";
    [Description("length: mm, cm, m, ft, in. area: mm2, cm2, m2, ft2. volume: mm3, cm3, m3, ft3. angle: deg.")] public string Unit { get; set; } = "mm";
    [Description("Rounding, for example 0.01. Default: unchanged.")] public double? Accuracy { get; set; }
}

// ---- Links and worksharing ----
public sealed class AddRevitLinkArguments : WriteArgumentsBase
{
    [Description("Absolute path of the .rvt file.")] public string Path { get; set; } = "";
    [Description("Also place an instance at the project origin. Default true.")] public bool? PlaceInstance { get; set; }
}

public sealed class LinkCadArguments : WriteArgumentsBase
{
    [Description("Absolute path of the .dwg or .dxf file.")] public string Path { get; set; } = "";
    [Description("Plan view that receives the link. Default: the first plan view.")] public long? ViewId { get; set; }
    [Description("Link only in this view. Default false.")] public bool ThisViewOnly { get; set; }
    [Description("Move the CAD by this X offset in millimetres after linking (after the rotation). Default 0.")] public double OriginXMm { get; set; }
    [Description("Move the CAD by this Y offset in millimetres after linking. Default 0.")] public double OriginYMm { get; set; }
    [Description("Rotate the CAD about the project origin by this angle in degrees (counter-clockwise) before the move. Default 0.")] public double RotationDeg { get; set; }
}

public sealed class ManageLinkArguments
{
    [Description("load, unload or reload.")] public string Action { get; set; } = "reload";
    [Description("Revit link type element ID. Alternative: name.")] public long? LinkTypeId { get; set; }
    public string? Name { get; set; }
}

public sealed class LinkIfcArguments
{
    [Description("Absolute path of the .ifc file.")] public string IfcPath { get; set; } = "";
    [Description("Absolute path of the .rvt file Revit creates from the IFC.")] public string RvtPath { get; set; } = "";
    public bool Recreate { get; set; }
    [Description("Also place an instance at the project origin. Default true.")] public bool? PlaceInstance { get; set; }
}

public sealed class SyncWithCentralArguments
{
    public string? Comment { get; set; }
    [Description("Compact the central file.")] public bool Compact { get; set; }
    [Description("Relinquish all elements and worksets afterwards. Default true.")] public bool? Relinquish { get; set; }
    [Description("Save the local file afterwards. Default true.")] public bool? SaveLocal { get; set; }
}

public sealed class CreateWorksetArguments : WriteArgumentsBase
{
    public string Name { get; set; } = "";
}

public sealed class ResolveWarningsArguments : WriteArgumentsBase
{
    [Description("delete_duplicates (identical instances) or join_overlapping (overlapping walls, floors, beams).")] public string Action { get; set; } = "delete_duplicates";
    [Description("Only warnings whose text contains this. Default depends on the action.")] public string? Contains { get; set; }
    [Description("Maximum warnings to handle. Default 200.")] public int Limit { get; set; } = 200;
}

// ---- Views ----
public sealed class CreateCalloutArguments : WriteArgumentsBase
{
    public long ParentViewId { get; set; }
    public Point3Arguments Corner1 { get; set; } = new();
    public Point3Arguments Corner2 { get; set; } = new();
    public string? Name { get; set; }
}

public sealed class CreateDraftingViewArguments : WriteArgumentsBase
{
    public string? Name { get; set; }
    [Description("Scale denominator, for example 50 for 1:50.")] public int? Scale { get; set; }
}

public sealed class CreateLegendArguments : WriteArgumentsBase
{
    public string? Name { get; set; }
}

public sealed class CreateElevationViewArguments : WriteArgumentsBase
{
    [Description("Plan view the elevation marker is placed in.")] public long PlanViewId { get; set; }
    public Point3Arguments Point { get; set; } = new();
    [Description("Directions to create: 0 to 3 (the four sides of the marker). Default 0.")] public List<int>? Directions { get; set; }
    public int Scale { get; set; } = 100;
    public string? Name { get; set; }
}

public sealed class ApplyColorSchemeArguments : WriteArgumentsBase
{
    public long ViewId { get; set; }
    [Description("Category the scheme colours, default OST_Rooms.")] public string? Category { get; set; }
    public string SchemeName { get; set; } = "";
}

public sealed class ApplyScopeBoxArguments : WriteArgumentsBase
{
    public List<long> ViewIds { get; set; } = new();
    public long? ScopeBoxId { get; set; }
    public string? ScopeBoxName { get; set; }
}
