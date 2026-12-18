using System;
using System.Collections.Generic;
using System.ComponentModel;

namespace Modularis.Revit.Mcp.Contracts;

public sealed class ChainageRangeArguments
{
    [Description("Start of the range in metres, measured along the path from its start.")] public double FromM { get; set; }
    [Description("End of the range in metres.")] public double ToM { get; set; }
    [Description("Optional name, for example the station name. Reported back in the result.")] public string? Name { get; set; }
}

public sealed class GetCadCurvesArguments
{
    [Description("ElementId of the imported or linked CAD. Optional when the project has exactly one.")] public long? CadElementId { get; set; }
    [Description("Only report curves of this CAD layer.")] public string? Layer { get; set; }
    [Description("Find straight, flat stretches at least this long in metres (station candidates). 0 turns the search off. Default 0.")] public double FlatRunMinLengthM { get; set; }
    [Description("Largest slope in percent that still counts as flat. Default 0.3.")] public double FlatRunMaxGradePercent { get; set; } = 0.3;
    [Description("Largest sideways deviation in millimetres that still counts as straight. Default 25.")] public double FlatRunMaxDeviationMm { get; set; } = 25;
}

public sealed class PlaceAdaptiveAlongPathArguments : WriteArgumentsBase
{
    [Description("Family name of an adaptive component loaded in the project.")] public string? FamilyName { get; set; }
    public string? TypeName { get; set; }
    public long? SymbolId { get; set; }
    [Description("ElementId of the imported or linked CAD that holds the path. Optional when the project has exactly one.")] public long? CadElementId { get; set; }
    [Description("Take the path from this CAD layer.")] public string? CadLayer { get; set; }
    [Description("Index of the polyline as get_cad_curves lists it. Required when the CAD has several polylines.")] public int? PolylineIndex { get; set; }
    [Description("Alternative path as points in millimetres.")] public List<Point3Arguments>? Path { get; set; }
    [Description("Alternative path: a model line or element with a location line.")] public long? PathElementId { get; set; }
    [Description("Length of one ring along the path in millimetres. Each instance spans this length.")] public double RingLengthMm { get; set; }
    [Description("Start of the section to build, metres from the path start. Default 0.")] public double FromM { get; set; }
    [Description("End of the section to build, metres from the path start. Default: path end.")] public double? ToM { get; set; }
    [Description("Ranges where no ring is placed, for example stations. A ring that touches a range is skipped.")] public List<ChainageRangeArguments>? ExcludeRanges { get; set; }
    [Description("Number of adaptive placement points of the family. Default: read from the family. 2 = ring start and end; 3 = start, end and a point above the start that fixes the roll.")] public int? PointCount { get; set; }
    [Description("Height of the third point above the ring start in millimetres. Default 1000.")] public double UpPointOffsetMm { get; set; } = 1000;
    [Description("Instance parameter that receives the chainage of the ring start. Optional.")] public string? ChainageParameter { get; set; }
    [Description("Chainage in metres of the path start. Default 0.")] public double ChainageStartM { get; set; }
    [Description("km+m or m. Default: km+m for text parameters, m for numbers.")] public string? ChainageFormat { get; set; }
    [Description("Instance parameter that receives the ring number. Optional.")] public string? RingNumberParameter { get; set; }
    [Description("Number of the first ring. Default 1. Numbers continue across excluded ranges.")] public int FirstRingNumber { get; set; } = 1;
    [Description("Safety limit for one call. Default 2000. Split long paths into sections with fromM and toM.")] public int MaxInstances { get; set; } = 2000;
}
