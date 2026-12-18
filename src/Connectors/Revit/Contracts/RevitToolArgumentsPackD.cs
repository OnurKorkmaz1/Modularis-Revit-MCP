using System;
using System.Collections.Generic;
using System.ComponentModel;

namespace Modularis.Revit.Mcp.Contracts;

public sealed class NamingRuleArguments
{
    [Description("view, view_template, sheet_number, sheet_name, level, grid, workset, material, family or type.")] public string Target { get; set; } = "view";
    [Description("Regular expression the whole name must match, for example ^[A-Z]{2}-\\d{3}$.")] public string Pattern { get; set; } = "";
    [Description("For target type or family: limit to this category, for example OST_Walls.")] public string? Category { get; set; }
}

public sealed class CheckNamingArguments
{
    public List<NamingRuleArguments> Rules { get; set; } = new();
    [Description("Maximum violations reported per rule. Default 100.")] public int Limit { get; set; } = 100;
}

public sealed class AuditViewsArguments
{
    [Description("Also count schedules and legends as views that should be on sheets. Default false.")] public bool IncludeSchedules { get; set; }
    [Description("Maximum items listed per finding. Default 100.")] public int Limit { get; set; } = 100;
}

public sealed class AuditFamiliesArguments
{
    [Description("Maximum items listed per finding. Default 100.")] public int Limit { get; set; } = 100;
}

public sealed class AuditCadImportsArguments
{
    public int Limit { get; set; } = 100;
}

public sealed class GetModelFileReportArguments { }

public sealed class FindClashesArguments
{
    [Description("Categories of the first group, for example OST_Walls. Alternative: elementIdsA.")] public List<string>? CategoriesA { get; set; }
    [Description("Categories of the second group. Default: the first group is checked against itself.")] public List<string>? CategoriesB { get; set; }
    public List<long>? ElementIdsA { get; set; }
    public List<long>? ElementIdsB { get; set; }
    [Description("Ignore clashes smaller than this volume in cubic centimetres. Default 1.")] public double MinVolumeCm3 { get; set; } = 1;
    [Description("Skip pairs whose geometry is joined and pairs where one is the host of the other. Default true.")] public bool? SkipJoined { get; set; }
    [Description("Compute the clash volume and centre point (up to 300 clashes). Default true.")] public bool? ComputeVolume { get; set; }
    [Description("Maximum clashes returned. Default 200.")] public int Limit { get; set; } = 200;
}

public sealed class CheckoutElementsArguments
{
    public List<long> ElementIds { get; set; } = new();
}

public sealed class CreateLocalCopyArguments
{
    [Description("Absolute path of the central .rvt file.")] public string CentralPath { get; set; } = "";
    [Description("Absolute path of the new local .rvt file.")] public string LocalPath { get; set; } = "";
    [Description("Replace the local file when it exists. Default false.")] public bool Overwrite { get; set; }
}

public sealed class OpenModelDetachedArguments
{
    [Description("Absolute path of the .rvt file, usually a central model.")] public string Path { get; set; } = "";
    [Description("preserve (keep worksets, default) or discard.")] public string? Worksets { get; set; }
    [Description("all, none or last_viewed. Which worksets to open. Default all.")] public string? OpenWorksets { get; set; }
    [Description("Run a Revit audit while opening. Default false.")] public bool Audit { get; set; }
}
