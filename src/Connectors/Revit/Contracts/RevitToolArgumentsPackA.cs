using System;
using System.Collections.Generic;
using System.ComponentModel;

namespace Modularis.Revit.Mcp.Contracts;

public sealed class PlaceAlongPathArguments : WriteArgumentsBase
{
    [Description("Path as a polyline in millimetres. Alternative: pathElementId.")] public List<Point3Arguments>? Path { get; set; }
    [Description("A model line, detail line or element with a location line that defines the path (alignment line, tunnel axis). Alternative: path.")] public long? PathElementId { get; set; }
    public string? FamilyName { get; set; }
    public string? TypeName { get; set; }
    public long? SymbolId { get; set; }
    [Description("Level for level-based families. Optional for free-standing families.")] public long? LevelId { get; set; }
    public string? LevelName { get; set; }
    [Description("Distance between instances along the path, millimetres.")] public double SpacingMm { get; set; }
    [Description("Distance from the start of the path to the first instance, millimetres. Default 0.")] public double StartOffsetMm { get; set; }
    [Description("Distance kept free at the end of the path, millimetres. Default 0.")] public double EndOffsetMm { get; set; }
    [Description("Rotate each instance so the family X axis follows the path direction in plan. Default true.")] public bool? AlignToPath { get; set; }
    [Description("Extra rotation in degrees added to the alignment. Default 0.")] public double RotationOffsetDeg { get; set; }
    [Description("Height added to the path point, millimetres. Default 0.")] public double ZOffsetMm { get; set; }
    [Description("Chainage of the start of the path in metres. Default 0.")] public double ChainageStartM { get; set; }
    [Description("Instance parameter that receives the chainage. Optional.")] public string? ChainageParameter { get; set; }
    [Description("km+m (for example 1+234.500) or m. Default: km+m for text parameters, m for numbers.")] public string? ChainageFormat { get; set; }
}

public sealed class AssignChainageArguments : WriteArgumentsBase
{
    public List<long> ElementIds { get; set; } = new();
    public List<Point3Arguments>? Path { get; set; }
    public long? PathElementId { get; set; }
    public double ChainageStartM { get; set; }
    [Description("Parameter that receives the chainage.")] public string ChainageParameter { get; set; } = "";
    [Description("km+m or m. Default: km+m for text parameters, m for numbers.")] public string? ChainageFormat { get; set; }
    [Description("Optional parameter that receives the signed side offset in millimetres from the path (left of the path is positive).")] public string? OffsetParameter { get; set; }
}

public sealed class ExportNwcArguments
{
    public string Folder { get; set; } = "";
    public string FileName { get; set; } = "model";
    [Description("model (whole project) or view. Default model.")] public string? Scope { get; set; }
    [Description("3D view ID for scope view. Default: active view.")] public long? ViewId { get; set; }
    [Description("shared (shared coordinates) or internal. Default shared.")] public string? Coordinates { get; set; }
    public bool ExportLinks { get; set; }
    [Description("Export room geometry. Default false.")] public bool ExportRoomGeometry { get; set; }
    [Description("Split the file by level. Default false.")] public bool DivideByLevels { get; set; }
    [Description("Convert element properties. Default true.")] public bool? ConvertProperties { get; set; }
}

public sealed class ExportImagesArguments
{
    public string Folder { get; set; } = "";
    [Description("File name prefix. Revit appends the view name.")] public string? FileName { get; set; }
    [Description("Views or sheets. Default: active view.")] public List<long>? ViewIds { get; set; }
    [Description("png, jpg, tiff or bmp. Default png.")] public string? Format { get; set; }
    [Description("Longest side in pixels, 256 to 8192. Default 2048.")] public int PixelSize { get; set; } = 2048;
    [Description("72, 150, 300 or 600 dpi. Default 150.")] public int Dpi { get; set; } = 150;
}

public sealed class ImportParameterDataArguments : WriteArgumentsBase
{
    [Description("Absolute path of a CSV file (comma or semicolon). First row holds the column names. Alternative: rows.")] public string? CsvPath { get; set; }
    [Description("Rows as column name to value maps. Alternative: csvPath.")] public List<Dictionary<string, string>>? Rows { get; set; }
    [Description("Column that identifies the element. Default ElementId.")] public string KeyColumn { get; set; } = "ElementId";
    [Description("What the key column holds: elementId, uniqueId or parameter. Default elementId.")] public string? KeyKind { get; set; }
    [Description("Parameter name to match when keyKind is parameter, for example Mark.")] public string? KeyParameter { get; set; }
    [Description("Columns to write. Default: every column except the key.")] public List<string>? Columns { get; set; }
    [Description("Ignore empty cells. Default true.")] public bool? SkipEmpty { get; set; }
    [Description("When an instance has no such parameter, write it on the element type instead. Affects every instance of the type. Default false.")] public bool IncludeTypeParameters { get; set; }
}

public sealed class CopyParameterValuesArguments : WriteArgumentsBase
{
    public List<long>? ElementIds { get; set; }
    [Description("Category name (for example OST_Walls) when elementIds is empty.")] public string? Category { get; set; }
    public string SourceParameter { get; set; } = "";
    public string TargetParameter { get; set; } = "";
    [Description("Overwrite a target that already has a value. Default true.")] public bool? Overwrite { get; set; }
}

public sealed class SetGlobalParameterArguments : WriteArgumentsBase
{
    public string Name { get; set; } = "";
    [Description("length (millimetres), angle (degrees), number, integer, text or yesno. Needed when the parameter does not exist yet.")] public string? Kind { get; set; }
    [Description("The value as text. For yesno use yes or no.")] public string? Value { get; set; }
}

public sealed class BindParameterToCategoriesArguments : WriteArgumentsBase
{
    [Description("Name of a project or shared parameter that is already in the project.")] public string ParameterName { get; set; } = "";
    [Description("Categories to add, for example OST_Walls.")] public List<string> Categories { get; set; } = new();
}
