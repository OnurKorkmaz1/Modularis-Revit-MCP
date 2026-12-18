using System;
using System.Collections.Generic;
using System.ComponentModel;

namespace Modularis.Revit.Mcp.Contracts;

// ---- Sheets ----
public sealed class DuplicateSheetArguments : WriteArgumentsBase
{
    [Description("Sheet to copy.")] public long SourceSheetId { get; set; }
    [Description("Number of the new sheet.")] public string NewNumber { get; set; } = "";
    [Description("Name of the new sheet. Default: the source name.")] public string? NewName { get; set; }
    [Description("What happens to the views: none (empty sheet), duplicate, withdetailing, asdependent. A view can be on one sheet only, so the copies get their own duplicated views. Default none.")] public string? ViewMode { get; set; }
    [Description("Place the schedules of the source sheet on the new sheet. Default true.")] public bool CopySchedules { get; set; } = true;
    [Description("Copy the editable sheet parameters (drawn by, checked by and so on). Default true.")] public bool CopyParameters { get; set; } = true;
}

public sealed class SheetNumberMappingArguments
{
    public long SheetId { get; set; }
    public string NewNumber { get; set; } = "";
}

public sealed class RenumberSheetsArguments : WriteArgumentsBase
{
    [Description("Explicit new numbers. When given, the other options are ignored.")] public List<SheetNumberMappingArguments>? Mapping { get; set; }
    [Description("Sheets to renumber in this order. Default: all sheets, ordered by their current number.")] public List<long>? SheetIds { get; set; }
    [Description("Only sheets whose number starts with this text (for example A-).")] public string? OnlyWithPrefix { get; set; }
    [Description("Text before the new numbers, for example A-.")] public string? Prefix { get; set; }
    [Description("First number. Default 1.")] public int StartNumber { get; set; } = 1;
    [Description("Step between numbers. Default 1.")] public int Step { get; set; } = 1;
    [Description("Minimum digits, zero padded. Default 2.")] public int Digits { get; set; } = 2;
}

public sealed class PlaceholderSheetItemArguments
{
    public string Number { get; set; } = "";
    public string Name { get; set; } = "";
}

public sealed class CreatePlaceholderSheetArguments : WriteArgumentsBase
{
    [Description("Placeholder sheets to create, up to 200.")] public List<PlaceholderSheetItemArguments> Items { get; set; } = new();
}

public sealed class AssignRevisionToSheetArguments : WriteArgumentsBase
{
    public long? RevisionId { get; set; }
    [Description("Revision sequence number, as get_project_standards or the revision table shows it.")] public int? RevisionNumber { get; set; }
    [Description("Revision description (exact).")] public string? RevisionDescription { get; set; }
    [Description("Sheets that receive the revision, up to 1000.")] public List<long> SheetIds { get; set; } = new();
    [Description("Remove the revision from the sheets instead of adding it.")] public bool Remove { get; set; }
}

public sealed class GetTitleblockParametersArguments
{
    [Description("Sheets to read. Default: all sheets (up to maxSheets).")] public List<long>? SheetIds { get; set; }
    [Description("Maximum sheets read. Default 100.")] public int MaxSheets { get; set; } = 100;
    [Description("Only these parameter names. Default: all.")] public List<string>? ParameterNames { get; set; }
}

public sealed class TitleblockParameterChangeArguments
{
    [Description("Sheet whose parameters change.")] public long SheetId { get; set; }
    [Description("Parameter name to value. Looked up on the sheet first, then on its title block.")] public Dictionary<string, string> Values { get; set; } = new();
}

public sealed class SetTitleblockParametersArguments : WriteArgumentsBase
{
    [Description("Changes per sheet, up to 500 sheets.")] public List<TitleblockParameterChangeArguments> Changes { get; set; } = new();
}

// ---- View templates ----
public sealed class ListViewTemplatesArguments
{
    [Description("Only templates for this view type: FloorPlan, CeilingPlan, Elevation, Section, ThreeD, AreaPlan, EngineeringPlan, DraftingView, Schedule.")] public string? ViewType { get; set; }
}

public sealed class CreateViewTemplateFromViewArguments : WriteArgumentsBase
{
    public long ViewId { get; set; }
    public string Name { get; set; } = "";
}

public sealed class DuplicateViewTemplateArguments : WriteArgumentsBase
{
    public long? TemplateId { get; set; }
    public string? TemplateName { get; set; }
    public string NewName { get; set; } = "";
}

public sealed class DeleteViewTemplateArguments : WriteArgumentsBase
{
    public long? TemplateId { get; set; }
    public string? TemplateName { get; set; }
    [Description("Delete even when views still use the template (they keep their current settings). Default false.")] public bool Force { get; set; }
}

// ---- Saved selections ----
public sealed class SaveSelectionArguments : WriteArgumentsBase
{
    public string Name { get; set; } = "";
    [Description("Elements to save. To save the current selection, read it first with get_selected_elements.")] public List<long> ElementIds { get; set; } = new();
    [Description("Replace the content of an existing selection with the same name. Default false.")] public bool Overwrite { get; set; }
}

public sealed class ListSavedSelectionsArguments { }

public sealed class LoadSelectionArguments
{
    public long? SelectionId { get; set; }
    public string? Name { get; set; }
    [Description("Add to the current selection instead of replacing it. Default false.")] public bool Add { get; set; }
}

public sealed class DeleteSavedSelectionArguments : WriteArgumentsBase
{
    public long? SelectionId { get; set; }
    public string? Name { get; set; }
    [Description("Delete even when a view filter uses the selection. Default false.")] public bool Force { get; set; }
}

// ---- Groups and assemblies ----
public sealed class GetGroupsArguments
{
    [Description("List the members of this group instance.")] public long? GroupId { get; set; }
    [Description("model or detail. Default both.")] public string? Kind { get; set; }
}

public sealed class GetAssembliesArguments
{
    [Description("List the members of this assembly.")] public long? AssemblyId { get; set; }
}

// ---- Exports ----
public sealed class ExportDgnArguments
{
    public string Folder { get; set; } = "";
    public string FileName { get; set; } = "export";
    [Description("Views or sheets. Default: active view.")] public List<long>? ViewIds { get; set; }
}


public sealed class ExportDwfArguments
{
    public string Folder { get; set; } = "";
    public string FileName { get; set; } = "export";
    [Description("Views or sheets. Default: active view.")] public List<long>? ViewIds { get; set; }
}


public sealed class ExportFbxArguments
{
    public string Folder { get; set; } = "";
    public string FileName { get; set; } = "export";
    [Description("Views or sheets. Default: active view.")] public List<long>? ViewIds { get; set; }
}


public sealed class ExportGbxmlArguments
{
    public string Folder { get; set; } = "";
    public string FileName { get; set; } = "energy-model";
}

public sealed class ExportRoomDataArguments
{
    public string Folder { get; set; } = "";
    public string? FileName { get; set; }
    [Description("csv or json. Default csv.")] public string? Format { get; set; }
    public string? LevelName { get; set; }
    [Description("Extra room parameters to include by name.")] public List<string>? ExtraParameters { get; set; }
}

public sealed class ExportElementsDataArguments
{
    public string Folder { get; set; } = "";
    public string? FileName { get; set; }
    [Description("Category such as OST_Walls or Walls.")] public string Category { get; set; } = "";
    public string? LevelName { get; set; }
    [Description("Parameter names to include (instance, then type). Default: Family, Type, Level, Mark, Comments.")] public List<string>? Parameters { get; set; }
    [Description("csv or json. Default csv.")] public string? Format { get; set; }
    [Description("Maximum rows. Default 50000.")] public int MaxRows { get; set; } = 50000;
}

public sealed class CreateViewSheetSetArguments : WriteArgumentsBase
{
    public string Name { get; set; } = "";
    [Description("Views and sheets in the set.")] public List<long> ViewIds { get; set; } = new();
    [Description("Replace a set with the same name. Default false.")] public bool Overwrite { get; set; }
}

public sealed class GetPrintSettingsArguments { }
