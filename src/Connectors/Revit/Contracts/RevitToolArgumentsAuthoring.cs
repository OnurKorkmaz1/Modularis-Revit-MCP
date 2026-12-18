using System;
using System.Collections.Generic;
using System.ComponentModel;

namespace Modularis.Revit.Mcp.Contracts;

/// <summary>Shared fields of every model-writing tool.</summary>
public abstract class WriteArgumentsBase
{
    [Description("Preview without changing the model.")]
    public bool DryRun { get; set; }

    [Description("Execution safety envelope. Model writes require expectedDocumentId, expectedRevision, and a unique idempotencyKey from fresh project context.")]
    public McpExecutionOptions Execution { get; set; } = new();
}

// ---- Package 2: schedules ----
public sealed class ScheduleFilterArguments
{
    [Description("Field name as shown in the schedule, for example Type or Comments.")] public string Field { get; set; } = "";
    [Description("equal, notequal, contains, notcontains, beginswith, endswith, greater, greaterorequal, less, lessorequal, hasvalue, hasnovalue.")] public string Op { get; set; } = "equal";
    [Description("Value to compare. Numbers use Revit internal units (feet, square feet).")] public string? Value { get; set; }
}

public sealed class ScheduleSortArguments
{
    [Description("Field name.")] public string Field { get; set; } = "";
    [Description("Sort descending.")] public bool Descending { get; set; }
}

public sealed class CreateScheduleArguments : WriteArgumentsBase
{
    [Description("Category, for example OST_Walls or Walls.")] public string Category { get; set; } = "";
    [Description("Schedule name.")] public string? Name { get; set; }
    [Description("Field names to show, in order.")] public List<string> Fields { get; set; } = new();
    [Description("Filters (all must match).")] public List<ScheduleFilterArguments>? Filters { get; set; }
    [Description("Sort and group fields in order.")] public List<ScheduleSortArguments>? SortBy { get; set; }
    [Description("Field names that get a total (sum). Also switches on the grand total.")] public List<string>? TotalFields { get; set; }
    [Description("Show every element on its own row. Default true.")] public bool? Itemize { get; set; }
}


public sealed class ModifyScheduleArguments : WriteArgumentsBase
{
    [Description("Schedule view element ID.")] public long ScheduleId { get; set; }
    [Description("New name.")] public string? Name { get; set; }
    [Description("Fields to add.")] public List<string>? AddFields { get; set; }
    [Description("Fields to remove.")] public List<string>? RemoveFields { get; set; }
    [Description("When given, replaces all filters.")] public List<ScheduleFilterArguments>? Filters { get; set; }
    [Description("When given, replaces all sort and group fields.")] public List<ScheduleSortArguments>? SortBy { get; set; }
    [Description("Fields that get a total.")] public List<string>? TotalFields { get; set; }
    [Description("Show every element on its own row.")] public bool? Itemize { get; set; }
}

// ---- Package 3: shared parameter ----
public sealed class CreateSharedParameterArguments : WriteArgumentsBase
{
    [Description("Parameter name.")] public string Name { get; set; } = "";
    [Description("text, integer, number, length, area, volume or yesno. Default text.")] public string? DataType { get; set; }
    [Description("Categories to bind to, for example OST_Walls, OST_GenericModel.")] public List<string> Categories { get; set; } = new();
    [Description("Instance parameter (default true); false makes a type parameter.")] public bool? Instance { get; set; }
    [Description("Group inside the shared parameter file. Default Modularis.")] public string? GroupName { get; set; }
    [Description("Description shown as tooltip.")] public string? Description { get; set; }
}

// ---- Package 4: formwork ----
public sealed class FindFormworkFacesArguments
{
    [Description("Concrete elements to examine.")] public List<long> ElementIds { get; set; } = new();
    [Description("Ignore faces smaller than this area in square metres. Default 0.01.")] public double MinAreaM2 { get; set; } = 0.01;
    [Description("Ignore upward-facing faces (no formwork on top). Default true.")] public bool SkipTopFaces { get; set; } = true;
    [Description("Ignore faces that touch another model element. Default true.")] public bool SkipCoveredFaces { get; set; } = true;
    [Description("Maximum faces to list. Default 500.")] public int Limit { get; set; } = 500;
}

public sealed class CreateFormworkLayersArguments : WriteArgumentsBase
{
    [Description("Concrete elements to cover.")] public List<long> ElementIds { get; set; } = new();
    [Description("Formwork thickness in millimetres. Default 20.")] public double ThicknessMm { get; set; } = 20;
    [Description("Ignore faces smaller than this area in square metres. Default 0.01.")] public double MinAreaM2 { get; set; } = 0.01;
    [Description("Skip upward-facing faces. Default true.")] public bool SkipTopFaces { get; set; } = true;
    [Description("Skip faces that touch another model element. Default true.")] public bool SkipCoveredFaces { get; set; } = true;
    [Description("BuiltInCategory for the created shapes. Default OST_GenericModel.")] public string? Category { get; set; }
    [Description("Name prefix. Default Kalip.")] public string? NamePrefix { get; set; }
}

// ---- Package 5: edit ----
public sealed class MoveElementsArguments : WriteArgumentsBase
{
    public List<long> ElementIds { get; set; } = new();
    [Description("Offset X in mm.")] public double DxMm { get; set; }
    [Description("Offset Y in mm.")] public double DyMm { get; set; }
    [Description("Offset Z in mm.")] public double DzMm { get; set; }
}

public sealed class RotateElementsArguments : WriteArgumentsBase
{
    public List<long> ElementIds { get; set; } = new();
    [Description("Vertical rotation axis X in mm.")] public double CenterXMm { get; set; }
    [Description("Vertical rotation axis Y in mm.")] public double CenterYMm { get; set; }
    [Description("Angle in degrees, counter-clockwise seen from above.")] public double AngleDeg { get; set; }
}

public sealed class CopyElementsArguments : WriteArgumentsBase
{
    public List<long> ElementIds { get; set; } = new();
    [Description("Offset X in mm for each copy step.")] public double DxMm { get; set; }
    [Description("Offset Y in mm for each copy step.")] public double DyMm { get; set; }
    [Description("Offset Z in mm for each copy step.")] public double DzMm { get; set; }
    [Description("Number of copies (array). Default 1, maximum 200.")] public int Count { get; set; } = 1;
}

public sealed class ChangeElementTypeArguments : WriteArgumentsBase
{
    public List<long> ElementIds { get; set; } = new();
    [Description("New type element ID. Alternative: typeName.")] public long? TypeId { get; set; }
    [Description("New type name (matched among types of the same category).")] public string? TypeName { get; set; }
}

public sealed class RenameElementArguments : WriteArgumentsBase
{
    public long ElementId { get; set; }
    public string NewName { get; set; } = "";
}

// ---- Package 6: sheets and views ----
public sealed class CreateSheetArguments : WriteArgumentsBase
{
    public string Number { get; set; } = "";
    public string Name { get; set; } = "";
    [Description("Title block type ID. Alternative: titleBlockName. Omit both for an empty sheet.")] public long? TitleBlockId { get; set; }
    public string? TitleBlockName { get; set; }
}

public sealed class PlaceViewportArguments : WriteArgumentsBase
{
    public long SheetId { get; set; }
    public long ViewId { get; set; }
    [Description("Viewport centre on the sheet in mm.")] public double XMm { get; set; }
    public double YMm { get; set; }
}

public sealed class CreatePlanViewArguments : WriteArgumentsBase
{
    public long? LevelId { get; set; }
    public string? LevelName { get; set; }
    [Description("floor (default), ceiling or structural.")] public string? Kind { get; set; }
    public string? Name { get; set; }
}

public sealed class CreateSectionViewArguments : WriteArgumentsBase
{
    [Description("Section line start in plan, mm.")] public double StartXMm { get; set; }
    public double StartYMm { get; set; }
    [Description("Section line end in plan, mm.")] public double EndXMm { get; set; }
    public double EndYMm { get; set; }
    public double BottomZMm { get; set; }
    public double TopZMm { get; set; }
    [Description("Depth of the view in mm. Default 5000.")] public double DepthMm { get; set; } = 5000;
    [Description("Look to the other side of the line.")] public bool Flip { get; set; }
    public string? Name { get; set; }
}

public sealed class ApplyViewTemplateArguments : WriteArgumentsBase
{
    public List<long> ViewIds { get; set; } = new();
    public long? TemplateId { get; set; }
    public string? TemplateName { get; set; }
}

// ---- Package 7: export ----
public sealed class ExportPdfArguments
{
    [Description("Absolute output folder. Created if missing.")] public string Folder { get; set; } = "";
    public string? FileName { get; set; }
    [Description("Views or sheets to print. Default: active view.")] public List<long>? ViewIds { get; set; }
    [Description("Combine into one PDF. Default true.")] public bool Combine { get; set; } = true;
}

public sealed class ExportIfcArguments
{
    public string Folder { get; set; } = "";
    public string FileName { get; set; } = "model";
    [Description("IFC2x3 or IFC4 (default).")] public string? Version { get; set; }
}

public sealed class ExportDwgArguments
{
    public string Folder { get; set; } = "";
    public string FileName { get; set; } = "export";
    [Description("Views or sheets. Default: active view.")] public List<long>? ViewIds { get; set; }
}

public sealed class ExportScheduleArguments
{
    public long ScheduleId { get; set; }
    public string Folder { get; set; } = "";
    public string? FileName { get; set; }
}

// ---- Package 8: materials ----
public sealed class CreateMaterialArguments : WriteArgumentsBase
{
    public string Name { get; set; } = "";
    public int? Red { get; set; }
    public int? Green { get; set; }
    public int? Blue { get; set; }
    [Description("Transparency 0 to 100.")] public int? Transparency { get; set; }
}

public sealed class CompoundLayerArguments
{
    [Description("Structure, Substrate, Insulation, Finish1, Finish2, Membrane or StructuralDeck.")] public string? Function { get; set; }
    public double ThicknessMm { get; set; }
    public long? MaterialId { get; set; }
    public string? MaterialName { get; set; }
}

public sealed class SetCompoundStructureArguments : WriteArgumentsBase
{
    [Description("Wall, floor or roof type ID. Alternative: typeName.")] public long? TypeId { get; set; }
    public string? TypeName { get; set; }
    [Description("When set, duplicates the type under this name and edits the copy.")] public string? DuplicateAs { get; set; }
    [Description("Layers from exterior to interior.")] public List<CompoundLayerArguments> Layers { get; set; } = new();
}

// ---- Package 9: structural ----
public sealed class CreateStructuralElementArguments : WriteArgumentsBase
{
    [Description("column, beam or foundation.")] public string Kind { get; set; } = "column";
    public long? SymbolId { get; set; }
    public string? SymbolName { get; set; }
    public long? LevelId { get; set; }
    public string? LevelName { get; set; }
    [Description("Top level for columns (optional).")] public long? TopLevelId { get; set; }
    [Description("Location X in mm (column, foundation) or start X (beam).")] public double XMm { get; set; }
    public double YMm { get; set; }
    public double ZMm { get; set; }
    [Description("Beam end point in mm.")] public double EndXMm { get; set; }
    public double EndYMm { get; set; }
    public double EndZMm { get; set; }
}

public sealed class RebarPointArguments
{
    public double XMm { get; set; }
    public double YMm { get; set; }
    public double ZMm { get; set; }
}

public sealed class CreateRebarArguments : WriteArgumentsBase
{
    public long HostId { get; set; }
    public long? BarTypeId { get; set; }
    public string? BarTypeName { get; set; }
    [Description("Polyline of the bar centre line in mm (at least 2 points).")] public List<RebarPointArguments> Points { get; set; } = new();
    [Description("Normal of the bar plane X, Y, Z. Default 0,0,1.")] public double NormalX { get; set; }
    public double NormalY { get; set; }
    public double NormalZ { get; set; } = 1;
}

// ---- Package 10: batch and clean-up ----
public sealed class BatchOperationArguments
{
    [Description("Tool id, for example move_elements.")] public string Tool { get; set; } = "";
    [Description("Arguments object of that tool.")] public Dictionary<string, object?> Arguments { get; set; } = new();
}

public sealed class BatchArguments : WriteArgumentsBase
{
    [Description("Up to 20 operations, run in order inside one undo group. Any failure rolls everything back.")]
    public List<BatchOperationArguments> Operations { get; set; } = new();
}

public sealed class PurgeUnusedArguments : WriteArgumentsBase
{
    [Description("Maximum elements to delete. Default 500.")] public int Limit { get; set; } = 500;
}

public sealed class SetPhaseArguments : WriteArgumentsBase
{
    public List<long> ElementIds { get; set; } = new();
    public string? CreatedPhase { get; set; }
    public string? DemolishedPhase { get; set; }
}

public sealed class AssignWorksetArguments : WriteArgumentsBase
{
    public List<long> ElementIds { get; set; } = new();
    public string WorksetName { get; set; } = "";
}

// ---- Package 11: remaining model authoring ----
public sealed class CreateLevelArguments : WriteArgumentsBase
{
    [Description("Level elevation in millimetres.")] public double ElevationMm { get; set; }
    public string? Name { get; set; }
    [Description("Also create a floor plan view for the level.")] public bool CreatePlanView { get; set; }
}

public sealed class GridLineArguments
{
    public string? Name { get; set; }
    public double StartXMm { get; set; }
    public double StartYMm { get; set; }
    public double EndXMm { get; set; }
    public double EndYMm { get; set; }
}

public sealed class CreateGridArguments : WriteArgumentsBase
{
    [Description("Grid lines in plan, millimetres. Up to 200.")] public List<GridLineArguments> Grids { get; set; } = new();
}

public sealed class CreateFloorArguments : WriteArgumentsBase
{
    [Description("Closed plan polygon in millimetres (at least 3 points).")] public List<PlanPointArguments> Profile { get; set; } = new();
    public long? LevelId { get; set; }
    public string? LevelName { get; set; }
    public long? FloorTypeId { get; set; }
    public string? FloorTypeName { get; set; }
    [Description("Offset from the level in millimetres.")] public double OffsetMm { get; set; }
    public bool Structural { get; set; }
}

public sealed class CreateRoomsArguments : WriteArgumentsBase
{
    public long? LevelId { get; set; }
    public string? LevelName { get; set; }
}

public sealed class RoomPointArguments
{
    [Description("X in millimetres (plan).")] public double XMm { get; set; }
    [Description("Y in millimetres (plan).")] public double YMm { get; set; }
    [Description("Room name. Optional.")] public string? Name { get; set; }
    [Description("Room number. Optional.")] public string? Number { get; set; }
}

public sealed class CreateRoomsAtPointsArguments : WriteArgumentsBase
{
    public long? LevelId { get; set; }
    public string? LevelName { get; set; }
    [Description("Rooms to place, one point each inside an enclosed region. Up to 500.")] public List<RoomPointArguments> Rooms { get; set; } = new();
}

public sealed class MirrorElementsArguments : WriteArgumentsBase
{
    public List<long> ElementIds { get; set; } = new();
    [Description("Mirror axis in plan (vertical mirror plane through this line), millimetres.")] public double AxisStartXMm { get; set; }
    public double AxisStartYMm { get; set; }
    public double AxisEndXMm { get; set; }
    public double AxisEndYMm { get; set; }
    [Description("Keep the originals and create mirrored copies. Default true.")] public bool Copy { get; set; } = true;
}

public sealed class GroupElementsArguments : WriteArgumentsBase
{
    public List<long> ElementIds { get; set; } = new();
    public string? Name { get; set; }
}

public sealed class CreateViewFilterArguments : WriteArgumentsBase
{
    public string Name { get; set; } = "";
    public List<string> Categories { get; set; } = new();
    [Description("Parameter name to test.")] public string Parameter { get; set; } = "";
    [Description("equal (default), contains or beginswith.")] public string? Op { get; set; }
    public string Value { get; set; } = "";
    [Description("Optional view to add the filter to.")] public long? ViewId { get; set; }
    [Description("Optional line colour override in the view.")] public int? Red { get; set; }
    public int? Green { get; set; }
    public int? Blue { get; set; }
}

public sealed class AddRevisionArguments : WriteArgumentsBase
{
    public string Description { get; set; } = "";
    public string? Date { get; set; }
    public string? IssuedBy { get; set; }
    public string? IssuedTo { get; set; }
}

public sealed class RemoveCadLinksArguments : WriteArgumentsBase
{
    [Description("Remove only linked CAD files (default true); false also removes imported CAD.")] public bool LinkedOnly { get; set; } = true;
}

// ---- Package 12: MEP ----
public sealed class CreatePipeArguments : WriteArgumentsBase
{
    public double StartXMm { get; set; }
    public double StartYMm { get; set; }
    public double StartZMm { get; set; }
    public double EndXMm { get; set; }
    public double EndYMm { get; set; }
    public double EndZMm { get; set; }
    public long? LevelId { get; set; }
    public string? LevelName { get; set; }
    public long? PipeTypeId { get; set; }
    public string? PipeTypeName { get; set; }
    public long? SystemTypeId { get; set; }
    public string? SystemTypeName { get; set; }
    [Description("Nominal diameter in millimetres (optional).")] public double? DiameterMm { get; set; }
}

public sealed class CreateDuctArguments : WriteArgumentsBase
{
    public double StartXMm { get; set; }
    public double StartYMm { get; set; }
    public double StartZMm { get; set; }
    public double EndXMm { get; set; }
    public double EndYMm { get; set; }
    public double EndZMm { get; set; }
    public long? LevelId { get; set; }
    public string? LevelName { get; set; }
    public long? DuctTypeId { get; set; }
    public string? DuctTypeName { get; set; }
    public long? SystemTypeId { get; set; }
    public string? SystemTypeName { get; set; }
    [Description("Width in millimetres for rectangular ducts.")] public double? WidthMm { get; set; }
    [Description("Height in millimetres for rectangular ducts.")] public double? HeightMm { get; set; }
    [Description("Diameter in millimetres for round ducts.")] public double? DiameterMm { get; set; }
}

public sealed class GetMepSystemsArguments
{
    [Description("Maximum systems to list. Default 200.")] public int Limit { get; set; } = 200;
}
