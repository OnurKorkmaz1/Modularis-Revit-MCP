using System;
using System.Collections.Generic;
using System.ComponentModel;

namespace Modularis.Revit.Mcp.Contracts;

// ---- Walls ----
public sealed class EditWallArguments : WriteArgumentsBase
{
    [Description("ElementIds of the walls to change, up to 2000.")] public List<long> ElementIds { get; set; } = new();
    public long? BaseLevelId { get; set; }
    [Description("Base constraint level name.")] public string? BaseLevelName { get; set; }
    [Description("Base offset in millimetres.")] public double? BaseOffsetMm { get; set; }
    public long? TopLevelId { get; set; }
    [Description("Top constraint level name. The wall then runs up to that level.")] public string? TopLevelName { get; set; }
    [Description("Top offset in millimetres (with a top level).")] public double? TopOffsetMm { get; set; }
    [Description("Make the wall unconnected with this height in millimetres.")] public double? UnconnectedHeightMm { get; set; }
    [Description("Attach the wall top to this element (roof, floor, ceiling, structural framing).")] public long? AttachTopToId { get; set; }
    [Description("Attach the wall base to this element.")] public long? AttachBaseToId { get; set; }
    public bool DetachTop { get; set; }
    public bool DetachBase { get; set; }
    [Description("Flip the wall.")] public bool Flip { get; set; }
    [Description("WallCenterline, CoreCenterline, FinishFaceExterior, FinishFaceInterior, CoreExterior or CoreInterior.")] public string? LocationLine { get; set; }
    [Description("Allow or forbid joining at the wall start.")] public bool? AllowJoinAtStart { get; set; }
    [Description("Allow or forbid joining at the wall end.")] public bool? AllowJoinAtEnd { get; set; }
    public long? WallTypeId { get; set; }
    public string? WallTypeName { get; set; }
}

public sealed class WallProfilePointArguments
{
    [Description("Distance along the wall from its start, millimetres.")] public double AlongMm { get; set; }
    [Description("Height above the level, millimetres.")] public double HeightMm { get; set; }
}

public sealed class CreateProfileWallArguments : WriteArgumentsBase
{
    public double StartXMm { get; set; }
    public double StartYMm { get; set; }
    public double EndXMm { get; set; }
    public double EndYMm { get; set; }
    [Description("Closed outline of the wall in its own plane (at least 3 points), for example a gable or a wall with a cut corner.")] public List<WallProfilePointArguments> Profile { get; set; } = new();
    public long? LevelId { get; set; }
    public string? LevelName { get; set; }
    public long? WallTypeId { get; set; }
    public string? WallTypeName { get; set; }
    public bool Structural { get; set; }
}

public sealed class CreateWallSweepArguments : WriteArgumentsBase
{
    [Description("Walls that receive the sweep or reveal.")] public List<long> WallIds { get; set; } = new();
    [Description("Create a reveal (a cut into the wall) instead of a sweep. Default false.")] public bool Reveal { get; set; }
    [Description("Profile family type: id, or family and type name. Load a profile family first.")] public long? ProfileId { get; set; }
    public string? ProfileFamilyName { get; set; }
    public string? ProfileTypeName { get; set; }
    [Description("Name of the sweep or reveal type. Default: the first one in the project.")] public string? SweepTypeName { get; set; }
    [Description("Distance from the base or top of the wall in millimetres. Default 0.")] public double DistanceMm { get; set; }
    [Description("base or top. Default base.")] public string? MeasuredFrom { get; set; }
    [Description("exterior or interior. Default exterior.")] public string? Side { get; set; }
    [Description("Offset from the wall face in millimetres. Default 0.")] public double WallOffsetMm { get; set; }
    [Description("Cut the wall by the profile. Default true for reveals.")] public bool? CutsWall { get; set; }
}

// ---- Floors and roofs ----
public sealed class CreateSlopedFloorArguments : WriteArgumentsBase
{
    [Description("Closed plan polygon in millimetres.")] public List<PlanPointArguments> Profile { get; set; } = new();
    public long? LevelId { get; set; }
    public string? LevelName { get; set; }
    public long? FloorTypeId { get; set; }
    public string? FloorTypeName { get; set; }
    public bool Structural { get; set; }
    [Description("Start of the slope arrow in plan, millimetres (the low point side).")] public PlanPointArguments ArrowStart { get; set; } = new();
    [Description("End of the slope arrow in plan, millimetres (the high point side).")] public PlanPointArguments ArrowEnd { get; set; } = new();
    [Description("Slope in percent (2 = 2 %). The result reports the measured slope so the unit can be checked.")] public double SlopePercent { get; set; }
}

public sealed class SlabVertexOffsetArguments
{
    [Description("Vertex index as the result lists it.")] public int VertexIndex { get; set; }
    [Description("Vertical offset of the vertex from the slab level surface, millimetres.")] public double OffsetMm { get; set; }
}

public sealed class SlabPointArguments
{
    public double XMm { get; set; }
    public double YMm { get; set; }
    [Description("Vertical offset of the new point, millimetres.")] public double OffsetMm { get; set; }
}

public sealed class EditSlabShapeArguments : WriteArgumentsBase
{
    [Description("ElementId of the floor.")] public long FloorId { get; set; }
    [Description("Remove all shape editing first.")] public bool Reset { get; set; }
    [Description("New points on the slab with their offsets.")] public List<SlabPointArguments>? AddPoints { get; set; }
    [Description("New offsets of existing vertices.")] public List<SlabVertexOffsetArguments>? VertexOffsets { get; set; }
}

public sealed class RoofEdgeSlopeArguments
{
    [Description("Profile index as the result lists it. Default 0.")] public int ProfileIndex { get; set; }
    [Description("Edge index inside the profile. Omit to change every edge of the profile.")] public int? EdgeIndex { get; set; }
    public bool? DefinesSlope { get; set; }
    [Description("Slope in percent (rise over run times 100).")] public double? SlopePercent { get; set; }
    [Description("Slope in degrees. Used when slopePercent is not given.")] public double? SlopeDegrees { get; set; }
    [Description("Overhang in millimetres.")] public double? OverhangMm { get; set; }
    public bool? ExtendIntoWall { get; set; }
}

public sealed class EditRoofSlopesArguments : WriteArgumentsBase
{
    [Description("ElementId of a footprint roof.")] public long RoofId { get; set; }
    [Description("Edge changes. Leave empty to only list the edges with their current slope data (use dryRun).")] public List<RoofEdgeSlopeArguments>? Edges { get; set; }
}

// ---- Mass ----
public sealed class CreateMassArguments : WriteArgumentsBase
{
    [Description("Closed plan polygon in millimetres.")] public List<PlanPointArguments> Profile { get; set; } = new();
    [Description("Extrusion height in millimetres.")] public double HeightMm { get; set; }
    public long? LevelId { get; set; }
    public string? LevelName { get; set; }
    [Description("Offset of the mass base from the level in millimetres. Default 0.")] public double BaseOffsetMm { get; set; }
    [Description("Name of the mass.")] public string? Name { get; set; }
}

// ---- Sun ----
public sealed class SetSunSettingsArguments : WriteArgumentsBase
{
    [Description("View that receives the sun settings. Default: the active view.")] public long? ViewId { get; set; }
    [Description("StillImage, SingleDay, MultiDay or LightingAnalysis.")] public string? Mode { get; set; }
    [Description("Date and time, for example 2026-06-21T14:00 (project local time). Sets the start of the sun study.")] public string? DateTime { get; set; }
    [Description("End date and time for multi-day studies.")] public string? EndDateTime { get; set; }
    [Description("Sun azimuth in degrees, clockwise from north. Revit allows this only in lighting analysis mode.")] public double? AzimuthDegrees { get; set; }
    [Description("Sun altitude in degrees above the horizon. Revit allows this only in lighting analysis mode.")] public double? AltitudeDegrees { get; set; }
}
