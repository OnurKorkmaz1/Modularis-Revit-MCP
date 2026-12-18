using Modularis.Revit.Mcp.Contracts;

namespace Modularis.Revit.Mcp.Tools.Packs;

public static class ToolPackCatalog
{
    public static IReadOnlyList<ToolPackDefinition> All { get; } =
    [
        new(McpToolPacks.Connection, "Connection", "Revit sessions and MCP bridge diagnostics."),
        new(McpToolPacks.Annotation, "Annotation", "Dimensions, tags, text notes, datums and annotation cleanup."),
        new(McpToolPacks.Coordination, "Coordination", "Links, interference analysis and coordination workflows."),
        new(McpToolPacks.Data, "Data", "Parameters, model data and structured inspection."),
        new(McpToolPacks.FamilyEditor, "Family Editor", "Family, type and family-editor workflows."),
        new(McpToolPacks.IssueExport, "Issue / Export", "Warnings, issues and model/export deliverables."),
        new(McpToolPacks.Mep, "MEP", "Mechanical, electrical and plumbing workflows."),
        new(McpToolPacks.ModelManagement, "Model Management", "Model health, worksharing, materials and project maintenance."),
        new(McpToolPacks.Modelling, "Modelling", "Create and modify model elements."),
        new(McpToolPacks.Reporting, "Reporting", "Reports, statistics and audit results."),
        new(McpToolPacks.Selection, "Selection", "Selection, visibility and navigation actions."),
        new(McpToolPacks.Structural, "Structural", "Structural modelling and analysis workflows."),
        new(McpToolPacks.Sustainability, "Sustainability", "Sustainability and performance workflows."),
        new(McpToolPacks.ViewsSheets, "Views & Sheets", "Views, viewports, sheets, schedules and templates."),
        new(McpToolPacks.Warnings, "Warnings", "Revit warning inspection and resolution workflows.")
    ];

    // This product exposes every pack. No licence or edition filtering is applied.
    public static bool IsEnabled(string packKey) => All.Any(pack => pack.Key == packKey);

    /// <summary>Pack of a tool. Read from McpToolMetadataTable, the single source of tool metadata.</summary>
    public static string ResolvePack(string toolId) => McpToolCapabilityCatalog.ResolvePack(toolId);
}
