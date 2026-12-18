using System;
using System.Collections.Generic;
using System.ComponentModel;

namespace Modularis.Revit.Mcp.Contracts;

public sealed class MepFixturePointArguments
{
    public double XMm { get; set; }
    public double YMm { get; set; }
    [Description("Height above the level in millimetres. Default: the call-level elevationMm.")] public double? ElevationMm { get; set; }
    public double RotationDegrees { get; set; }
    public string? Mark { get; set; }
}

public sealed class PlaceMepFixturesArguments : WriteArgumentsBase
{
    public long? SymbolId { get; set; }
    public string? FamilyName { get; set; }
    public string? TypeName { get; set; }
    public long? LevelId { get; set; }
    public string? LevelName { get; set; }
    [Description("Default height above the level in millimetres, for example 2700 for ceiling air terminals and luminaires. Default 0.")] public double ElevationMm { get; set; }
    public List<MepFixturePointArguments> Points { get; set; } = new();
}

public sealed class FindMepDisconnectsArguments
{
    [Description("Any of: ducts, pipes, cabletrays, conduits, fittings, equipment, terminals. Default: ducts, pipes, cabletrays, conduits.")] public List<string>? Kinds { get; set; }
    public string? LevelName { get; set; }
    [Description("Maximum open connectors listed. Default 200.")] public int MaxItems { get; set; } = 200;
}

public sealed class SetMepSystemTypeArguments : WriteArgumentsBase
{
    [Description("Ducts or pipes whose system type changes.")] public List<long> ElementIds { get; set; } = new();
    [Description("Name of the duct or piping system type, for example Supply Air.")] public string SystemTypeName { get; set; } = "";
}

public sealed class GetSystemInventoryArguments
{
    [Description("mechanical, piping or electrical. Default: all.")] public string? Domain { get; set; }
    [Description("Maximum systems listed. Default 200.")] public int MaxSystems { get; set; } = 200;
}

public sealed class GetPanelScheduleArguments
{
    public long? PanelId { get; set; }
    [Description("Part of the panel name.")] public string? PanelName { get; set; }
    [Description("Maximum panels. Default 20.")] public int MaxPanels { get; set; } = 20;
}

public sealed class GetStructuralLoadsArguments
{
    [Description("point, line or area. Default: all.")] public string? Kind { get; set; }
    public List<long>? HostIds { get; set; }
    [Description("Maximum loads listed. Default 200.")] public int MaxItems { get; set; } = 200;
}

public sealed class SetStructuralLoadArguments : WriteArgumentsBase
{
    [Description("Analytical member or analytical panel that carries the load.")] public long HostElementId { get; set; }
    [Description("point or line.")] public string Kind { get; set; } = "point";
    public double? XMm { get; set; }
    public double? YMm { get; set; }
    public double? ZMm { get; set; }
    public double? EndXMm { get; set; }
    public double? EndYMm { get; set; }
    public double? EndZMm { get; set; }
    public double ForceXkN { get; set; }
    public double ForceYkN { get; set; }
    public double ForceZkN { get; set; }
    public double MomentXkNm { get; set; }
    public double MomentYkNm { get; set; }
    public double MomentZkNm { get; set; }
    [Description("Load symbol name. Default: the first one in the project.")] public string? LoadTypeName { get; set; }
}

public sealed class AnalyzeStructuralConnectionsArguments
{
    [Description("Maximum connections listed. Default 200.")] public int MaxItems { get; set; } = 200;
    public string? LevelName { get; set; }
}

public sealed class ListRebarArguments
{
    [Description("Only bars in these host elements.")] public List<long>? HostIds { get; set; }
    public string? LevelName { get; set; }
    [Description("Maximum hosts listed. Default 100.")] public int MaxHosts { get; set; } = 100;
}
