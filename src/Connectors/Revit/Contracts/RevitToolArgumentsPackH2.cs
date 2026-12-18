using System;
using System.Collections.Generic;
using System.ComponentModel;

namespace Modularis.Revit.Mcp.Contracts;

// ---- Rooms, spaces, areas ----
public sealed class SpacePointArguments
{
    public double XMm { get; set; }
    public double YMm { get; set; }
    public string? Name { get; set; }
    public string? Number { get; set; }
}

public sealed class CreateSpaceArguments : WriteArgumentsBase
{
    public long? LevelId { get; set; }
    public string? LevelName { get; set; }
    [Description("Place a space at each of these points in plan, millimetres.")] public List<SpacePointArguments>? Points { get; set; }
    [Description("Create spaces in every enclosed region of the level that has none yet. Needs the floor plan of the level (or viewId).")] public bool AllEnclosed { get; set; }
    public long? ViewId { get; set; }
}

public sealed class GetRoomOpeningsArguments
{
    [Description("Rooms to report. Default: all placed rooms of the level, or of the project.")] public List<long>? RoomIds { get; set; }
    public string? LevelName { get; set; }
    [Description("Maximum rooms listed. Default 200.")] public int MaxRooms { get; set; } = 200;
}

public sealed class ComputeRoomFinishesArguments
{
    public List<long>? RoomIds { get; set; }
    public string? LevelName { get; set; }
    [Description("Maximum rooms listed. Totals always cover all matching rooms. Default 200.")] public int MaxRooms { get; set; } = 200;
}

public sealed class CreateRoomFinishesArguments : WriteArgumentsBase
{
    [Description("Placed room ElementId to line with finish walls.")] public long RoomId { get; set; }
    [Description("Finish thickness in millimetres (1 to 200). Default 20.")] public double ThicknessMm { get; set; } = 20;
    [Description("Optional wall type name for the finish layer.")] public string? FinishName { get; set; }
    [Description("Optional Revit material name to assign to the finish layer.")] public string? MaterialName { get; set; }
    [Description("Finish wall height in millimetres. Default: room height or 3000 mm.")] public double? HeightMm { get; set; }
    [Description("Join finish walls with host boundary walls so doors/windows cut openings automatically. Default true.")] public bool? JoinToHostWalls { get; set; }
}

public sealed class ListSavedToolsArguments
{
}

public sealed class RunSavedToolArguments : WriteArgumentsBase
{
    [Description("Id or name of the saved tool to run.")] public string ToolId { get; set; } = string.Empty;
}

public sealed class TagAllAreasArguments : WriteArgumentsBase
{
    [Description("Area plan view whose areas get tags.")] public long ViewId { get; set; }
}

// ---- Parameters ----
public sealed class ListParameterBindingsArguments
{
    [Description("Only parameters whose name contains this text.")] public string? NameContains { get; set; }
    [Description("Only parameters bound to this category, for example Walls.")] public string? Category { get; set; }
}

public sealed class RemoveParameterBindingArguments : WriteArgumentsBase
{
    [Description("Names of the project or shared parameters to unbind. All their values are lost.")] public List<string> Names { get; set; } = new();
}

public sealed class ExportSharedParameterFileArguments
{
    [Description("Absolute path of the shared parameter .txt file to write.")] public string FilePath { get; set; } = "";
    [Description("Replace the file when it exists. Default false.")] public bool Overwrite { get; set; }
    [Description("Group name in the file. Default Modularis.")] public string? GroupName { get; set; }
}

public sealed class SetParameterValueByGuidArguments : WriteArgumentsBase
{
    public List<long> ElementIds { get; set; } = new();
    [Description("GUID of the shared parameter.")] public string Guid { get; set; } = "";
    [Description("Value. Numbers use the project display units; yes/no accepts yes or no.")] public string Value { get; set; } = "";
    [Description("Fall back to the type parameter when the instance has none. Default true.")] public bool IncludeType { get; set; } = true;
}

// ---- Links ----
public sealed class AcquireCoordinatesFromLinkArguments : WriteArgumentsBase
{
    public long? LinkInstanceId { get; set; }
    [Description("Part of the link instance name.")] public string? LinkName { get; set; }
}

public sealed class PublishCoordinatesArguments : WriteArgumentsBase
{
    [Description("Project location to publish. Default: the active one.")] public string? LocationName { get; set; }
}

public sealed class ImportCadToViewArguments : WriteArgumentsBase
{
    [Description("Absolute path of the DWG or DXF file on the Revit computer.")] public string Path { get; set; } = "";
    public long ViewId { get; set; }
    [Description("File units: mm, cm, m, ft or in. Default mm.")] public string? Unit { get; set; }
    [Description("origin or shared. Default origin.")] public string? Placement { get; set; }
    [Description("preserved, blackandwhite or inverted. Default preserved.")] public string? Colors { get; set; }
}

// ---- Materials ----
public sealed class GetMaterialPropertiesArguments
{
    public List<long>? MaterialIds { get; set; }
    [Description("Part of the material name.")] public string? NameContains { get; set; }
    [Description("Maximum materials. Default 100.")] public int MaxItems { get; set; } = 100;
}

public sealed class SetMaterialIdentityArguments : WriteArgumentsBase
{
    public long? MaterialId { get; set; }
    public string? MaterialName { get; set; }
    [Description("Identity fields by name: Description, Manufacturer, Model, Cost, URL, Comments, Keynote, Mark, Class, Category. Class and Category set the material class and category.")] public Dictionary<string, string> Values { get; set; } = new();
}

public sealed class SetMaterialAppearanceArguments : WriteArgumentsBase
{
    public long? MaterialId { get; set; }
    public string? MaterialName { get; set; }
    [Description("Shading colour as #RRGGBB.")] public string? Color { get; set; }
    [Description("Transparency 0 to 100.")] public int? TransparencyPercent { get; set; }
    [Description("Shininess 0 to 128.")] public int? Shininess { get; set; }
    [Description("Smoothness 0 to 100.")] public int? Smoothness { get; set; }
    [Description("Surface foreground pattern name.")] public string? SurfacePatternName { get; set; }
    [Description("Surface foreground pattern colour #RRGGBB.")] public string? SurfacePatternColor { get; set; }
    [Description("Cut foreground pattern name.")] public string? CutPatternName { get; set; }
    [Description("Cut foreground pattern colour #RRGGBB.")] public string? CutPatternColor { get; set; }
    [Description("Name of an appearance asset of the project to assign.")] public string? AppearanceAssetName { get; set; }
    public bool? UseRenderAppearanceForShading { get; set; }
}

public sealed class SetMaterialAssetsArguments : WriteArgumentsBase
{
    public long? MaterialId { get; set; }
    public string? MaterialName { get; set; }
    [Description("Name of a structural asset of the project.")] public string? StructuralAssetName { get; set; }
    [Description("Name of a thermal asset of the project.")] public string? ThermalAssetName { get; set; }
    public bool ClearStructural { get; set; }
    public bool ClearThermal { get; set; }
}

public sealed class DuplicateMaterialArguments : WriteArgumentsBase
{
    public long? MaterialId { get; set; }
    public string? MaterialName { get; set; }
    public string NewName { get; set; } = "";
}

public sealed class AssignMaterialToElementArguments : WriteArgumentsBase
{
    public List<long> ElementIds { get; set; } = new();
    public long? MaterialId { get; set; }
    public string? MaterialName { get; set; }
    [Description("Material parameter of the element or its type. Default Material.")] public string? ParameterName { get; set; }
}

public sealed class GetMaterialTakeoffArguments
{
    [Description("Categories such as Walls or OST_Floors. Default: all model categories.")] public List<string>? Categories { get; set; }
    public string? LevelName { get; set; }
    [Description("Restrict to these elements.")] public List<long>? ElementIds { get; set; }
    [Description("Split every material by category. Default false.")] public bool GroupByCategory { get; set; }
    [Description("Maximum rows. Default 200.")] public int MaxRows { get; set; } = 200;
}
