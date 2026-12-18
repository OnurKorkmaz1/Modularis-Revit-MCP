using System;
using System.Collections.Generic;
using System.ComponentModel;

namespace Modularis.Revit.Mcp.Contracts;

// Arguments of the Revit tools outside the Family pack: one class per tool (auto_dimension_* share one),
// used by the gateway as the MCP input schema and by the plug-in to read the request. Types and defaults
// follow what the plug-in reads; descriptions come from the former gateway classes.

public sealed class AlignAnnotationsArguments
{
    public long? ViewId { get; set; }
    public long[] ElementIds { get; set; } = Array.Empty<long>();
    public string Alignment { get; set; } = "left";
    [Description("Preview without changing the model.")]
    public bool DryRun { get; set; }
    [Description("Execution safety envelope. Model writes require expectedDocumentId, expectedRevision, and a unique idempotencyKey from fresh project context.")]
    public McpExecutionOptions Execution { get; set; } = new();
}

public sealed class AutoDimensionArguments
{
    public long? ViewId { get; set; }
    public long[] ElementIds { get; set; } = Array.Empty<long>();
    public string[] Categories { get; set; } = Array.Empty<string>();
    public string Direction { get; set; } = "horizontal";
    public double OffsetMm { get; set; } = 500;
    public bool DryRun { get; set; }
    [Description("Execution safety envelope. Model writes require expectedDocumentId, expectedRevision, and a unique idempotencyKey from fresh project context.")]
    public McpExecutionOptions Execution { get; set; } = new();
}

public sealed class CheckAnnotationClashesArguments
{
    [Description("Optional view ID. Defaults to the active view.")]
    public long? ViewId { get; set; }
    [Description("Maximum annotation count. Defaults to 500 and is capped at 2000.")]
    public int? Limit { get; set; }
    [Description("Execution safety envelope. Model writes require expectedDocumentId, expectedRevision, and a unique idempotencyKey from fresh project context.")]
    public McpExecutionOptions Execution { get; set; } = new();
}

public sealed class CreateDetailLinesSegment
{
    public double StartXMm { get; set; }
    public double StartYMm { get; set; }
    public double StartZMm { get; set; }
    public double EndXMm { get; set; }
    public double EndYMm { get; set; }
    public double EndZMm { get; set; }
}

public sealed class CreateDetailLinesArguments
{
    public long? ViewId { get; set; }
    public CreateDetailLinesSegment[] Segments { get; set; } = Array.Empty<CreateDetailLinesSegment>();
    [Description("Execution safety envelope. Model writes require expectedDocumentId, expectedRevision, and a unique idempotencyKey from fresh project context.")]
    public McpExecutionOptions Execution { get; set; } = new();
}

public sealed class CreateDimensionsArguments
{
    public long? ViewId { get; set; }
    public long[] ElementIds { get; set; } = Array.Empty<long>();
    public double StartXMm { get; set; }
    public double StartYMm { get; set; }
    public double StartZMm { get; set; }
    public double EndXMm { get; set; }
    public double EndYMm { get; set; }
    public double EndZMm { get; set; }
    public long? DimensionTypeId { get; set; }
    [Description("Execution safety envelope. Model writes require expectedDocumentId, expectedRevision, and a unique idempotencyKey from fresh project context.")]
    public McpExecutionOptions Execution { get; set; } = new();
}

public sealed class CreateFilledRegionPoint
{
    public double XMm { get; set; }
    public double YMm { get; set; }
    public double ZMm { get; set; }
}

public sealed class CreateFilledRegionLoop
{
    public CreateFilledRegionPoint[] Points { get; set; } = Array.Empty<CreateFilledRegionPoint>();
}

public sealed class CreateFilledRegionArguments
{
    public long? ViewId { get; set; }
    public long? TypeId { get; set; }
    public CreateFilledRegionLoop[] Loops { get; set; } = Array.Empty<CreateFilledRegionLoop>();
    public bool IsMasking { get; set; }
    [Description("Execution safety envelope. Model writes require expectedDocumentId, expectedRevision, and a unique idempotencyKey from fresh project context.")]
    public McpExecutionOptions Execution { get; set; } = new();
}

public sealed class CreateLinePatternSegment
{
    public string Type { get; set; } = "Dash";
    public double LengthMm { get; set; }
}

public sealed class CreateLinePatternArguments
{
    public string Name { get; set; } = string.Empty;
    public CreateLinePatternSegment[] Segments { get; set; } = Array.Empty<CreateLinePatternSegment>();
    public bool Overwrite { get; set; }
    [Description("Execution safety envelope. Model writes require expectedDocumentId, expectedRevision, and a unique idempotencyKey from fresh project context.")]
    public McpExecutionOptions Execution { get; set; } = new();
}

public sealed class CreateLineStyleArguments
{
    public string Name { get; set; } = string.Empty;
    public string Color { get; set; } = "#000000";
    public int Weight { get; set; } = 1;
    public string? Pattern { get; set; }
    [Description("Execution safety envelope. Model writes require expectedDocumentId, expectedRevision, and a unique idempotencyKey from fresh project context.")]
    public McpExecutionOptions Execution { get; set; } = new();
}

public sealed class CreateSpotDimensionsArguments
{
    public long? ViewId { get; set; }
    public long? ElementId { get; set; }
    public double XMm { get; set; }
    public double YMm { get; set; }
    public double ZMm { get; set; }
    public bool AddLeader { get; set; }
    [Description("Preview without changing the model.")]
    public bool DryRun { get; set; }
    [Description("Execution safety envelope. Model writes require expectedDocumentId, expectedRevision, and a unique idempotencyKey from fresh project context.")]
    public McpExecutionOptions Execution { get; set; } = new();
}

public sealed class CreateTextNoteArguments
{
    public long? ViewId { get; set; }
    public string Text { get; set; } = string.Empty;
    public double XMm { get; set; }
    public double YMm { get; set; }
    public double ZMm { get; set; }
    public long? TextTypeId { get; set; }
    [Description("Execution safety envelope. Model writes require expectedDocumentId, expectedRevision, and a unique idempotencyKey from fresh project context.")]
    public McpExecutionOptions Execution { get; set; } = new();
}

public sealed class CreateTextStyleArguments
{
    public string Name { get; set; } = string.Empty;
    public long? BaseTypeId { get; set; }
    public string? Font { get; set; }
    public double? SizeMm { get; set; }
    public string? Color { get; set; }
    public bool? Bold { get; set; }
    public bool? Italic { get; set; }
    public bool? Underline { get; set; }
    [Description("Execution safety envelope. Model writes require expectedDocumentId, expectedRevision, and a unique idempotencyKey from fresh project context.")]
    public McpExecutionOptions Execution { get; set; } = new();
}

public sealed class DeleteHiddenAnnotationsArguments
{
    [Description("Optional view ID. Defaults to the active view.")]
    public long? ViewId { get; set; }
    public bool DryRun { get; set; }
    [Description("Execution safety envelope. Model writes require expectedDocumentId, expectedRevision, and a unique idempotencyKey from fresh project context.")]
    public McpExecutionOptions Execution { get; set; } = new();
}

public sealed class FindReplaceTextArguments
{
    public long? ViewId { get; set; }
    public string Find { get; set; } = string.Empty;
    public string Replace { get; set; } = string.Empty;
    public bool DryRun { get; set; }
    [Description("Execution safety envelope. Model writes require expectedDocumentId, expectedRevision, and a unique idempotencyKey from fresh project context.")]
    public McpExecutionOptions Execution { get; set; } = new();
}

public sealed class FindUntaggedElementsArguments
{
    public long? ViewId { get; set; }
    public string[] Categories { get; set; } = Array.Empty<string>();
    public int? Limit { get; set; }
}

public sealed class FitRoomTagsArguments
{
    public long? ViewId { get; set; }
    [Description("Preview without changing the model.")]
    public bool DryRun { get; set; }
    [Description("Execution safety envelope. Model writes require expectedDocumentId, expectedRevision, and a unique idempotencyKey from fresh project context.")]
    public McpExecutionOptions Execution { get; set; } = new();
}

public sealed class GetAnnotationsArguments
{
    [Description("Optional view ID. Defaults to the active view.")]
    public long? ViewId { get; set; }
    [Description("Maximum annotation count. Defaults to 500 and is capped at 2000.")]
    public int? Limit { get; set; }
    [Description("Execution safety envelope. Model writes require expectedDocumentId, expectedRevision, and a unique idempotencyKey from fresh project context.")]
    public McpExecutionOptions Execution { get; set; } = new();
}

public sealed class GetSpotDimensionsArguments
{
    [Description("Optional view ID. Defaults to the active view.")]
    public long? ViewId { get; set; }
    [Description("Maximum annotation count. Defaults to 500 and is capped at 2000.")]
    public int? Limit { get; set; }
    [Description("Execution safety envelope. Model writes require expectedDocumentId, expectedRevision, and a unique idempotencyKey from fresh project context.")]
    public McpExecutionOptions Execution { get; set; } = new();
}

public sealed class GetTagsArguments
{
    [Description("Optional view ID. Defaults to the active view.")]
    public long? ViewId { get; set; }
    [Description("Maximum annotation count. Defaults to 500 and is capped at 2000.")]
    public int? Limit { get; set; }
    [Description("Execution safety envelope. Model writes require expectedDocumentId, expectedRevision, and a unique idempotencyKey from fresh project context.")]
    public McpExecutionOptions Execution { get; set; } = new();
}

public sealed class GetTextNotesArguments
{
    public long? ViewId { get; set; }
    public string? Search { get; set; }
    public int? Limit { get; set; }
}

public sealed class ModifyDetailLinesArguments
{
    public long? ViewId { get; set; }
    public long[] ElementIds { get; set; } = Array.Empty<long>();
    public double? EndXMm { get; set; }
    public double? EndYMm { get; set; }
    public double? EndZMm { get; set; }
    public long? LineStyleId { get; set; }
    [Description("Execution safety envelope. Model writes require expectedDocumentId, expectedRevision, and a unique idempotencyKey from fresh project context.")]
    public McpExecutionOptions Execution { get; set; } = new();
}

public sealed class OverrideDimensionsByValueArguments
{
    public long? ViewId { get; set; }
    public double? MinValueMm { get; set; }
    public double? MaxValueMm { get; set; }
    public string Color { get; set; } = "#FF0000";
    public string Mode { get; set; } = "set";
    public bool DryRun { get; set; }
    [Description("Execution safety envelope. Model writes require expectedDocumentId, expectedRevision, and a unique idempotencyKey from fresh project context.")]
    public McpExecutionOptions Execution { get; set; } = new();
}

public sealed class RemoveAnnotationsInViewArguments
{
    [Description("Optional view ID. Defaults to the active view.")]
    public long? ViewId { get; set; }
    [Description("Maximum annotation count. Defaults to 500 and is capped at 2000.")]
    public int? Limit { get; set; }
    public bool DryRun { get; set; }
    [Description("Execution safety envelope. Model writes require expectedDocumentId, expectedRevision, and a unique idempotencyKey from fresh project context.")]
    public McpExecutionOptions Execution { get; set; } = new();
}

public sealed class RemoveEmptyTagsArguments
{
    [Description("Optional view ID. Defaults to the active view.")]
    public long? ViewId { get; set; }
    [Description("Maximum annotation count. Defaults to 500 and is capped at 2000.")]
    public int? Limit { get; set; }
    public bool DryRun { get; set; }
    [Description("Execution safety envelope. Model writes require expectedDocumentId, expectedRevision, and a unique idempotencyKey from fresh project context.")]
    public McpExecutionOptions Execution { get; set; } = new();
}

public sealed class SetDatumExtentsArguments
{
    public long? ViewId { get; set; }
    public long[] GridIds { get; set; } = Array.Empty<long>();
    public string Extents { get; set; } = "2D";
    public string Side { get; set; } = "both";
    [Description("Execution safety envelope. Model writes require expectedDocumentId, expectedRevision, and a unique idempotencyKey from fresh project context.")]
    public McpExecutionOptions Execution { get; set; } = new();
}

public sealed class SetDatumLeadersArguments
{
    public long? ViewId { get; set; }
    public long[] ElementIds { get; set; } = Array.Empty<long>();
    public string State { get; set; } = "show";
    public string Side { get; set; } = "both";
    [Description("Preview without changing the model.")]
    public bool DryRun { get; set; }
    [Description("Execution safety envelope. Model writes require expectedDocumentId, expectedRevision, and a unique idempotencyKey from fresh project context.")]
    public McpExecutionOptions Execution { get; set; } = new();
}

public sealed class TagElementsInViewArguments
{
    public long? ViewId { get; set; }
    public string[] Categories { get; set; } = Array.Empty<string>();
    public bool AddLeader { get; set; }
    [Description("Preview without changing the model.")]
    public bool DryRun { get; set; }
    [Description("Execution safety envelope. Model writes require expectedDocumentId, expectedRevision, and a unique idempotencyKey from fresh project context.")]
    public McpExecutionOptions Execution { get; set; } = new();
}

public sealed class TagElementsTaggedElement
{
    public long ElementId { get; set; }
    public double XMm { get; set; }
    public double YMm { get; set; }
    public double ZMm { get; set; }
    public long? TagTypeId { get; set; }
}

public sealed class TagElementsArguments
{
    public long? ViewId { get; set; }
    public TagElementsTaggedElement[] Elements { get; set; } = Array.Empty<TagElementsTaggedElement>();
    public bool AddLeader { get; set; }
    public long? TagTypeId { get; set; }
    [Description("Execution safety envelope. Model writes require expectedDocumentId, expectedRevision, and a unique idempotencyKey from fresh project context.")]
    public McpExecutionOptions Execution { get; set; } = new();
}

public sealed class ToggleGridBubblesArguments
{
    public long? ViewId { get; set; }
    public long[] GridIds { get; set; } = Array.Empty<long>();
    public string State { get; set; } = "swap";
    public string Side { get; set; } = "both";
    [Description("Execution safety envelope. Model writes require expectedDocumentId, expectedRevision, and a unique idempotencyKey from fresh project context.")]
    public McpExecutionOptions Execution { get; set; } = new();
}

public sealed class UpdateTextNotesUpdate
{
    public long ElementId { get; set; }
    public string Text { get; set; } = string.Empty;
}

public sealed class UpdateTextNotesArguments
{
    public UpdateTextNotesUpdate[] Updates { get; set; } = Array.Empty<UpdateTextNotesUpdate>();
    public bool DryRun { get; set; }
    [Description("Execution safety envelope. Model writes require expectedDocumentId, expectedRevision, and a unique idempotencyKey from fresh project context.")]
    public McpExecutionOptions Execution { get; set; } = new();
}

public sealed class GetProjectContextArguments
{
    [Description("Maximum selected elements returned. Defaults to 50 and is capped at 200.")]
    public int SelectionLimit { get; set; } = 50;
    [Description("Maximum model categories returned. Defaults to 30 and is capped at 100.")]
    public int CategoryLimit { get; set; } = 30;
    [Description("Include model element and category counts. Disable for a faster lightweight snapshot.")]
    public bool IncludeModelSummary { get; set; } = true;
}

public sealed class CheckModelInterferencesArguments
{
    public string FirstCategory { get; set; } = string.Empty;
    public string SecondCategory { get; set; } = string.Empty;
    public int? Limit { get; set; }
}

public sealed class GetChildrenForElementsArguments
{
    [Description("Revit element IDs to inspect.")]
    public long[]? ElementIds { get; set; } = Array.Empty<long>();
}

public sealed class GetElementsByProximityArguments
{
    public long? ElementId { get; set; }
    public double? XMm { get; set; }
    public double? YMm { get; set; }
    public double? ZMm { get; set; }
    public double RadiusMm { get; set; } = 500;
    public string? Category { get; set; }
    public int? Limit { get; set; }
}

public sealed class GetHostElementsArguments
{
    [Description("Revit element IDs to inspect.")]
    public long[]? ElementIds { get; set; } = Array.Empty<long>();
}

public sealed class GetInterferenceCandidatesArguments
{
    [Description("Optional category filter, for example Walls or Ducts.")]
    public string? Category { get; set; }
    [Description("Maximum number of candidate pairs. Defaults to 200.")]
    public int? Limit { get; set; }
}

public sealed class BatchSetParametersArguments
{
    public long[] ElementIds { get; set; } = Array.Empty<long>();
    public string ParameterName { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public bool DryRun { get; set; }
    [Description("Execution safety envelope. Model writes require expectedDocumentId, expectedRevision, and a unique idempotencyKey from fresh project context.")]
    public McpExecutionOptions Execution { get; set; } = new();
}

public sealed class GetBoundaryLinesArguments
{
    [Description("Revit element IDs to inspect.")]
    public long[]? ElementIds { get; set; } = Array.Empty<long>();
}

public sealed class GetBoundingBoxesArguments
{
    [Description("Revit element IDs to inspect.")]
    public long[]? ElementIds { get; set; } = Array.Empty<long>();
}

public sealed class GetElementClassesArguments
{
    [Description("Revit element IDs to inspect.")]
    public long[]? ElementIds { get; set; } = Array.Empty<long>();
}

public sealed class GetElementContextArguments
{
    [Description("Revit element ID.")]
    public long ElementId { get; set; }
}

public sealed class GetElementCountArguments
{
    public string? Category { get; set; }
}

public sealed class GetElementLocationsArguments
{
    [Description("Revit element IDs to inspect.")]
    public long[]? ElementIds { get; set; } = Array.Empty<long>();
}

public sealed class GetElementPropertiesArguments
{
    [Description("Revit element IDs to inspect.")]
    public long[]? ElementIds { get; set; } = Array.Empty<long>();
}

public sealed class GetElementsInViewArguments
{
    [Description("Optional view element ID. Defaults to the active view.")]
    public long? ViewId { get; set; }
    [Description("Maximum number of elements. Defaults to 200 and is capped at 1000.")]
    public int? Limit { get; set; }
}

public sealed class GetMaterialLayersArguments
{
    [Description("Revit element IDs to inspect.")]
    public long[]? ElementIds { get; set; } = Array.Empty<long>();
}

public sealed class GetParameterDefinitionsArguments
{
    [Description("Revit element IDs to inspect.")]
    public long[] ElementIds { get; set; } = Array.Empty<long>();
}

public sealed class GetRoomsArguments
{
    [Description("Optional level ID filter.")]
    public long? LevelId { get; set; }
    [Description("Maximum number of rooms or spaces.")]
    public int? Limit { get; set; }
}

public sealed class GetSpacesArguments
{
    [Description("Optional level ID filter.")]
    public long? LevelId { get; set; }
    [Description("Maximum number of rooms or spaces.")]
    public int? Limit { get; set; }
}

public sealed class GetViewFiltersArguments
{
    [Description("View IDs. Empty means the active view.")]
    public int[]? ViewIds { get; set; }
}

public sealed class GetWorksharingInformationArguments
{
    [Description("Revit element IDs to inspect.")]
    public long[]? ElementIds { get; set; } = Array.Empty<long>();
}

public sealed class QueryElementsArguments
{
    [Description("Revit category name, for example Walls, Doors, Pipes, or Floors.")]
    public string? Category { get; set; }
    [Description("Revit level element ID.")]
    public long? LevelId { get; set; }
    [Description("Family name filter.")]
    public string? Family { get; set; }
    [Description("Type name filter.")]
    public string? Type { get; set; }
    [Description("Parameter name to filter by.")]
    public string? ParameterName { get; set; }
    [Description("Parameter display value filter.")]
    public string? ParameterValue { get; set; }
    [Description("Element name filter.")]
    public string? Name { get; set; }
    [Description("Maximum number of results. Defaults to 100 and is capped at 500.")]
    public int? Limit { get; set; }
}

public sealed class SearchElementsArguments
{
    public string Query { get; set; } = string.Empty;
    public string? Category { get; set; }
    public int? Limit { get; set; }
}

public sealed class SetParameterArguments
{
    public long ElementId { get; set; }
    public string ParameterName { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public bool DryRun { get; set; }
    [Description("Execution safety envelope. Model writes require expectedDocumentId, expectedRevision, and a unique idempotencyKey from fresh project context.")]
    public McpExecutionOptions Execution { get; set; } = new();
}

public sealed class GetElementTypesArguments
{
    [Description("Revit element IDs to inspect.")]
    public long[]? ElementIds { get; set; } = Array.Empty<long>();
}

public sealed class GetFamilyDetailsArguments
{
    [Description("Revit family element ID.")]
    public long? FamilyId { get; set; }
}

public sealed class GetFamilyInstancesArguments
{
    [Description("Revit family element ID.")]
    public long? FamilyId { get; set; }
    public string? Category { get; set; }
    public int? Limit { get; set; }
}

public sealed class GetFamilyTypesArguments
{
    [Description("Revit family element ID.")]
    public long? FamilyId { get; set; }
}

public sealed class GetUsedFamiliesByCategoryArguments
{
    [Description("Category name, for example Walls, Doors, Pipes, or Furniture.")]
    public string? Category { get; set; } = string.Empty;
    [Description("Maximum number of family results.")]
    public int? Limit { get; set; }
}

public sealed class GetProjectStandardsArguments
{
    [Description("Maximum items returned per standards section. Defaults to 200 and is capped at 500.")]
    public int LimitPerSection { get; set; } = 200;
    [Description("Include placed family/type usage counts.")]
    public bool IncludeFamilyUsage { get; set; } = true;
}

public sealed class OpenDocumentArguments
{
    [Description("Full path of the .rvt project file on the Revit computer.")]
    public string Path { get; set; } = string.Empty;
    [Description("Run a Revit audit while opening. Default false.")]
    public bool Audit { get; set; }
}

public sealed class SaveDocumentArguments
{
    [Description("Execution safety envelope. Saving requires expectedDocumentId, expectedRevision, and a unique idempotencyKey from fresh project context, so the intended model is the one saved.")]
    public McpExecutionOptions Execution { get; set; } = new();
}

public sealed class OpenViewArguments
{
    [Description("Revit view element ID to activate.")]
    public long ViewId { get; set; }
}

public sealed class SelectElementsArguments
{
    [Description("Revit element IDs to inspect.")]
    public long[]? ElementIds { get; set; } = Array.Empty<long>();
}

public sealed class IsolateElementsArguments
{
    [Description("View ID. Empty uses the active view.")]
    public long? ViewId { get; set; }

    [Description("Revit element IDs.")]
    public long[]? ElementIds { get; set; } = Array.Empty<long>();

    [Description("Category names (e.g. Walls, Generic Models) as shown in Revit.")]
    public string[]? Categories { get; set; }
}

public sealed class ResetViewIsolationArguments
{
    [Description("View ID. Empty uses the active view.")]
    public long? ViewId { get; set; }
}

public sealed class HideElementsArguments
{
    [Description("View ID. Empty uses the active view.")]
    public long? ViewId { get; set; }

    [Description("Revit element IDs.")]
    public long[]? ElementIds { get; set; } = Array.Empty<long>();

    [Description("Category names (e.g. Walls, Generic Models) as shown in Revit.")]
    public string[]? Categories { get; set; }

    [Description("Execution safety envelope. Model writes require expectedDocumentId, expectedRevision, and a unique idempotencyKey from fresh project context.")]
    public McpExecutionOptions Execution { get; set; } = new();
}

public sealed class UnhideElementsArguments
{
    [Description("View ID. Empty uses the active view.")]
    public long? ViewId { get; set; }

    [Description("Revit element IDs.")]
    public long[]? ElementIds { get; set; } = Array.Empty<long>();

    [Description("Category names (e.g. Walls, Generic Models) as shown in Revit.")]
    public string[]? Categories { get; set; }

    [Description("Execution safety envelope. Model writes require expectedDocumentId, expectedRevision, and a unique idempotencyKey from fresh project context.")]
    public McpExecutionOptions Execution { get; set; } = new();
}

public sealed class SetViewStateArguments
{
    [Description("View ID. Empty uses the active view.")]
    public long? ViewId { get; set; }

    [Description("wireframe, hiddenLine, shaded, shadedWithEdges, consistentColors or realistic.")]
    public string? DisplayStyle { get; set; }

    [Description("coarse, medium or fine.")]
    public string? DetailLevel { get; set; }

    [Description("Turn the 3D section box on or off.")]
    public bool? SectionBoxActive { get; set; }

    [Description("Turn the crop box on or off.")]
    public bool? CropBoxActive { get; set; }

    [Description("Execution safety envelope. Model writes require expectedDocumentId, expectedRevision, and a unique idempotencyKey from fresh project context.")]
    public McpExecutionOptions Execution { get; set; } = new();
}

public sealed class SetSectionBoxArguments
{
    [Description("View ID. Must be a 3D view. Empty uses the active view.")]
    public long? ViewId { get; set; }

    [Description("Elements the box is fitted around.")]
    public long[]? ElementIds { get; set; } = Array.Empty<long>();

    [Description("Offset added around the elements in mm. Default 300.")]
    public double? OffsetMm { get; set; }

    [Description("Turn the section box off instead.")]
    public bool Disable { get; set; }

    [Description("Execution safety envelope. Model writes require expectedDocumentId, expectedRevision, and a unique idempotencyKey from fresh project context.")]
    public McpExecutionOptions Execution { get; set; } = new();
}

public sealed class Create3DViewArguments
{
    [Description("View name. Default 'MCP 3D <timestamp>'; a number is appended when the name exists.")]
    public string? Name { get; set; }

    [Description("Optional: fit a section box around these elements.")]
    public long[]? ElementIds { get; set; } = Array.Empty<long>();

    [Description("Section box offset in mm. Default 300.")]
    public double? OffsetMm { get; set; }

    [Description("Execution safety envelope. Model writes require expectedDocumentId, expectedRevision, and a unique idempotencyKey from fresh project context.")]
    public McpExecutionOptions Execution { get; set; } = new();
}

public sealed class DuplicateViewArguments
{
    [Description("View ID. View to duplicate. Empty uses the active view.")]
    public long? ViewId { get; set; }

    [Description("duplicate (default), withDetailing or asDependent.")]
    public string? Mode { get; set; }

    [Description("Name of the new view.")]
    public string? Name { get; set; }

    [Description("Execution safety envelope. Model writes require expectedDocumentId, expectedRevision, and a unique idempotencyKey from fresh project context.")]
    public McpExecutionOptions Execution { get; set; } = new();
}

public sealed class OverrideGraphicsArguments
{
    [Description("View ID. Empty uses the active view.")]
    public long? ViewId { get; set; }

    [Description("Revit element IDs.")]
    public long[]? ElementIds { get; set; } = Array.Empty<long>();

    [Description("Hex color such as #FF0000 (applied to lines and solid surfaces).")]
    public string? Color { get; set; }

    [Description("Surface transparency 0-100.")]
    public int? Transparency { get; set; }

    [Description("Halftone on or off.")]
    public bool? Halftone { get; set; }

    [Description("Remove all graphic overrides from the elements in this view.")]
    public bool Reset { get; set; }

    [Description("Execution safety envelope. Model writes require expectedDocumentId, expectedRevision, and a unique idempotencyKey from fresh project context.")]
    public McpExecutionOptions Execution { get; set; } = new();
}

public sealed class CaptureViewArguments
{
    [Description("View ID. Empty uses the active view.")]
    public long? ViewId { get; set; }

    [Description("Image width in pixels (400-8000). Default 1600.")]
    public int? PixelSize { get; set; }

    [Description("Folder on the Revit computer. Default is the Modularis MCP captures folder under LocalAppData.")]
    public string? Directory { get; set; }
}

public sealed class GetViewStateArguments
{
    [Description("View ID. Empty uses the active view.")]
    public long? ViewId { get; set; }
}

public sealed class GetElementQuantitiesArguments
{
    [Description("Element IDs. At most 200 per call.")]
    public long[] ElementIds { get; set; } = Array.Empty<long>();
}

public sealed class ShowElementsArguments
{
    [Description("Revit element IDs to inspect.")]
    public long[]? ElementIds { get; set; } = Array.Empty<long>();
}

public sealed class GetViewportsArguments
{
    [Description("Optional sheet IDs. Empty returns viewports from all sheets.")]
    public long[] SheetIds { get; set; } = Array.Empty<long>();
}

// Faz 3 - read-only intelligence: geometry, type and element-relationship tools.

public sealed class GetElementGeometryArguments
{
    [Description("Revit element ID.")]
    public long ElementId { get; set; }

    [Description("'summary' (default) returns solid totals, bounding box and centroid. 'faces' also lists faces.")]
    public string? Detail { get; set; }

    [Description("Maximum faces listed when detail is 'faces'. Default 50, maximum 500.")]
    public int? MaxFaces { get; set; }
}

public sealed class GetElementIntersectionsArguments
{
    [Description("Revit element ID to test against the rest of the model.")]
    public long ElementId { get; set; }

    [Description("Optional category name filter for the intersecting elements, for example Walls.")]
    public string? Category { get; set; }

    [Description("When true, computes the intersection volume (m3) for the first results. Slower.")]
    public bool IncludeVolume { get; set; }

    [Description("Maximum results. Default 200.")]
    public int? Limit { get; set; }
}

public sealed class CoordinatePointArguments
{
    public double XMm { get; set; }
    public double YMm { get; set; }
    public double ZMm { get; set; }
}

public sealed class ConvertCoordinatesArguments
{
    [Description("'internal_to_shared', 'shared_to_internal', 'link_to_host' or 'host_to_link'.")]
    public string Mode { get; set; } = "internal_to_shared";

    [Description("Points in millimeters.")]
    public CoordinatePointArguments[] Points { get; set; } = Array.Empty<CoordinatePointArguments>();

    [Description("Revit link instance element ID. Required for link_to_host and host_to_link.")]
    public long? LinkInstanceId { get; set; }
}

public sealed class GetTypePropertiesArguments
{
    [Description("Element type IDs. Use this or elementIds.")]
    public long[]? TypeIds { get; set; }

    [Description("Element IDs whose types are returned. Use this or typeIds.")]
    public long[]? ElementIds { get; set; }

    [Description("Include type parameters. Default true.")]
    public bool IncludeParameters { get; set; } = true;

    [Description("Include the number of placed instances per type. Scans the model once.")]
    public bool IncludeInstanceCount { get; set; }
}

public sealed class TypeParameterFilterArguments
{
    [Description("Parameter name.")]
    public string Name { get; set; } = "";

    [Description("Expected value. Numbers are compared with the tolerance; text uses a case-insensitive contains match.")]
    public string Value { get; set; } = "";

    [Description("Numeric tolerance. Length parameters use millimeters. Default 1.")]
    public double? Tolerance { get; set; }
}

public sealed class FindMatchingTypesArguments
{
    [Description("Category name, for example Walls, Doors or Pipes.")]
    public string Category { get; set; } = "";

    [Description("Optional family name contains filter.")]
    public string? FamilyName { get; set; }

    [Description("Optional type name contains filter.")]
    public string? NameContains { get; set; }

    [Description("Parameter conditions. A type must satisfy all of them.")]
    public TypeParameterFilterArguments[]? Parameters { get; set; }

    [Description("Maximum results. Default 50.")]
    public int? Limit { get; set; }
}

public sealed class ListUnusedTypesArguments
{
    [Description("Category name, for example Walls, Floors or Doors.")]
    public string Category { get; set; } = "";

    [Description("Maximum unused types returned. Default 200.")]
    public int? Limit { get; set; }
}

public sealed class GetDependentElementsArguments
{
    [Description("Revit element IDs to inspect.")]
    public long[]? ElementIds { get; set; } = Array.Empty<long>();

    [Description("Optional category name filter for the dependents.")]
    public string? Category { get; set; }

    [Description("Maximum dependents listed per element. Default 100.")]
    public int? Limit { get; set; }
}

public sealed class GetConnectedElementsArguments
{
    [Description("Revit element IDs to inspect.")]
    public long[]? ElementIds { get; set; } = Array.Empty<long>();
}

public sealed class GetElementsInRoomArguments
{
    [Description("Room or space element ID. Use this or roomNumber.")]
    public long? RoomId { get; set; }

    [Description("Room number. Used when roomId is not given.")]
    public string? RoomNumber { get; set; }

    [Description("Optional category name filter, for example Furniture.")]
    public string? Category { get; set; }

    [Description("Maximum elements listed. Default 200.")]
    public int? Limit { get; set; }
}

// Family conversion and deletion tools.

public sealed class CreateFamilyFromInstancesArguments
{
    [Description("Source family instances (or other elements with solid geometry) in the active project. At most 50.")]
    public long[] ElementIds { get; set; } = Array.Empty<long>();

    [Description("Path of an existing .rft family template, for example a Generic Model template.")]
    public string TemplatePath { get; set; } = string.Empty;

    [Description("Name of the new family (also the file name when savePath is not given).")]
    public string FamilyName { get; set; } = string.Empty;

    [Description("Optional full .rfa path to save the family to. Default: %LOCALAPPDATA%\\Modularis\\MCP\\families\\<familyName>.rfa.")]
    public string? SavePath { get; set; }

    [Description("Family origin: 'bboxMin' (default, minimum corner of the source geometry), 'firstInstanceLevel' (bbox X/Y at the level elevation of the first instance) or 'point' (use originMm).")]
    public string? Origin { get; set; }

    [Description("Origin in millimeters when origin is 'point'.")]
    public CoordinatePointArguments? OriginMm { get; set; }

    [Description("'dominantFace' (default): each solid gets the material covering most of its face area. 'perSolid': a solid gets a material only when all its faces share one.")]
    public string? MaterialMode { get; set; }

    [Description("Try to union the selected solids into one. Faces between united pieces then carry no material. Default false: the solids stay separate and only the contact faces are left without material.")]
    public bool MergeSolids { get; set; }

    [Description("Place one instance of the new family at the original location. Default true.")]
    public bool PlaceInstance { get; set; } = true;

    [Description("Delete the source elements after the new instance is placed and verified. Default false.")]
    public bool DeleteSources { get; set; }

    [Description("Replace a family with the same name that is already loaded in the project. Default false.")]
    public bool Overwrite { get; set; }

    [Description("Preview without creating anything (recommended first).")]
    public bool DryRun { get; set; }

    [Description("Execution safety envelope. Model writes require expectedDocumentId, expectedRevision, and a unique idempotencyKey from fresh project context.")]
    public McpExecutionOptions Execution { get; set; } = new();
}

public sealed class ExecuteRevitCodeArguments
{
    [Description("IronPython code to run. Variables: doc, uidoc, app, uiapp. The Revit API is pre-imported. Set `result` to return a value. Max 20000 characters.")]
    public string Code { get; set; } = string.Empty;

    [Description("One sentence on what the script does and why; shown to the person in the approval dialog.")]
    public string? Description { get; set; }

    [Description("Time limit in seconds (default 30, max 120).")]
    public int? TimeoutSeconds { get; set; }

    [Description("Run the script and roll every change back, returning its output and result. Always run this first.")]
    public bool DryRun { get; set; }

    [Description("Execution safety envelope. Model writes require expectedDocumentId, expectedRevision, and a unique idempotencyKey from fresh project context.")]
    public McpExecutionOptions Execution { get; set; } = new();
}

public sealed class DeleteElementsArguments
{
    [Description("Element IDs to delete. At most 50 per call.")]
    public long[] ElementIds { get; set; } = Array.Empty<long>();

    [Description("Must equal the number of elements that will be deleted in total (including dependents) as reported by the dryRun. Required for a real delete.")]
    public int? ConfirmDeleteCount { get; set; }

    [Description("Allow the delete to remove dependent elements (tags, dimensions, hosted elements). Default false: the call is refused when more elements than requested would be deleted.")]
    public bool AllowDependents { get; set; }

    [Description("Preview the delete (rolled back) and report everything that would be removed. Always run this first.")]
    public bool DryRun { get; set; }

    [Description("Execution safety envelope. Model writes require expectedDocumentId, expectedRevision, and a unique idempotencyKey from fresh project context.")]
    public McpExecutionOptions Execution { get; set; } = new();
}


public sealed class GeometryHealthCheckArguments
{
    [Description("Revit element ID.")]
    public long ElementId { get; set; }

    [Description("Faces smaller than this area in cm2 are reported as micro faces. Default 1.")]
    public double? MinFaceAreaCm2 { get; set; }

    [Description("Edges shorter than this length in mm are reported as micro edges. Default 1.")]
    public double? MinEdgeLengthMm { get; set; }

    [Description("Maximum items listed per category and solid. Default 30, maximum 200.")]
    public int? MaxItems { get; set; }
}

public sealed class SolidBooleanArguments
{
    [Description("Element IDs whose solids form operand A (they are united first).")]
    public long[] ElementIdsA { get; set; } = Array.Empty<long>();

    [Description("Element IDs whose solids form operand B (they are united first).")]
    public long[] ElementIdsB { get; set; } = Array.Empty<long>();

    [Description("union, difference (A minus B) or intersect.")]
    public string Operation { get; set; } = "union";

    [Description("'directShape' (default) writes the result into the project; 'none' only reports volumes.")]
    public string? Output { get; set; }

    [Description("Category of the DirectShape. Default Generic Models.")]
    public string? OutputCategory { get; set; }

    [Description("Optional name of the DirectShape.")]
    public string? Name { get; set; }

    [Description("When true, the input elements are deleted after the result is created. Default false.")]
    public bool DeleteInputs { get; set; }

    [Description("Preview without changing the model.")]
    public bool DryRun { get; set; }

    [Description("Execution safety envelope. Model writes require expectedDocumentId, expectedRevision, and a unique idempotencyKey from fresh project context.")]
    public McpExecutionOptions Execution { get; set; } = new();
}


public sealed class UndoLastArguments
{
    [Description("Optional operationId expected to be the newest operation. The call is refused when another operation is newer.")]
    public string? OperationId { get; set; }

    [Description("Preview which operation would be undone without undoing it.")]
    public bool DryRun { get; set; }

    [Description("Execution safety envelope. Model writes require expectedDocumentId, expectedRevision, and a unique idempotencyKey from fresh project context.")]
    public McpExecutionOptions Execution { get; set; } = new();
}

public sealed class GetOperationResultArguments
{
    [Description("The operationId of a committed model change. When omitted, the latest operation is returned.")]
    public string? OperationId { get; set; }

    [Description("Optional tool name that narrows the 'latest' lookup, for example create_family_from_instances.")]
    public string? Tool { get; set; }
}


public sealed class JoinGeometryArguments
{
    [Description("check (default), join, unjoin or switch_order.")]
    public string? Operation { get; set; }

    [Description("First element ID. After a join this element is the cutting one when aCutsB is true.")]
    public long ElementIdA { get; set; }

    [Description("Second element ID.")]
    public long ElementIdB { get; set; }

    [Description("Preview without changing the model.")]
    public bool DryRun { get; set; }

    [Description("Execution safety envelope. Model writes require expectedDocumentId, expectedRevision, and a unique idempotencyKey from fresh project context.")]
    public McpExecutionOptions Execution { get; set; } = new();
}

public sealed class WallSegmentArguments
{
    [Description("Start X in millimetres.")] public double StartXMm { get; set; }
    [Description("Start Y in millimetres.")] public double StartYMm { get; set; }
    [Description("End X in millimetres.")] public double EndXMm { get; set; }
    [Description("End Y in millimetres.")] public double EndYMm { get; set; }
    [Description("Optional point on the arc between start and end (millimetres, plan X). With midYMm the wall is curved: an arc through start, mid and end.")] public double? MidXMm { get; set; }
    [Description("Optional point on the arc between start and end (millimetres, plan Y). See midXMm.")] public double? MidYMm { get; set; }
}

public sealed class CreateWallArguments
{
    [Description("Wall location lines in millimetres (plan XY). Up to 500.")]
    public List<WallSegmentArguments> Segments { get; set; } = new();

    [Description("Level element ID. Alternative: levelName.")] public long? LevelId { get; set; }
    [Description("Level name, used when levelId is omitted.")] public string? LevelName { get; set; }
    [Description("Wall type element ID. Alternative: wallTypeName.")] public long? WallTypeId { get; set; }
    [Description("Wall type name, used when wallTypeId is omitted.")] public string? WallTypeName { get; set; }
    [Description("Unconnected height in millimetres. Default 3000.")] public double HeightMm { get; set; }
    [Description("Base offset from the level in millimetres.")] public double BaseOffsetMm { get; set; }
    [Description("Flip the wall orientation.")] public bool Flip { get; set; }
    [Description("Create as a structural wall.")] public bool Structural { get; set; }
    [Description("Preview without changing the model.")] public bool DryRun { get; set; }
    [Description("Execution safety envelope. Model writes require expectedDocumentId, expectedRevision, and a unique idempotencyKey from fresh project context.")]
    public McpExecutionOptions Execution { get; set; } = new();
}

public sealed class PlanPointArguments
{
    [Description("X in millimetres.")] public double XMm { get; set; }
    [Description("Y in millimetres.")] public double YMm { get; set; }
    [Description("Optional, create_floor only: a point on the arc that runs from this point to the next one (millimetres). With arcMidYMm the edge is curved.")] public double? ArcMidXMm { get; set; }
    [Description("Optional, create_floor only: see arcMidXMm.")] public double? ArcMidYMm { get; set; }
}

public sealed class CreateGenericModelArguments
{
    [Description("Closed plan polygon in millimetres (at least 3 points; closed automatically).")]
    public List<PlanPointArguments> Profile { get; set; } = new();

    [Description("Extrusion height upwards in millimetres.")] public double HeightMm { get; set; }
    [Description("Bottom elevation in millimetres. Default 0.")] public double BaseZMm { get; set; }
    [Description("Optional BuiltInCategory name, for example OST_StructuralFraming. Default OST_GenericModel.")] public string? Category { get; set; }
    [Description("Optional element name.")] public string? Name { get; set; }
    [Description("Preview without changing the model.")] public bool DryRun { get; set; }
    [Description("Execution safety envelope. Model writes require expectedDocumentId, expectedRevision, and a unique idempotencyKey from fresh project context.")]
    public McpExecutionOptions Execution { get; set; } = new();
}
