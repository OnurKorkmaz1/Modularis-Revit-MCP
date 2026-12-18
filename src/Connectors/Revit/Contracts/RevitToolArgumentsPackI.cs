using System;
using System.Collections.Generic;
using System.ComponentModel;

namespace Modularis.Revit.Mcp.Contracts;

/// <summary>Source of the model a read tool works on: a .rvt file read in the background, or the active project when no path is given.</summary>
public abstract class ModelSourceArguments
{
    [Description("Absolute path of a .rvt file. Revit opens it in the background (no tab is shown) and closes it afterwards. Omit to use the active project.")] public string? Path { get; set; }
    [Description("For workshared files: preserve (default) or discard worksets when detaching.")] public string? Worksets { get; set; }
    [Description("For workshared files: all (default), none or last_viewed.")] public string? OpenWorksets { get; set; }
}

public sealed class CloseModelArguments
{
    [Description("Document id returned by open_model_detached or batch tools.")] public string? DocumentId { get; set; }
    [Description("Absolute path of the open file.")] public string? Path { get; set; }
    [Description("Save the file before closing. Default false.")] public bool Save { get; set; }
    [Description("Close even when the file has unsaved changes. Default false.")] public bool DiscardChanges { get; set; }
}

public sealed class ExtractModelDataArguments : ModelSourceArguments
{
    [Description("Categories such as Walls or OST_Floors. Default: all model categories.")] public List<string>? Categories { get; set; }
    public string? LevelName { get; set; }
    [Description("Parameter names to include for every element (instance first, then type).")] public List<string>? Parameters { get; set; }
    [Description("Include the bounding box in millimetres. Default true.")] public bool IncludeBoundingBox { get; set; } = true;
    [Description("Maximum elements. Default 50000.")] public int MaxItems { get; set; } = 50000;
    [Description("Absolute path of the .json or .csv file to write. Without it the rows come back inline, so set it for anything large.")] public string? OutputPath { get; set; }
    [Description("Rows returned in the reply when OutputPath is set. Default 20.")] public int InlineRows { get; set; } = 20;
}

public sealed class ExtractLevelsAndGridsArguments : ModelSourceArguments
{
    [Description("Absolute path of the .json file to write. Optional; the result is small.")] public string? OutputPath { get; set; }
}

public sealed class ExtractGeometrySummaryArguments : ModelSourceArguments
{
    [Description("Categories such as Walls, Floors, Rooms. Default: walls, floors, ceilings, roofs, rooms, columns and framing.")] public List<string>? Categories { get; set; }
    public string? LevelName { get; set; }
    [Description("Maximum elements. Default 20000.")] public int MaxItems { get; set; } = 20000;
    [Description("Absolute path of the .json file to write.")] public string? OutputPath { get; set; }
    [Description("Rows returned in the reply when OutputPath is set. Default 20.")] public int InlineRows { get; set; } = 20;
}

public sealed class BatchProcessFilesArguments
{
    [Description("Absolute paths of .rvt files. Give files or folder when starting a job.")] public List<string>? Files { get; set; }
    [Description("Folder to scan for .rvt files. Backup files such as name.0001.rvt are skipped.")] public string? Folder { get; set; }
    public bool Recursive { get; set; }
    [Description("Continue a job started earlier: only jobId is needed.")] public string? JobId { get; set; }
    [Description("Any of: extract_model_data, levels_and_grids, geometry_summary, ifc, dwg_sheets.")] public List<string>? Tasks { get; set; }
    [Description("Absolute output folder. Outputs are named 001_<model>__<task>.")] public string? OutputFolder { get; set; }
    public List<string>? Categories { get; set; }
    public List<string>? Parameters { get; set; }
    [Description("preserve (default) or discard.")] public string? Worksets { get; set; }
    [Description("all (default), none or last_viewed.")] public string? OpenWorksets { get; set; }
    [Description("IFC2x3 or IFC4. Default IFC4.")] public string? IfcVersion { get; set; }
    [Description("Stop starting new files after this many seconds, then call again with jobId. Default 120, range 10 to 1500.")] public int TimeBudgetSeconds { get; set; } = 120;
    [Description("Keep going after a file fails. Default true.")] public bool ContinueOnError { get; set; } = true;
}

public sealed class GetJobStatusArguments
{
    [Description("Job id. Omit to list the jobs of this Revit session.")] public string? JobId { get; set; }
    [Description("Output folder of the job, to read its saved state after Revit was restarted.")] public string? OutputFolder { get; set; }
    [Description("List the per-file results. Default true.")] public bool IncludeFiles { get; set; } = true;
}
