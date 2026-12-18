using System;
using System.Collections.Generic;
using System.ComponentModel;

namespace Modularis.Revit.Mcp.Contracts;

// ---- Doors and windows ----
public sealed class DoorWindowItemArguments
{
    [Description("Host wall ElementId.")] public long HostWallId { get; set; }
    [Description("Distance of the opening centre from the wall start along its location line, in millimetres. Use this or fraction.")] public double? DistanceMm { get; set; }
    [Description("Position along the wall as 0..1 (0.5 = middle). Default 0.5 when distanceMm is not given.")] public double? Fraction { get; set; }
    public long? SymbolId { get; set; }
    [Description("Family name of the door or window.")] public string? FamilyName { get; set; }
    public string? TypeName { get; set; }
    [Description("Sill height above the wall base level in millimetres. Windows usually need it; doors normally keep 0.")] public double? SillHeightMm { get; set; }
    public bool FlipHand { get; set; }
    public bool FlipFacing { get; set; }
    [Description("Mark parameter value.")] public string? Mark { get; set; }
}

public sealed class PlaceDoorsWindowsArguments : WriteArgumentsBase
{
    [Description("Doors and windows to place, up to 500.")] public List<DoorWindowItemArguments> Items { get; set; } = new();
}

public sealed class FlipDoorsWindowsArguments : WriteArgumentsBase
{
    [Description("ElementIds of the doors or windows.")] public List<long> ElementIds { get; set; } = new();
    [Description("Flip the hand (swing side).")] public bool FlipHand { get; set; }
    [Description("Flip the facing (swing direction, inside/outside).")] public bool FlipFacing { get; set; }
}

public sealed class NumberDoorsWindowsArguments : WriteArgumentsBase
{
    [Description("Doors, Windows or Both. Default Both.")] public string? Category { get; set; }
    public long? LevelId { get; set; }
    [Description("Only number elements of this level. Default: all levels.")] public string? LevelName { get; set; }
    [Description("Number exactly these elements instead of a level or category scan.")] public List<long>? ElementIds { get; set; }
    [Description("Text before the number, for example D- or W-.")] public string? Prefix { get; set; }
    [Description("First number. Default 1.")] public int StartNumber { get; set; } = 1;
    [Description("Minimum digits, zero padded. Default 2.")] public int Digits { get; set; } = 2;
    [Description("x (left to right), y (bottom to top), clockwise (around the centre of the set, starting at north) or room (room number + letter: 101A, 101B). Default x.")] public string? Order { get; set; }
    [Description("Parameter that receives the number. Default Mark.")] public string? ParameterName { get; set; }
    [Description("Leave elements that already have a value untouched. Default false.")] public bool OnlyEmpty { get; set; }
}

// ---- Rooms and areas ----
public sealed class RoomSeparationSegmentArguments
{
    public double StartXMm { get; set; }
    public double StartYMm { get; set; }
    public double EndXMm { get; set; }
    public double EndYMm { get; set; }
}

public sealed class CreateRoomSeparationLinesArguments : WriteArgumentsBase
{
    public long? LevelId { get; set; }
    public string? LevelName { get; set; }
    [Description("Plan view that receives the lines. Default: the floor plan of the level.")] public long? ViewId { get; set; }
    [Description("Straight separation lines in plan, millimetres.")] public List<RoomSeparationSegmentArguments>? Segments { get; set; }
    [Description("Closed polygon in plan, millimetres. One line per edge.")] public List<PlanPointArguments>? Polygon { get; set; }
}

public sealed class NumberRoomsArguments : WriteArgumentsBase
{
    public long? LevelId { get; set; }
    [Description("Only number rooms of this level. Default: all levels.")] public string? LevelName { get; set; }
    [Description("Number exactly these rooms.")] public List<long>? ElementIds { get; set; }
    public string? Prefix { get; set; }
    [Description("First number. Default 1.")] public int StartNumber { get; set; } = 1;
    [Description("Minimum digits, zero padded. Default 3.")] public int Digits { get; set; } = 3;
    [Description("x, y or clockwise as in number_doors_windows. Default x.")] public string? Order { get; set; }
    [Description("Skip rooms that already have a number. Default false.")] public bool OnlyEmpty { get; set; }
}

public sealed class AreaItemArguments
{
    [Description("Closed polygon of the area in plan, millimetres (at least 3 points).")] public List<PlanPointArguments> Boundary { get; set; } = new();
    public string? Name { get; set; }
    public string? Number { get; set; }
    [Description("Draw area boundary lines along the polygon. Default true. Turn off when walls or existing boundary lines already enclose the area.")] public bool DrawBoundaryLines { get; set; } = true;
}

public sealed class CreateAreasArguments : WriteArgumentsBase
{
    public long? AreaSchemeId { get; set; }
    [Description("Area scheme, for example Gross Building. Default: the first scheme of the project.")] public string? AreaSchemeName { get; set; }
    public long? LevelId { get; set; }
    public string? LevelName { get; set; }
    [Description("Areas to create, up to 200. The area plan of the scheme and level is created when it does not exist.")] public List<AreaItemArguments> Areas { get; set; } = new();
}

public sealed class GetAreasArguments
{
    public long? AreaSchemeId { get; set; }
    public string? AreaSchemeName { get; set; }
    public long? LevelId { get; set; }
    public string? LevelName { get; set; }
    [Description("Maximum areas listed. Totals always cover all matching areas. Default 200.")] public int MaxItems { get; set; } = 200;
}

// ---- Curtain walls ----
public sealed class GetCurtainGridArguments
{
    [Description("ElementId of the curtain wall.")] public long WallId { get; set; }
}

public sealed class EditCurtainGridArguments : WriteArgumentsBase
{
    [Description("ElementId of the curtain wall.")] public long WallId { get; set; }
    [Description("Delete the existing grid lines first (best effort; lines defined by the wall layout stay). Default false.")] public bool ClearGrid { get; set; }
    [Description("Vertical grid lines at these distances from the wall start, millimetres.")] public List<double>? VerticalLinesMm { get; set; }
    [Description("Horizontal grid lines at these heights above the wall base, millimetres.")] public List<double>? HorizontalLinesMm { get; set; }
    [Description("Add vertical grid lines at this spacing along the wall, millimetres. Combined with verticalLinesMm.")] public double? VerticalEveryMm { get; set; }
    [Description("Add horizontal grid lines at this spacing in height, millimetres. Combined with horizontalLinesMm.")] public double? HorizontalEveryMm { get; set; }
    [Description("Add mullions of this type on every grid line segment that has none.")] public string? MullionTypeName { get; set; }
    public long? MullionTypeId { get; set; }
    [Description("Panel type (a curtain panel family type or a basic wall type) to apply.")] public string? PanelTypeName { get; set; }
    public long? PanelTypeId { get; set; }
    [Description("Panels that receive the panel type. Default: all panels.")] public List<long>? PanelIds { get; set; }
}
