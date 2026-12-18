using System;
using System.Collections.Generic;
using System.ComponentModel;

namespace Modularis.Revit.Mcp.Contracts;

public sealed class SheetSpecArguments
{
    public string Number { get; set; } = "";
    public string Name { get; set; } = "";
}

public sealed class BatchCreateSheetsArguments : WriteArgumentsBase
{
    [Description("Sheets to create. Up to 500.")] public List<SheetSpecArguments> Sheets { get; set; } = new();
    [Description("Title block type ID. Default: the first title block of the project. Use name none for sheets without a title block.")] public long? TitleBlockTypeId { get; set; }
    public string? TitleBlockTypeName { get; set; }
}

public sealed class ChangeTitleBlockArguments : WriteArgumentsBase
{
    public List<long> SheetIds { get; set; } = new();
    public long? TitleBlockTypeId { get; set; }
    public string? TitleBlockTypeName { get; set; }
    [Description("Place the title block on sheets that have none. Default true.")] public bool? AddIfMissing { get; set; }
}

public sealed class AlignViewportsArguments : WriteArgumentsBase
{
    [Description("Viewports on one sheet.")] public List<long> ViewportIds { get; set; } = new();
    [Description("left, right, top, bottom, hcenter (centres on a vertical line) or vcenter (centres on a horizontal line).")] public string Alignment { get; set; } = "left";
    [Description("Viewport the others align to. Default: the first in the list.")] public long? ReferenceViewportId { get; set; }
}

public sealed class PlaceScheduleOnSheetArguments : WriteArgumentsBase
{
    public long SheetId { get; set; }
    public long? ScheduleId { get; set; }
    public string? ScheduleName { get; set; }
    [Description("Position of the schedule top-left corner on the sheet, millimetres.")] public double XMm { get; set; }
    public double YMm { get; set; }
}

public sealed class RenameViewsArguments : WriteArgumentsBase
{
    [Description("views (view names), sheet_names or sheet_numbers. Default views.")] public string? Target { get; set; }
    [Description("Views or sheets to rename. When empty, every non-template view or every sheet of the project is used.")] public List<long>? ElementIds { get; set; }
    [Description("Regular expression to find. Optional.")] public string? Pattern { get; set; }
    [Description("Replacement text (groups like $1 work). Used with pattern.")] public string? Replacement { get; set; }
    public string? Prefix { get; set; }
    public string? Suffix { get; set; }
    [Description("Ignore case in the pattern. Default true.")] public bool? IgnoreCase { get; set; }
}

public sealed class CreateStirrupsArguments : WriteArgumentsBase
{
    [Description("Beam or column (a structural family instance with a prismatic rectangular body).")] public long HostId { get; set; }
    public long? BarTypeId { get; set; }
    public string? BarTypeName { get; set; }
    [Description("Clear cover in millimetres. Default 25.")] public double CoverMm { get; set; } = 25;
    [Description("Stirrup spacing in the middle zone, millimetres.")] public double SpacingMm { get; set; }
    [Description("Length of the dense zone at each end, millimetres. Optional.")] public double EndZoneLengthMm { get; set; }
    [Description("Stirrup spacing in the dense end zones, millimetres. Needed with endZoneLengthMm.")] public double EndSpacingMm { get; set; }
}

public sealed class CreateLongitudinalBarsArguments : WriteArgumentsBase
{
    public long HostId { get; set; }
    public long? BarTypeId { get; set; }
    public string? BarTypeName { get; set; }
    public double CoverMm { get; set; } = 25;
    [Description("Diameter of the stirrups the bars sit inside, millimetres. Default 8.")] public double StirrupDiameterMm { get; set; } = 8;
    [Description("Bars on the +u face (top of a beam), corners included. 0 for none.")] public int TopCount { get; set; }
    [Description("Bars on the -u face (bottom of a beam), corners included. 0 for none.")] public int BottomCount { get; set; }
    [Description("Extra bars on each side face between the top and bottom rows. Default 0.")] public int SideCountEach { get; set; }
}

public sealed class SetRebarLayoutArguments : WriteArgumentsBase
{
    [Description("Rebar element IDs.")] public List<long> ElementIds { get; set; } = new();
    [Description("single, fixed_number, maximum_spacing, number_with_spacing or minimum_clear_spacing.")] public string Layout { get; set; } = "maximum_spacing";
    public int? Count { get; set; }
    public double? SpacingMm { get; set; }
    public double? ArrayLengthMm { get; set; }
    public bool? BarsOnNormalSide { get; set; }
    public bool? IncludeFirstBar { get; set; }
    public bool? IncludeLastBar { get; set; }
}

public sealed class SetRebarCoverArguments : WriteArgumentsBase
{
    public List<long> HostIds { get; set; } = new();
    public long? CoverTypeId { get; set; }
    public string? CoverTypeName { get; set; }
    [Description("Faces to set: top, bottom, other. Default all three.")] public List<string>? Faces { get; set; }
}

public sealed class GetRebarQuantitiesArguments
{
    [Description("Host elements. Default: every rebar in the project.")] public List<long>? HostIds { get; set; }
    [Description("Steel density in kg per cubic metre. Default 7850.")] public double DensityKgM3 { get; set; } = 7850;
}

public sealed class CreatePhaseFilterArguments : WriteArgumentsBase
{
    public string Name { get; set; } = "";
    [Description("How each status is shown: by_category, overridden or not_displayed. Defaults: new/existing by_category, demolished overridden, temporary by_category.")]
    public string? New { get; set; }
    public string? Existing { get; set; }
    public string? Demolished { get; set; }
    public string? Temporary { get; set; }
}

public sealed class SetViewPhaseArguments : WriteArgumentsBase
{
    public List<long> ViewIds { get; set; } = new();
    public string? PhaseName { get; set; }
    public string? PhaseFilterName { get; set; }
}

public sealed class GetDesignOptionsArguments { }
