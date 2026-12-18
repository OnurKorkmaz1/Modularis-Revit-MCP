using System;
using System.Collections.Generic;
using System.ComponentModel;

namespace Modularis.Revit.Mcp.Contracts;

// Family tool arguments: the single definition used by the gateway (MCP input schema and descriptions)
// and by the Revit plug-in (deserialised in each family_* tool). Add a field here once; both sides see it.

public sealed class FamilySessionArguments
{
    [Description("open_family_session or close_family_session.")]
    public string? Operation { get; set; } = string.Empty;
    [Description("open_family_session: ID of a family in the active project (from get_all_families / search_families).")]
    public long? FamilyId { get; set; }
    [Description("open_family_session: absolute path of an .rfa file, as an alternative to familyId.")]
    public string? Path { get; set; }
    [Description("close_family_session: the session to close.")]
    public string? FamilySessionId { get; set; }
    [Description("close_family_session: close every open family session.")]
    public bool All { get; set; }
}

public sealed class FamilyInspectArguments
{
    [Description("get_family_document_info, get_family_geometry, get_nested_family_tree, analyze_family_dependencies or get_family_sizes.")]
    public string? Operation { get; set; } = string.Empty;
    [Description("Session from family_session. Required except for analyze_family_dependencies with scope=project.")]
    public string? FamilySessionId { get; set; }
    [Description("analyze_family_dependencies scope=project: family ID in the active project.")]
    public long? FamilyId { get; set; }
    [Description("analyze_family_dependencies: 'family' (parameter dependencies inside the session, default) or 'project' (where the family is used in the active project).")]
    public string? Scope { get; set; }
    [Description("Maximum rows/nodes/forms returned.")]
    public int? Limit { get; set; }
    [Description("get_family_geometry: maximum faces listed per call when includeFaces is true.")]
    public int? FaceLimit { get; set; }
    [Description("get_nested_family_tree: nesting depth to open, 1 to 3. Default 1.")]
    public int? Depth { get; set; }
    [Description("get_family_geometry: include the per-face list (type, area, painted material).")]
    public bool IncludeFaces { get; set; }
    [Description("get_family_sizes: also include instance parameters in the type table.")]
    public bool IncludeInstanceParameters { get; set; }
}

public sealed class FamilyRefArguments
{
    [Description("A family in the active project.")]
    public long? FamilyId { get; set; }
    [Description("An open family session.")]
    public string? FamilySessionId { get; set; }
}

public sealed class FamilySearchArguments
{
    [Description("search_families or compare_families.")]
    public string? Operation { get; set; } = string.Empty;
    [Description("search_families: words that must all appear in the family name.")]
    public string? Query { get; set; }
    [Description("search_families: 'project' (default), 'library' or 'both'.")]
    public string? Scope { get; set; }
    [Description("search_families: exact category name filter (project scope).")]
    public string? Category { get; set; }
    [Description("search_families: 'any' (default), 'used' or 'unused' (project scope).")]
    public string? Usage { get; set; }
    [Description("search_families: keep families that have a type parameter whose name contains this text (project scope).")]
    public string? ParameterName { get; set; }
    [Description("search_families: root folder of an .rfa library (library scope). Local or mapped path.")]
    public string? Folder { get; set; }
    [Description("search_families: skip families that cannot be edited through the API (project scope).")]
    public bool EditableOnly { get; set; }
    [Description("Maximum results. Default 50.")]
    public int? Limit { get; set; }
    [Description("compare_families: first family.")]
    public FamilyRefArguments? Left { get; set; }
    [Description("compare_families: second family.")]
    public FamilyRefArguments? Right { get; set; }
}

public sealed class FamilyValidateArguments
{
    [Description("audit_family or validate_family_types.")]
    public string? Operation { get; set; } = string.Empty;
    [Description("Session from family_session.")]
    public string? FamilySessionId { get; set; }
    [Description("audit_family: subset of checks to run: parameters, geometry, references, imports, nested, types. Empty runs all.")]
    public string[]? Checks { get; set; }
}

public sealed class FamilyParameterAction
{
    [Description("add, delete, rename, set_formula, set_value or set_instance.")]
    public string? Action { get; set; } = string.Empty;
    [Description("Parameter name (exact).")]
    public string? Name { get; set; }
    [Description("rename: the new name.")]
    public string? NewName { get; set; }
    [Description("add: length, area, volume, angle, number, integer, text, url, yesno, material, or a spec type id.")]
    public string? DataType { get; set; }
    [Description("add: parameter group: data (default), identity, dimensions, constraints, materials, visibility, text.")]
    public string? Group { get; set; }
    [Description("add, set_instance: instance parameter (true) or type parameter (false).")]
    public bool IsInstance { get; set; }
    [Description("add: take the definition from the current shared parameter file (name must match).")]
    public bool Shared { get; set; }
    [Description("add shared: optional shared parameter group name to disambiguate.")]
    public string? SharedGroup { get; set; }
    [Description("add, set_formula: the formula; empty clears it on set_formula.")]
    public string? Formula { get; set; }
    [Description("set_value: the value as Revit displays it (e.g. '1200 mm', 'Yes', a material name).")]
    public string? Value { get; set; }
    [Description("set_value: the type to set it on; default is the current type.")]
    public string? Type { get; set; }
}

public sealed class FamilyParametersArguments
{
    [Description("manage_family_parameters.")]
    public string? Operation { get; set; } = "manage_family_parameters";
    [Description("Session from family_session.")]
    public string? FamilySessionId { get; set; } = string.Empty;
    [Description("Optional: reject the call if the session's familyRevision differs.")]
    public long? ExpectedFamilyRevision { get; set; }
    [Description("Keep going after a failed action instead of rolling the whole batch back.")]
    public bool ContinueOnError { get; set; }
    [Description("Actions applied in order, in one transaction.")]
    public FamilyParameterAction[]? Actions { get; set; } = Array.Empty<FamilyParameterAction>();
    [Description("Preview without changing the family.")]
    public bool DryRun { get; set; }
}

public sealed class FamilyTypeRow
{
    [Description("Type name.")]
    public string? Name { get; set; }
    [Description("Parameter name to value (as Revit displays it).")]
    public Dictionary<string, string>? Values { get; set; }
}

public sealed class FamilyTypeAction
{
    [Description("create, duplicate, rename, delete, set_values or import_rows.")]
    public string? Action { get; set; } = string.Empty;
    [Description("Type name.")]
    public string? Name { get; set; }
    [Description("rename: new name.")]
    public string? NewName { get; set; }
    [Description("duplicate: type to copy values from.")]
    public string? CopyFrom { get; set; }
    [Description("create, duplicate, set_values: parameter name to value.")]
    public Dictionary<string, string>? Values { get; set; }
    [Description("import_rows: creates or updates one type per row (up to 500).")]
    public FamilyTypeRow[]? Rows { get; set; }
}

public sealed class FamilyTypesArguments
{
    [Description("manage_family_types or manage_size_tables.")]
    public string? Operation { get; set; } = string.Empty;
    [Description("Session from family_session.")]
    public string? FamilySessionId { get; set; } = string.Empty;
    [Description("Optional: reject the call if the session's familyRevision differs.")]
    public long? ExpectedFamilyRevision { get; set; }
    [Description("manage_family_types: keep going after a failed action instead of rolling back.")]
    public bool ContinueOnError { get; set; }
    [Description("manage_family_types: actions applied in order.")]
    public FamilyTypeAction[]? Actions { get; set; }
    [Description("manage_size_tables: list, export, import or delete.")]
    public string? Action { get; set; }
    [Description("manage_size_tables export/delete: table name.")]
    public string? TableName { get; set; }
    [Description("manage_size_tables export/import: .csv file path.")]
    public string? Path { get; set; }
    [Description("Preview without changing the family.")]
    public bool DryRun { get; set; }
}

public sealed class FamilyLoadSource
{
    [Description("A family session to load into the active project.")]
    public string? FamilySessionId { get; set; }
    [Description("Alternatively, an absolute .rfa path.")]
    public string? Path { get; set; }
}

public sealed class FamilyRenameItem
{
    [Description("Element ID of a family or a family type.")]
    public long ElementId { get; set; }
    [Description("The new name.")]
    public string? NewName { get; set; } = string.Empty;
}

public sealed class FamilyLibraryArguments
{
    [Description("load_families, remove_families, rename_families or export_families.")]
    public string? Operation { get; set; } = string.Empty;
    [Description("load_families: sources to load.")]
    public FamilyLoadSource[]? Sources { get; set; }
    [Description("load_families: replace a family that already exists in the project. Default false (skip it). export_families: overwrite existing files.")]
    public bool Overwrite { get; set; }
    [Description("load_families: when overwriting, also overwrite parameter values. Default false.")]
    public bool OverwriteParameterValues { get; set; }
    [Description("remove_families: 'ids' (default) or 'unused' (Revit's unused families and types rule).")]
    public string? Mode { get; set; }
    [Description("remove_families (mode=ids) and export_families: family IDs in the active project.")]
    public long[]? FamilyIds { get; set; }
    [Description("remove_families: keep only this category.")]
    public string? Category { get; set; }
    [Description("remove_families: also delete families that still have placed instances (deletes those instances). Default false.")]
    public bool DeleteInstances { get; set; }
    [Description("rename_families: renames of families or types.")]
    public FamilyRenameItem[]? Renames { get; set; }
    [Description("export_families: destination folder (created if missing).")]
    public string? Folder { get; set; }
    [Description("export_families: family sessions to save.")]
    public string[]? FamilySessionIds { get; set; }
    [Description("export_families: compact the saved files.")]
    public bool Compact { get; set; }
    [Description("Preview without changing anything (recommended first).")]
    public bool DryRun { get; set; }
    [Description("Execution safety envelope. Model writes require expectedDocumentId, expectedRevision, and a unique idempotencyKey from fresh project context.")]
    public McpExecutionOptions Execution { get; set; } = new();
}

public sealed class FamilyPlacement
{
    public double XMm { get; set; }
    public double YMm { get; set; }
    public double ZMm { get; set; }
    [Description("Level ID; default is the level nearest to zMm. Ignored when viewId is given.")]
    public long? LevelId { get; set; }
    [Description("Host element ID for hosted families (walls, floors, ceilings).")]
    public long? HostId { get; set; }
    [Description("Rotation around the vertical axis, in degrees.")]
    public double RotationDeg { get; set; }
    [Description("Instance parameters to set: name to value.")]
    public Dictionary<string, string>? Parameters { get; set; }
}

public sealed class FamilyReplacement
{
    public long FromTypeId { get; set; }
    public long ToTypeId { get; set; }
    [Description("Specific instances to change; empty means every instance of fromTypeId.")]
    public long[]? ElementIds { get; set; }
}

public sealed class FamilyPlaceArguments
{
    [Description("place_family_instances or replace_families.")]
    public string? Operation { get; set; } = string.Empty;
    [Description("place_family_instances: the family type (symbol) ID.")]
    public long? TypeId { get; set; }
    [Description("place_family_instances: alternatively familyId plus typeName.")]
    public long? FamilyId { get; set; }
    public string? TypeName { get; set; }
    [Description("place_family_instances: place view-specific (detail/annotation) families in this view.")]
    public long? ViewId { get; set; }
    [Description("place_family_instances: up to 500 placements.")]
    public FamilyPlacement[]? Placements { get; set; }
    [Description("replace_families: type replacements.")]
    public FamilyReplacement[]? Replacements { get; set; }
    [Description("Preview without changing anything (recommended first).")]
    public bool DryRun { get; set; }
    [Description("Execution safety envelope. Model writes require expectedDocumentId, expectedRevision, and a unique idempotencyKey from fresh project context.")]
    public McpExecutionOptions Execution { get; set; } = new();
}

public sealed class FamilyFormAction
{
    [Description("add (extrusion), edit or delete.")]
    public string? Action { get; set; } = string.Empty;
    [Description("edit/delete: form element ID from family_inspect get_family_geometry.")]
    public long? FormId { get; set; }
    [Description("add: extrusion (default), blend, revolve, sweep or swept_blend.")]
    public string? Kind { get; set; }
    [Description("add: rectangle (default) or circle.")]
    public string? Profile { get; set; }
    [Description("add: sketch plane xy (default), xz or yz, through the xMm/yMm/zMm origin.")]
    public string? Plane { get; set; }
    public double? WidthMm { get; set; }
    public double? HeightMm { get; set; }
    public double? RadiusMm { get; set; }
    [Description("add: extrusion depth; edit: new end offset.")]
    public double? DepthMm { get; set; }
    public double? XMm { get; set; }
    public double? YMm { get; set; }
    public double? ZMm { get; set; }
    [Description("edit: move the form by this offset.")]
    public double? DxMm { get; set; }
    public double? DyMm { get; set; }
    public double? DzMm { get; set; }
    public bool? IsSolid { get; set; }
    [Description("Material name present in the family.")]
    public string? Material { get; set; }
    [Description("blend/swept_blend: top profile size (defaults to the base size).")]
    public double? TopWidthMm { get; set; }
    public double? TopHeightMm { get; set; }
    public double? TopRadiusMm { get; set; }
    [Description("revolve: distance from the profile edge to the revolve axis.")]
    public double? AxisGapMm { get; set; }
    public double? StartAngleDeg { get; set; }
    public double? EndAngleDeg { get; set; }
    [Description("sweep: path points [x, y] in mm, drawn in the XY plane at zMm.")]
    public double[][]? PathMm { get; set; }
}

public sealed class FamilyPlaneAction
{
    [Description("add or delete.")]
    public string? Action { get; set; } = string.Empty;
    public string? Name { get; set; }
    [Description("add: x, y or z axis the plane is perpendicular to.")]
    public string? Axis { get; set; }
    public double? OffsetMm { get; set; }
}

public sealed class FamilyAnnotationAction
{
    [Description("list, add_text, add_detail_line or delete.")]
    public string? Action { get; set; } = string.Empty;
    public long? ElementId { get; set; }
    public string? Text { get; set; }
    public double? XMm { get; set; }
    public double? YMm { get; set; }
    public double? X2Mm { get; set; }
    public double? Y2Mm { get; set; }
}

public sealed class FamilyMaterialAction
{
    [Description("list, create, import, rename or delete.")]
    public string? Action { get; set; } = string.Empty;
    public string? Name { get; set; }
    public string? NewName { get; set; }
    [Description("create: shading color as #RRGGBB.")]
    public string? Color { get; set; }
    [Description("create: 0 to 100.")]
    public int? TransparencyPercent { get; set; }
    public string? Category { get; set; }
    [Description("import: family session to copy the material from; omit to copy from the active project.")]
    public string? SourceSessionId { get; set; }
}

public sealed class FamilyConstraintAction
{
    [Description("add_dimension (labelled dimension between two parallel reference planes), align (lock a form face to a reference plane; the face must already lie on it) or bind_parameter (bind a form property to a family parameter).")]
    public string? Action { get; set; } = string.Empty;
    public string? PlaneA { get; set; }
    public string? PlaneB { get; set; }
    [Description("align: reference plane name.")]
    public string? Plane { get; set; }
    [Description("Family parameter name; created when missing (dataType default length).")]
    public string? Parameter { get; set; }
    public string? DataType { get; set; }
    public bool IsInstance { get; set; }
    public long? FormId { get; set; }
    public int? FaceIndex { get; set; }
    [Description("bind_parameter: depth, start_offset, top_offset, bottom_offset, material, visible, or an element parameter name.")]
    public string? Property { get; set; }
}

public sealed class FamilyGeometryArguments
{
    [Description("manage_family_forms, merge_family_forms, paint_family_faces, manage_reference_planes_and_dimensions, manage_family_annotations constrain_family_geometry or manage_family_materials.")]
    public string? Operation { get; set; } = string.Empty;
    [Description("Session from family_session.")]
    public string? FamilySessionId { get; set; } = string.Empty;
    public long? ExpectedFamilyRevision { get; set; }
    public bool ContinueOnError { get; set; }
    [Description("manage_family_forms: actions.")]
    public FamilyFormAction[]? Forms { get; set; }
    [Description("merge_family_forms: combine (default) or separate.")]
    public string? Mode { get; set; }
    [Description("merge_family_forms combine: keep painted surface materials (default true).")]
    public bool? PreservePaint { get; set; }
    [Description("merge_family_forms: form IDs to combine, or one combination ID to separate.")]
    public long[]? FormIds { get; set; }
    [Description("paint_family_faces: form ID.")]
    public long? FormId { get; set; }
    [Description("paint_family_faces: face indexes from get_family_geometry (default all).")]
    public int[]? FaceIndexes { get; set; }
    [Description("paint_family_faces: material name; empty removes paint.")]
    public string? Material { get; set; }
    public FamilyPlaneAction[]? Planes { get; set; }
    public FamilyAnnotationAction[]? Annotations { get; set; }
    [Description("constrain_family_geometry: actions.")]
    public FamilyConstraintAction[]? Constraints { get; set; }
    [Description("manage_family_materials: actions applied in order.")]
    public FamilyMaterialAction[]? Materials { get; set; }
    [Description("Preview without changing the family (recommended first).")]
    public bool DryRun { get; set; }
}

public sealed class FamilyNestedAction
{
    [Description("list, load (from .rfa path), place or delete.")]
    public string? Action { get; set; } = string.Empty;
    public string? Path { get; set; }
    public string? FamilyName { get; set; }
    public string? TypeName { get; set; }
    public double? XMm { get; set; }
    public double? YMm { get; set; }
    public double? ZMm { get; set; }
    public long? ElementId { get; set; }
}

public sealed class FamilyBatchStep
{
    [Description("family_inspect, family_validate, family_parameters, family_types or family_geometry.")]
    public string? Tool { get; set; } = string.Empty;
    [Description("The arguments that tool takes, without familySessionId.")]
    public Dictionary<string, object?>? Arguments { get; set; }
}

public sealed class FamilyBuildArguments
{
    [Description("create_family, manage_nested_families, consolidate_families or batch_process_families.")]
    public string? Operation { get; set; } = string.Empty;
    [Description("manage_nested_families: session from family_session or create_family.")]
    public string? FamilySessionId { get; set; }
    public long? ExpectedFamilyRevision { get; set; }
    public bool ContinueOnError { get; set; }
    [Description("create_family: path to a .rft family template.")]
    public string? TemplatePath { get; set; }
    public string? Name { get; set; }
    [Description("create_family: optional .rfa path to save the new family to.")]
    public string? SavePath { get; set; }
    public bool Overwrite { get; set; }
    [Description("manage_nested_families: actions.")]
    public FamilyNestedAction[]? Nested { get; set; }
    [Description("consolidate_families: session that receives the forms.")]
    public string? TargetSessionId { get; set; }
    [Description("consolidate_families: sessions whose forms are copied.")]
    public string[]? SourceSessionIds { get; set; }
    public double? OffsetXMm { get; set; }
    public double? OffsetYMm { get; set; }
    public double? OffsetZMm { get; set; }
    [Description("consolidate_families: copy non-built-in parameters (with formulas) and types. Default true.")]
    public bool? IncludeParameters { get; set; }
    public bool? IncludeTypes { get; set; }
    [Description("consolidate_families: also copy nested family instances (their types come along). Default true.")]
    public bool? IncludeNested { get; set; }
    [Description("batch_process_families: .rfa files to open (with familySessionIds, at most 50 in total).")]
    public string[]? Paths { get; set; }
    public string[]? FamilySessionIds { get; set; }
    [Description("batch_process_families: tool calls applied to every family, in order. Allowed tools: family_inspect, family_validate, family_parameters, family_types, family_geometry. familySessionId is injected per family.")]
    public FamilyBatchStep[]? Steps { get; set; }
    [Description("batch_process_families: none (default) or save (save each family in place when all its steps succeeded). Loading into the project is a separate family_library call.")]
    public string? Then { get; set; }
    public bool IncludeStepData { get; set; }
    [Description("batch_process_families: keep the opened families open as sessions (default true).")]
    public bool? KeepOpen { get; set; }
    [Description("Preview without changing anything (recommended first).")]
    public bool DryRun { get; set; }
}
