using System;
using System.Collections.Generic;
using Modularis.MCP.Validation;

namespace Modularis.Revit.Mcp.Contracts;

public static class McpProtocol
{
    public const int Version = 1;
    public const string GetRevitStatusToolId = "get_revit_status";
    public const string GetRevitStatusDescription = "Returns the running Revit version, bridge state, and active document availability.";
    public const string GetProjectInfoToolId = "get_project_info";
    public const string GetProjectInfoDescription = "Returns the active Revit project identity and project information.";
    public const string GetActiveViewToolId = "get_active_view";
    public const string GetActiveViewDescription = "Returns the active Revit view and its key properties.";
    public const string GetProjectContextToolId = "get_project_context";
    public const string GetProjectContextDescription = "Returns one versioned snapshot of the active Revit project, view, selection, levels, worksharing, links, warnings, and model summary.";
    public const string GetElementContextToolId = "get_element_context";
    public const string GetElementContextDescription = "Returns one consistent context bundle for an element, including properties, location, bounds, hosts, children, and material layers.";
    public const string GetProjectStandardsToolId = "get_project_standards";
    public const string GetProjectStandardsDescription = "Returns a bounded snapshot of project view templates, annotation and line styles, parameter bindings, title blocks, filters, and family usage.";
    public const string GetSelectedElementsToolId = "get_selected_elements";
    public const string GetSelectedElementsDescription = "Returns the currently selected Revit elements with category, family, type, and identifiers.";
    public const string GetLevelsToolId = "get_levels";
    public const string GetLevelsDescription = "Returns levels in the active Revit document, ordered by elevation.";
    public const string GetElementPropertiesToolId = "get_element_properties";
    public const string GetElementPropertiesDescription = "Returns instance and type properties for specified Revit element IDs.";
    public const string QueryElementsToolId = "query_elements";
    public const string QueryElementsDescription = "Queries Revit elements by category, level, family, type, parameter, or name with a result limit.";
    public const string GetModelCategoriesToolId = "get_model_categories";
    public const string GetModelCategoriesDescription = "Lists categories available in the active Revit document.";
    public const string GetFamiliesToolId = "get_all_families";
    public const string GetFamiliesDescription = "Lists loadable families in the active Revit document.";
    public const string GetViewsToolId = "get_views";
    public const string GetViewsDescription = "Lists non-template Revit views with their type and level.";
    public const string GetSheetsToolId = "get_sheets";
    public const string GetSheetsDescription = "Lists sheets and their placed viewports and schedules.";
    public const string GetSchedulesToolId = "get_schedules";
    public const string GetSchedulesDescription = "Lists schedules and their fields in the active Revit document.";
    public const string GetWarningsToolId = "get_warnings";
    public const string GetWarningsDescription = "Returns Revit document warnings and their related element IDs.";
    public const string GetWorksetsToolId = "get_worksets";
    public const string GetWorksetsDescription = "Lists user worksets and their open/edit status.";
    public const string GetLinkedModelsToolId = "get_linked_models";
    public const string GetLinkedModelsDescription = "Lists Revit link instances and linked document availability.";
    public const string GetElementsInViewToolId = "get_elements_in_view";
    public const string GetElementsInViewDescription = "Returns visible element summaries from a specified or active view.";
    public const string GetBoundingBoxesToolId = "get_bounding_boxes";
    public const string GetBoundingBoxesDescription = "Returns model-space bounding boxes for specified element IDs.";
    public const string GetElementLocationsToolId = "get_element_locations";
    public const string GetElementLocationsDescription = "Returns point or curve locations for specified element IDs.";
    public const string SelectElementsToolId = "select_elements";
    public const string SelectElementsDescription = "Selects specified Revit elements in the active user interface.";
    public const string IsolateElementsToolId = "isolate_elements";
    public const string IsolateElementsDescription = "Temporarily isolates elements or categories in a view (everything else is hidden until reset_view_isolation).";
    public const string ResetViewIsolationToolId = "reset_view_isolation";
    public const string ResetViewIsolationDescription = "Turns off temporary hide/isolate in a view.";
    public const string HideElementsToolId = "hide_elements";
    public const string HideElementsDescription = "Hides elements or categories in a view permanently (until unhide_elements).";
    public const string UnhideElementsToolId = "unhide_elements";
    public const string UnhideElementsDescription = "Unhides elements or categories that were hidden in a view.";
    public const string SetViewStateToolId = "set_view_state";
    public const string SetViewStateDescription = "Sets a view display style, detail level, section box on/off and crop box on/off.";
    public const string SetSectionBoxToolId = "set_section_box";
    public const string SetSectionBoxDescription = "Sets a 3D view section box around elements (with an offset in mm) or turns it off.";
    public const string Create3DViewToolId = "create_3d_view";
    public const string Create3DViewDescription = "Creates a new isometric 3D view, optionally with a section box around given elements. Open it with open_view.";
    public const string DuplicateViewToolId = "duplicate_view";
    public const string DuplicateViewDescription = "Duplicates a view (duplicate, withDetailing or asDependent) with an optional name.";
    public const string OverrideGraphicsToolId = "override_graphics";
    public const string OverrideGraphicsDescription = "Overrides element graphics in a view: color, transparency, halftone, or resets them.";
    public const string CaptureViewToolId = "capture_view";
    public const string CaptureViewDescription = "Exports a view to a PNG file on the Revit computer and returns its path.";
    public const string GetViewStateToolId = "get_view_state";
    public const string GetViewStateDescription = "Reads a view display style, detail level, temporary isolate, section box, crop box, filters and hidden categories.";
    public const string GetElementQuantitiesToolId = "get_element_quantities";
    public const string GetElementQuantitiesDescription = "Reads per-material area, volume and painted-face area for elements, with totals per material (metraj check).";
    public const string ShowElementsToolId = "show_elements";
    public const string ShowElementsDescription = "Shows and zooms to specified Revit elements in the active view.";
    public const string OpenViewToolId = "open_view";
    public const string OpenViewDescription = "Activates a specified Revit view.";
    public const string OpenDocumentToolId = "open_document";
    public const string OpenDocumentDescription = "Opens a Revit project (.rvt) from a file path on the Revit computer and makes it the active document. If that file is already open, it is activated instead.";
    public const string SaveDocumentToolId = "save_document";
    public const string SaveDocumentDescription = "Saves the active Revit project to its current file. A workshared model is saved locally only; it is not synchronized with central.";
    public const string GetModelStatisticsToolId = "get_model_statistics";
    public const string GetModelStatisticsDescription = "Returns element counts grouped by category and high-level model statistics.";
    public const string GetUsedFamiliesToolId = "get_used_families_by_category";
    public const string GetUsedFamiliesDescription = "Lists families used by instances in a selected category.";
    public const string GetElementTypesToolId = "get_element_types";
    public const string GetElementTypesDescription = "Returns type elements for specified Revit element IDs.";
    public const string GetElementClassesToolId = "get_element_classes";
    public const string GetElementClassesDescription = "Returns Revit API class names for specified element IDs.";
    public const string GetChildrenToolId = "get_children_for_elements";
    public const string GetChildrenDescription = "Returns dependent, hosted, tagged, and nested element IDs for specified elements.";
    public const string GetHostsToolId = "get_host_elements";
    public const string GetHostsDescription = "Returns host element IDs for hosted Revit instances.";
    public const string GetMaterialLayersToolId = "get_material_layers";
    public const string GetMaterialLayersDescription = "Returns compound material layers for wall, floor, roof, and ceiling types.";
    public const string GetBoundaryToolId = "get_boundary_lines";
    public const string GetBoundaryDescription = "Returns boundary curve endpoints for rooms and spaces.";
    public const string GetWorksharingInfoToolId = "get_worksharing_information";
    public const string GetWorksharingInfoDescription = "Returns creator, owner, and last editor information for elements.";
    public const string GetViewFiltersToolId = "get_view_filters";
    public const string GetViewFiltersDescription = "Returns graphic filters applied to specified views.";
    public const string GetRoomsToolId = "get_rooms";
    public const string GetRoomsDescription = "Lists rooms with number, name, area, level, and placement status.";
    public const string GetSpacesToolId = "get_spaces";
    public const string GetSpacesDescription = "Lists MEP spaces with number, name, area, and level.";
    public const string GetSessionInfoToolId = "get_session_info";
    public const string GetSessionInfoDescription = "Returns the active Revit session, bridge identity, document and client information.";
    public const string GetParameterDefinitionsToolId = "get_parameter_definitions";
    public const string GetParameterDefinitionsDescription = "Returns parameter definitions and current values for specified Revit elements.";
    public const string ClearSelectionToolId = "clear_selection";
    public const string ClearSelectionDescription = "Clears the current Revit selection.";
    public const string GetViewportsToolId = "get_viewports";
    public const string GetViewportsDescription = "Returns viewports placed on specified sheets.";
    public const string GetAnnotationsToolId = "get_annotations";
    public const string GetAnnotationsDescription = "Lists dimensions, tags and text notes in a view.";
    public const string GetInterferenceCandidatesToolId = "get_interference_candidates";
    public const string GetInterferenceCandidatesDescription = "Finds likely geometric interference candidates by intersecting element bounding boxes.";
    public const string GetFamilyDetailsToolId = "get_family_details";
    public const string GetFamilyDetailsDescription = "Returns a family, its symbols, and parameter metadata.";
    public const string GetTagsToolId = "get_tags";
    public const string GetTagsDescription = "Reads tags in a view, including displayed text and tagged element IDs.";
    public const string GetTextNotesToolId = "get_text_notes";
    public const string GetTextNotesDescription = "Reads text notes by view or text search.";
    public const string GetDimensionTypesToolId = "get_dimension_types";
    public const string GetDimensionTypesDescription = "Lists dimension types in the active document.";
    public const string CheckModelInterferencesToolId = "check_model_interferences";
    public const string CheckModelInterferencesDescription = "Checks bounding-box interference between two element categories.";
    public const string GetElementsByProximityToolId = "get_elements_by_proximity";
    public const string GetElementsByProximityDescription = "Finds elements within a radius of a point or element.";
    public const string GetElementGeometryToolId = "get_element_geometry";
    public const string GetElementGeometryDescription = "Reads solid geometry totals (volume, surface area, faces, edges), centroid and bounding box of an element.";
    public const string GetElementIntersectionsToolId = "get_element_intersections";
    public const string GetElementIntersectionsDescription = "Finds elements whose geometry intersects a given element, optionally with intersection volume.";
    public const string ConvertCoordinatesToolId = "convert_coordinates";
    public const string ConvertCoordinatesDescription = "Converts points between internal, shared and linked-model coordinates.";
    public const string GetTypePropertiesToolId = "get_type_properties";
    public const string GetTypePropertiesDescription = "Reads type parameters and optional usage counts for element types or the types of elements.";
    public const string FindMatchingTypesToolId = "find_matching_types";
    public const string FindMatchingTypesDescription = "Finds element types in a category that match name and parameter conditions.";
    public const string ListUnusedTypesToolId = "list_unused_types";
    public const string ListUnusedTypesDescription = "Lists types of a category that have no placed instances, for example unused wall types.";
    public const string GetDependentElementsToolId = "get_dependent_elements";
    public const string GetDependentElementsDescription = "Lists elements that depend on the given elements (tags, dimensions, hosted elements).";
    public const string GetConnectedElementsToolId = "get_connected_elements";
    public const string GetConnectedElementsDescription = "Lists joined and connector-connected neighbour elements.";
    public const string GetElementsInRoomToolId = "get_elements_in_room";
    public const string GetElementsInRoomDescription = "Lists elements located in a room or space.";
    public const string CreateFamilyFromInstancesToolId = "create_family_from_instances";
    public const string CreateFamilyFromInstancesDescription = "Copies the solids of project elements into a new non-adaptive family, loads it and places an instance at the original location. Returns a volume and bounding box comparison. Preview with dryRun first.";
    public const string JoinGeometryToolId = "join_geometry";
    public const string JoinGeometryDescription = "Checks, joins, unjoins or switches the join order of two elements (JoinGeometryUtils). 'check' is read-only in effect. Reports Revit's refusal instead of failing silently. Supports dryRun.";
    public const string CreateWallToolId = "create_wall";
    public const string CreateWallDescription = "Creates walls from segments in millimetres on a level, with a wall type chosen by id or name (for example a 20 mm formwork wall type). A segment with midXMm/midYMm becomes a curved wall: an arc through start, mid and end. Supports dryRun.";
    public const string CreateGenericModelToolId = "create_generic_model";
    public const string CreateGenericModelDescription = "Creates a DirectShape (Generic Models by default) by extruding a closed plan polygon in millimetres. Supports dryRun.";
    public const string CreateScheduleToolId = "create_schedule";
    public const string CreateScheduleDescription = "Creates a schedule for a category with fields, filters, sorting, grouping and totals. Supports dryRun.";
    public const string ModifyScheduleToolId = "modify_schedule";
    public const string ModifyScheduleDescription = "Changes an existing schedule: rename, add or remove fields, replace filters and sorting, set totals. Supports dryRun.";
    public const string CreateSharedParameterToolId = "create_shared_parameter";
    public const string CreateSharedParameterDescription = "Creates a shared parameter (text, number, length, area, volume, yes/no) and binds it to categories as instance or type parameter.";
    public const string FindFormworkFacesToolId = "find_formwork_faces";
    public const string FindFormworkFacesDescription = "Lists the planar faces of concrete elements that need formwork (not top faces, not covered by other elements) with areas per element.";
    public const string CreateFormworkLayersToolId = "create_formwork_layers";
    public const string CreateFormworkLayersDescription = "Creates a thin DirectShape formwork layer on every formwork face of the given elements and tags it with the source element. Preview with dryRun.";
    public const string MoveElementsToolId = "move_elements";
    public const string MoveElementsDescription = "Moves elements by an offset in millimetres. Supports dryRun.";
    public const string RotateElementsToolId = "rotate_elements";
    public const string RotateElementsDescription = "Rotates elements about a vertical axis through a plan point. Supports dryRun.";
    public const string CopyElementsToolId = "copy_elements";
    public const string CopyElementsDescription = "Copies elements by an offset; count makes a linear array. Supports dryRun.";
    public const string ChangeElementTypeToolId = "change_element_type";
    public const string ChangeElementTypeDescription = "Changes the type of elements by type id or name. Reports elements that refuse. Supports dryRun.";
    public const string RenameElementToolId = "rename_element";
    public const string RenameElementDescription = "Renames a type, view, level or other named element. Supports dryRun.";
    public const string CreateSheetToolId = "create_sheet";
    public const string CreateSheetDescription = "Creates a sheet with number, name and optional title block. Supports dryRun.";
    public const string PlaceViewportToolId = "place_viewport";
    public const string PlaceViewportDescription = "Places a view or schedule on a sheet at a position in millimetres. Supports dryRun.";
    public const string CreatePlanViewToolId = "create_plan_view";
    public const string CreatePlanViewDescription = "Creates a floor, ceiling or structural plan view for a level. Supports dryRun.";
    public const string CreateSectionViewToolId = "create_section_view";
    public const string CreateSectionViewDescription = "Creates a section view from a plan line, a bottom and top elevation and a depth, all in millimetres. Supports dryRun.";
    public const string ApplyViewTemplateToolId = "apply_view_template";
    public const string ApplyViewTemplateDescription = "Applies a view template to views by template id or name. Supports dryRun.";
    public const string ExportPdfToolId = "export_pdf";
    public const string ExportPdfDescription = "Exports views or sheets to PDF in an absolute folder.";
    public const string ExportIfcToolId = "export_ifc";
    public const string ExportIfcDescription = "Exports the model to IFC2x3 or IFC4 in an absolute folder.";
    public const string ExportDwgToolId = "export_dwg";
    public const string ExportDwgDescription = "Exports views or sheets to DWG in an absolute folder.";
    public const string ExportScheduleToolId = "export_schedule";
    public const string ExportScheduleDescription = "Exports a schedule to CSV in an absolute folder.";
    public const string CreateMaterialToolId = "create_material";
    public const string CreateMaterialDescription = "Creates a material with colour and transparency. Supports dryRun.";
    public const string SetCompoundStructureToolId = "set_compound_structure";
    public const string SetCompoundStructureDescription = "Sets the layers (function, thickness, material) of a wall, floor or roof type, optionally on a duplicated type, for example a 20 mm formwork wall type. Supports dryRun.";
    public const string CreateStructuralElementToolId = "create_structural_element";
    public const string CreateStructuralElementDescription = "Places a structural column, beam or foundation from a family type at millimetre coordinates on a level. Supports dryRun.";
    public const string CreateRebarToolId = "create_rebar";
    public const string CreateRebarDescription = "Creates a rebar bar from a polyline in millimetres inside a host element. Supports dryRun.";
    public const string BatchToolId = "batch";
    public const string BatchDescription = "Runs up to 20 model-changing tools in order inside one undo group. Any failure rolls everything back. Supports dryRun.";
    public const string PurgeUnusedToolId = "purge_unused";
    public const string PurgeUnusedDescription = "Deletes elements Revit reports as unused (Purge Unused). Needs approval in Revit. Preview with dryRun.";
    public const string SetPhaseToolId = "set_phase";
    public const string SetPhaseDescription = "Sets the created and demolished phase of elements by phase name. Supports dryRun.";
    public const string AssignWorksetToolId = "assign_workset";
    public const string AssignWorksetDescription = "Moves elements to a user workset by name in a workshared model. Supports dryRun.";
    public const string CreateLevelToolId = "create_level";
    public const string CreateLevelDescription = "Creates a level at an elevation in millimetres, optionally with a floor plan view. Supports dryRun.";
    public const string CreateGridToolId = "create_grid";
    public const string CreateGridDescription = "Creates straight grid lines from plan coordinates in millimetres, with optional names. Supports dryRun.";
    public const string CreateFloorToolId = "create_floor";
    public const string CreateFloorDescription = "Creates a floor from a closed plan polygon in millimetres on a level with a floor type. A point may carry arcMidXMm/arcMidYMm to curve the edge to the next point. Supports dryRun.";
    public const string CreateRoomsToolId = "create_rooms";
    public const string CreateRoomsDescription = "Creates rooms in every enclosed, still empty region of a level. Supports dryRun.";
    public const string CreateRoomsAtPointsToolId = "create_rooms_at_points";
    public const string CreateRoomsAtPointsDescription = "Places rooms at plan points in millimetres (one per point, inside a region enclosed by walls or room separation lines) and sets their name and number. Failed points are reported. Supports dryRun.";
    public const string MirrorElementsToolId = "mirror_elements";
    public const string MirrorElementsDescription = "Mirrors elements about a vertical plane through a plan line, as copies or in place. Supports dryRun.";
    public const string GroupElementsToolId = "group_elements";
    public const string GroupElementsDescription = "Groups elements into a named model group. Supports dryRun.";
    public const string CreateViewFilterToolId = "create_view_filter";
    public const string CreateViewFilterDescription = "Creates a parameter-rule view filter for categories and optionally applies it to a view with a colour override. Supports dryRun.";
    public const string AddRevisionToolId = "add_revision";
    public const string AddRevisionDescription = "Adds a project revision with description, date, issued by and issued to. Supports dryRun.";
    public const string RemoveCadLinksToolId = "remove_cad_links";
    public const string RemoveCadLinksDescription = "Deletes linked CAD files, optionally imported CAD too. Needs approval in Revit. Preview with dryRun.";
    public const string CreatePipeToolId = "create_pipe";
    public const string CreatePipeDescription = "Creates a straight pipe between two points in millimetres with a pipe type and piping system type. Supports dryRun.";
    public const string CreateDuctToolId = "create_duct";
    public const string CreateDuctDescription = "Creates a straight duct between two points in millimetres with a duct type and mechanical system type. Supports dryRun.";
    public const string GetMepSystemsToolId = "get_mep_systems";
    public const string GetMepSystemsDescription = "Lists piping, duct and electrical systems with element counts and base equipment.";
    public const string CloseModelToolId = "close_model";
    public const string CloseModelDescription = "Closes a model that was opened in the background, optionally saving it first. Refuses the active project and unsaved changes unless told.";
    public const string BatchProcessFilesToolId = "batch_process_files";
    public const string BatchProcessFilesDescription = "Opens many .rvt files in the background one by one, runs extract and export tasks on each, closes them and writes outputs to a folder. Resumable with jobId.";
    public const string ExtractModelDataToolId = "extract_model_data";
    public const string ExtractModelDataDescription = "Writes elements with category, type, level, bounding box and chosen parameters to a JSON or CSV file. Works on a .rvt path without opening it in the UI.";
    public const string ExtractLevelsAndGridsToolId = "extract_levels_and_grids";
    public const string ExtractLevelsAndGridsDescription = "Reads levels, grids, base point, survey point and project location in millimetres. Works on a .rvt path without opening it in the UI.";
    public const string ExtractGeometrySummaryToolId = "extract_geometry_summary";
    public const string ExtractGeometrySummaryDescription = "Writes light geometry per element: curve ends, points, footprints, thickness, area and volume. Works on a .rvt path without opening it in the UI.";
    public const string GetJobStatusToolId = "get_job_status";
    public const string GetJobStatusDescription = "Shows progress and per-file results of batch jobs, also after a Revit restart when outputFolder is given.";
    public const string PlaceMepFixturesToolId = "place_mep_fixtures";
    public const string PlaceMepFixturesDescription = "Places air terminals, luminaires, devices and other non-hosted MEP families at points on a level.";
    public const string FindMepDisconnectsToolId = "find_mep_disconnects";
    public const string FindMepDisconnectsDescription = "Finds open connectors on ducts, pipes, cable trays, conduits, fittings and equipment.";
    public const string SetMepSystemTypeToolId = "set_mep_system_type";
    public const string SetMepSystemTypeDescription = "Changes the system type of ducts and pipes by system type name.";
    public const string GetSystemInventoryToolId = "get_system_inventory";
    public const string GetSystemInventoryDescription = "Lists mechanical, piping and electrical systems with type, element count and flow or load.";
    public const string GetPanelScheduleToolId = "get_panel_schedule";
    public const string GetPanelScheduleDescription = "Reads electrical panels with their circuits, loads, poles, voltage and rating.";
    public const string GetStructuralLoadsToolId = "get_structural_loads";
    public const string GetStructuralLoadsDescription = "Lists point, line and area loads with host, load case and force and moment vectors.";
    public const string SetStructuralLoadToolId = "set_structural_load";
    public const string SetStructuralLoadDescription = "Creates a point or line load on an analytical member from kN and kNm values.";
    public const string AnalyzeStructuralConnectionsToolId = "analyze_structural_connections";
    public const string AnalyzeStructuralConnectionsDescription = "Lists structural connections by type and finds framing members that have none.";
    public const string ListRebarToolId = "list_rebar";
    public const string ListRebarDescription = "Summarises reinforcement per host with bar counts, lengths and estimated steel mass.";
    public const string CreateSpaceToolId = "create_space";
    public const string CreateSpaceDescription = "Places MEP spaces at points or in every enclosed region of a level.";
    public const string GetRoomOpeningsToolId = "get_room_openings";
    public const string GetRoomOpeningsDescription = "Lists doors and windows per room with counts and opening areas.";
    public const string ComputeRoomFinishesToolId = "compute_room_finishes";
    public const string ComputeRoomFinishesDescription = "Computes floor, wall and ceiling finish areas per room and per finish name.";
    public const string CreateRoomFinishesToolId = "create_room_finishes";
    public const string CreateRoomFinishesDescription = "Models wall finish layers (and optional floor finish) along a room's inner boundary without duplicating existing project wall types.";
    public const string ListSavedToolsToolId = "list_saved_tools";
    public const string ListSavedToolsDescription = "Lists user-saved reusable Revit Python tools baked from previous runs.";
    public const string RunSavedToolToolId = "run_saved_tool";
    public const string RunSavedToolDescription = "Runs a saved reusable Revit tool by id or name inside a guarded transaction.";
    public const string TagAllAreasToolId = "tag_all_areas";
    public const string TagAllAreasDescription = "Tags every untagged area in an area plan view.";
    public const string ListParameterBindingsToolId = "list_parameter_bindings";
    public const string ListParameterBindingsDescription = "Lists project and shared parameter bindings with categories, group and GUID.";
    public const string RemoveParameterBindingToolId = "remove_parameter_binding";
    public const string RemoveParameterBindingDescription = "Unbinds project or shared parameters by name. Their values are lost.";
    public const string ExportSharedParameterFileToolId = "export_shared_parameter_file";
    public const string ExportSharedParameterFileDescription = "Writes the shared parameters of the project to a shared parameter text file.";
    public const string SetParameterValueByGuidToolId = "set_parameter_value_by_guid";
    public const string SetParameterValueByGuidDescription = "Sets a shared parameter on elements by its GUID.";
    public const string AcquireCoordinatesFromLinkToolId = "acquire_coordinates_from_link";
    public const string AcquireCoordinatesFromLinkDescription = "Acquires shared coordinates from a linked Revit model.";
    public const string PublishCoordinatesToLinkToolId = "publish_coordinates_to_link";
    public const string PublishCoordinatesToLinkDescription = "Publishes the project shared coordinates to its links.";
    public const string ImportCadToViewToolId = "import_cad_to_view";
    public const string ImportCadToViewDescription = "Imports a DWG or DXF file into one view only.";
    public const string GetMaterialPropertiesToolId = "get_material_properties";
    public const string GetMaterialPropertiesDescription = "Reads material identity, graphics, appearance, structural and thermal assets.";
    public const string SetMaterialIdentityToolId = "set_material_identity";
    public const string SetMaterialIdentityDescription = "Edits material identity fields, class and category.";
    public const string SetMaterialAppearanceToolId = "set_material_appearance";
    public const string SetMaterialAppearanceDescription = "Edits material colour, transparency, patterns and appearance asset.";
    public const string SetMaterialAssetsToolId = "set_material_assets";
    public const string SetMaterialAssetsDescription = "Assigns structural and thermal assets to a material by asset name.";
    public const string DuplicateMaterialToolId = "duplicate_material";
    public const string DuplicateMaterialDescription = "Duplicates a material under a new name.";
    public const string AssignMaterialToElementToolId = "assign_material_to_element";
    public const string AssignMaterialToElementDescription = "Assigns a material to the material parameter of elements or their types.";
    public const string GetMaterialTakeoffToolId = "get_material_takeoff";
    public const string GetMaterialTakeoffDescription = "Sums material area and volume over elements, optionally by category.";
    public const string DuplicateSheetToolId = "duplicate_sheet";
    public const string DuplicateSheetDescription = "Copies a sheet with its title block, parameters, schedules and optionally duplicated views at the same positions. Supports dryRun.";
    public const string RenumberSheetsToolId = "renumber_sheets";
    public const string RenumberSheetsDescription = "Renumbers sheets in bulk with prefix, start, step and digits or an explicit mapping, without number clashes. Supports dryRun.";
    public const string CreatePlaceholderSheetToolId = "create_placeholder_sheet";
    public const string CreatePlaceholderSheetDescription = "Creates placeholder sheets with number and name. Supports dryRun.";
    public const string AssignRevisionToSheetToolId = "assign_revision_to_sheet";
    public const string AssignRevisionToSheetDescription = "Assigns or removes a revision on sheets by id, sequence number or description. Supports dryRun.";
    public const string GetTitleblockParametersToolId = "get_titleblock_parameters";
    public const string GetTitleblockParametersDescription = "Reads the sheet and title block parameters of sheets with their values and read-only flags.";
    public const string SetTitleblockParametersToolId = "set_titleblock_parameters";
    public const string SetTitleblockParametersDescription = "Sets sheet and title block parameters for many sheets at once. Supports dryRun.";
    public const string ListViewTemplatesToolId = "list_view_templates";
    public const string ListViewTemplatesDescription = "Lists view templates with view type and the number of views that use them.";
    public const string CreateViewTemplateFromViewToolId = "create_view_template_from_view";
    public const string CreateViewTemplateFromViewDescription = "Creates a view template from the settings of a view. Supports dryRun.";
    public const string DuplicateViewTemplateToolId = "duplicate_view_template";
    public const string DuplicateViewTemplateDescription = "Duplicates a view template under a new name. Supports dryRun.";
    public const string DeleteViewTemplateToolId = "delete_view_template";
    public const string DeleteViewTemplateDescription = "Deletes a view template, refusing when views still use it unless forced. Supports dryRun.";
    public const string SaveSelectionToolId = "save_selection";
    public const string SaveSelectionDescription = "Saves elements as a named selection set that can be loaded later. Supports dryRun.";
    public const string ListSavedSelectionsToolId = "list_saved_selections";
    public const string ListSavedSelectionsDescription = "Lists saved selection sets with element counts and the views that use them as filters.";
    public const string LoadSelectionToolId = "load_selection";
    public const string LoadSelectionDescription = "Selects the elements of a saved selection set in Revit, replacing or extending the current selection.";
    public const string DeleteSavedSelectionToolId = "delete_saved_selection";
    public const string DeleteSavedSelectionDescription = "Deletes a saved selection set, refusing when view filters use it unless forced. Supports dryRun.";
    public const string GetGroupsToolId = "get_groups";
    public const string GetGroupsDescription = "Lists model and detail group types with instance counts, or the members of one group.";
    public const string GetAssembliesToolId = "get_assemblies";
    public const string GetAssembliesDescription = "Lists assemblies with member counts, or the members of one assembly.";
    public const string ExportDgnToolId = "export_dgn";
    public const string ExportDgnDescription = "Exports views or sheets to DGN in an absolute folder.";
    public const string ExportDwfToolId = "export_dwf";
    public const string ExportDwfDescription = "Exports views or sheets to DWF in an absolute folder.";
    public const string ExportFbxToolId = "export_fbx";
    public const string ExportFbxDescription = "Exports 3D views to FBX in an absolute folder.";
    public const string ExportGbxmlToolId = "export_gbxml";
    public const string ExportGbxmlDescription = "Exports the energy model to gbXML in an absolute folder.";
    public const string ExportRoomDataToolId = "export_room_data";
    public const string ExportRoomDataDescription = "Exports rooms with number, name, level, area, perimeter, volume, department, finishes and chosen parameters to CSV or JSON.";
    public const string ExportElementsDataToolId = "export_elements_data";
    public const string ExportElementsDataDescription = "Exports the elements of a category with chosen parameters to CSV or JSON.";
    public const string CreateViewSheetSetToolId = "create_view_sheet_set";
    public const string CreateViewSheetSetDescription = "Creates a named view and sheet set for printing and export. Supports dryRun.";
    public const string GetPrintSettingsToolId = "get_print_settings";
    public const string GetPrintSettingsDescription = "Reads the printer, print range, print settings and view and sheet sets of the project.";
    public const string EditWallToolId = "edit_wall";
    public const string EditWallDescription = "Changes walls in bulk: base and top constraints, offsets, unconnected height, attach or detach top and base, flip, location line, join ends and type. Supports dryRun.";
    public const string CreateProfileWallToolId = "create_profile_wall";
    public const string CreateProfileWallDescription = "Creates a wall from a closed outline in the wall plane, such as a gable or a wall with a cut corner. Supports dryRun.";
    public const string CreateWallSweepToolId = "create_wall_sweep";
    public const string CreateWallSweepDescription = "Adds a sweep or a reveal with a loaded profile family to walls. Supports dryRun.";
    public const string CreateSlopedFloorToolId = "create_sloped_floor";
    public const string CreateSlopedFloorDescription = "Creates a floor with a slope arrow and slope in percent and reports the measured slope. Supports dryRun.";
    public const string EditSlabShapeToolId = "edit_slab_shape";
    public const string EditSlabShapeDescription = "Edits a floor shape: adds points with offsets, moves vertices or resets the shape, and lists the vertices. Supports dryRun.";
    public const string EditRoofSlopesToolId = "edit_roof_slopes";
    public const string EditRoofSlopesDescription = "Lists and changes the slope, overhang and slope definition of footprint roof edges. Supports dryRun.";
    public const string CreateMassToolId = "create_mass";
    public const string CreateMassDescription = "Creates an extruded mass from a plan polygon and reports volume and surface area. Supports dryRun.";
    public const string SetSunSettingsToolId = "set_sun_settings";
    public const string SetSunSettingsDescription = "Sets the sun study of a view: mode, date and time, azimuth and altitude. Supports dryRun.";
    public const string PlaceDoorsWindowsToolId = "place_doors_windows";
    public const string PlaceDoorsWindowsDescription = "Places doors and windows in walls at a distance or fraction along the wall, with type, sill height, flips and mark. Supports dryRun.";
    public const string FlipDoorsWindowsToolId = "flip_doors_windows";
    public const string FlipDoorsWindowsDescription = "Flips the hand and or facing of doors and windows. Supports dryRun.";
    public const string NumberDoorsWindowsToolId = "number_doors_windows";
    public const string NumberDoorsWindowsDescription = "Numbers doors and windows in plan order or by room (101A, 101B) with prefix and unique values. Supports dryRun.";
    public const string CreateRoomSeparationLinesToolId = "create_room_separation_lines";
    public const string CreateRoomSeparationLinesDescription = "Draws room separation lines in a floor plan from segments or a closed polygon. Supports dryRun.";
    public const string NumberRoomsToolId = "number_rooms";
    public const string NumberRoomsDescription = "Numbers rooms in plan order with prefix and unique numbers, by level. Supports dryRun.";
    public const string CreateAreasToolId = "create_areas";
    public const string CreateAreasDescription = "Creates areas of an area scheme from polygons, drawing boundary lines and the area plan when needed. Supports dryRun.";
    public const string GetAreasToolId = "get_areas";
    public const string GetAreasDescription = "Lists areas with number, name, level, scheme, area and perimeter, flags unplaced or not enclosed areas and totals per scheme and level.";
    public const string GetCurtainGridToolId = "get_curtain_grid";
    public const string GetCurtainGridDescription = "Reports the grid lines, panels, panel types and mullions of a curtain wall.";
    public const string EditCurtainGridToolId = "edit_curtain_grid";
    public const string EditCurtainGridDescription = "Adds vertical and horizontal grid lines by position or spacing to a curtain wall, adds mullions and sets panel types. Supports dryRun.";
    public const string GetCadCurvesToolId = "get_cad_curves";
    public const string GetCadCurvesDescription = "Lists the polylines of an imported or linked CAD file with length, extents and elevation range, and can find flat straight stretches such as stations.";
    public const string PlaceAdaptiveAlongPathToolId = "place_adaptive_along_path";
    public const string PlaceAdaptiveAlongPathDescription = "Places adaptive components ring by ring along a CAD polyline, model line or point path, skipping excluded chainage ranges such as stations.";
    public const string FindClashesToolId = "find_clashes";
    public const string FindClashesDescription = "Finds geometric clashes between two groups of elements and reports clash volume and centre point.";
    public const string CheckoutElementsToolId = "checkout_elements";
    public const string CheckoutElementsDescription = "Checks out elements in a workshared model and reports who owns the ones that are not available.";
    public const string CreateLocalCopyToolId = "create_local_copy";
    public const string CreateLocalCopyDescription = "Creates a local copy of a central model file.";
    public const string OpenModelDetachedToolId = "open_model_detached";
    public const string OpenModelDetachedDescription = "Opens a model detached from central, keeping or discarding worksets, with control over which worksets open.";
    public const string CheckNamingToolId = "check_naming";
    public const string CheckNamingDescription = "Checks names of views, sheets, levels, grids, worksets, materials, families or types against regular expression rules and lists the violations.";
    public const string AuditViewsToolId = "audit_views";
    public const string AuditViewsDescription = "Finds views not placed on a sheet, views without a view template and empty sheets.";
    public const string AuditFamiliesToolId = "audit_families";
    public const string AuditFamiliesDescription = "Lists in-place families and loadable model families that have no placed instances.";
    public const string AuditCadImportsToolId = "audit_cad_imports";
    public const string AuditCadImportsDescription = "Lists imported and linked CAD files and flags imports that bloat the model.";
    public const string GetModelFileReportToolId = "get_model_file_report";
    public const string GetModelFileReportDescription = "Reports file size, central file, links with sizes, warning count, in-place families, CAD imports and view counts.";
    public const string CreateMepFittingToolId = "create_mep_fitting";
    public const string CreateMepFittingDescription = "Creates an elbow, transition, union or tee fitting between the ends of pipes, ducts, conduits or cable trays. Supports dryRun.";
    public const string ConnectMepElementsToolId = "connect_mep_elements";
    public const string ConnectMepElementsDescription = "Connects the closest free ends of two MEP elements within a tolerance. Supports dryRun.";
    public const string SetPipeSlopeToolId = "set_pipe_slope";
    public const string SetPipeSlopeDescription = "Sets the slope in percent on pipes. Supports dryRun.";
    public const string CreateCableTrayToolId = "create_cable_tray";
    public const string CreateCableTrayDescription = "Creates a cable tray run between two points in millimetres. Supports dryRun.";
    public const string CreateConduitToolId = "create_conduit";
    public const string CreateConduitDescription = "Creates a conduit run between two points in millimetres. Supports dryRun.";
    public const string CreateToposolidToolId = "create_toposolid";
    public const string CreateToposolidDescription = "Creates a toposolid from a boundary polygon and surface points in millimetres. Supports dryRun.";
    public const string LinkPointCloudToolId = "link_point_cloud";
    public const string LinkPointCloudDescription = "Links an RCP or RCS point cloud file and places it at an offset and rotation.";
    public const string SetCropRegionToolId = "set_crop_region";
    public const string SetCropRegionDescription = "Sets or switches the crop region of a view to the bounding box of elements or to a box in millimetres. Supports dryRun.";
    public const string SetWorksetVisibilityToolId = "set_workset_visibility";
    public const string SetWorksetVisibilityDescription = "Shows, hides or resets user worksets in views. Supports dryRun.";
    public const string CreateRevisionCloudToolId = "create_revision_cloud";
    public const string CreateRevisionCloudDescription = "Creates a revision cloud from a closed polygon in a view, on the latest open revision. Supports dryRun.";
    public const string PlaceDetailComponentToolId = "place_detail_component";
    public const string PlaceDetailComponentDescription = "Places detail component families in a view at positions in millimetres. Supports dryRun.";
    public const string CreateStirrupsToolId = "create_stirrups";
    public const string CreateStirrupsDescription = "Creates closed rectangular stirrups along a beam or column with optional dense end zones. Supports dryRun.";
    public const string CreateLongitudinalBarsToolId = "create_longitudinal_bars";
    public const string CreateLongitudinalBarsDescription = "Creates straight longitudinal bars in a beam or column section: top, bottom and side bars. Supports dryRun.";
    public const string SetRebarLayoutToolId = "set_rebar_layout";
    public const string SetRebarLayoutDescription = "Sets the layout rule of rebar sets: single, fixed number, maximum spacing, number with spacing or minimum clear spacing. Supports dryRun.";
    public const string SetRebarCoverToolId = "set_rebar_cover";
    public const string SetRebarCoverDescription = "Sets the rebar cover type on top, bottom and other faces of concrete hosts. Supports dryRun.";
    public const string GetRebarQuantitiesToolId = "get_rebar_quantities";
    public const string GetRebarQuantitiesDescription = "Totals rebar bars, length and weight by bar type and by host.";
    public const string CreatePhaseFilterToolId = "create_phase_filter";
    public const string CreatePhaseFilterDescription = "Creates a phase filter and sets how new, existing, demolished and temporary elements are shown. Supports dryRun.";
    public const string SetViewPhaseToolId = "set_view_phase";
    public const string SetViewPhaseDescription = "Sets the phase and phase filter of views. Supports dryRun.";
    public const string GetDesignOptionsToolId = "get_design_options";
    public const string GetDesignOptionsDescription = "Lists design options with their set, primary flag, element count and the active option. Creating or assigning options is not available in the Revit API.";
    public const string BatchCreateSheetsToolId = "batch_create_sheets";
    public const string BatchCreateSheetsDescription = "Creates many sheets at once from a list of numbers and names with one title block type. Supports dryRun.";
    public const string ChangeTitleBlockToolId = "change_title_block";
    public const string ChangeTitleBlockDescription = "Switches the title block type on sheets, or places one where missing. Supports dryRun.";
    public const string AlignViewportsToolId = "align_viewports";
    public const string AlignViewportsDescription = "Aligns viewports on a sheet by edge or centre to a reference viewport. Supports dryRun.";
    public const string PlaceScheduleOnSheetToolId = "place_schedule_on_sheet";
    public const string PlaceScheduleOnSheetDescription = "Places a schedule on a sheet at a position in millimetres. Supports dryRun.";
    public const string RenameViewsToolId = "rename_views";
    public const string RenameViewsDescription = "Renames views, sheet names or sheet numbers with a regular expression, prefix and suffix. Supports dryRun.";
    public const string PlaceAlongPathToolId = "place_along_path";
    public const string PlaceAlongPathDescription = "Places a family at equal spacing along a polyline or a model line, aligned to the path, with optional chainage written to a parameter. Supports dryRun.";
    public const string AssignChainageToolId = "assign_chainage";
    public const string AssignChainageDescription = "Writes the chainage (km+m) and side offset of elements measured along a path into parameters. Supports dryRun.";
    public const string ExportNwcToolId = "export_nwc";
    public const string ExportNwcDescription = "Exports the model or a 3D view to a Navisworks NWC file. Needs the Navisworks exporter installed in Revit.";
    public const string ExportImagesToolId = "export_images";
    public const string ExportImagesDescription = "Exports views or sheets as PNG, JPG, TIFF or BMP images.";
    public const string ImportParameterDataToolId = "import_parameter_data";
    public const string ImportParameterDataDescription = "Writes parameter values from a CSV file or rows to elements matched by ElementId, UniqueId or a key parameter. Supports dryRun.";
    public const string CopyParameterValuesToolId = "copy_parameter_values";
    public const string CopyParameterValuesDescription = "Copies the value of one parameter into another on elements or a whole category. Supports dryRun.";
    public const string SetGlobalParameterToolId = "set_global_parameter";
    public const string SetGlobalParameterDescription = "Creates a global parameter or changes its value. Supports dryRun.";
    public const string BindParameterToCategoriesToolId = "bind_parameter_to_categories";
    public const string BindParameterToCategoriesDescription = "Adds categories to the binding of a project or shared parameter. Supports dryRun.";
    public const string CreateAdaptiveInstanceToolId = "create_adaptive_instance";
    public const string CreateAdaptiveInstanceDescription = "Places an adaptive component from placement points in millimetres. The point count must match the family. Supports dryRun.";
    public const string CreateOpeningToolId = "create_opening";
    public const string CreateOpeningDescription = "Creates an opening: wall (two corners), floor/roof/ceiling (sketch profile) or shaft (between two levels). Supports dryRun.";
    public const string CreateReferencePlaneToolId = "create_reference_plane";
    public const string CreateReferencePlaneDescription = "Creates a reference plane from two end points in millimetres, optionally named. Supports dryRun.";
    public const string CreateModelLinesToolId = "create_model_lines";
    public const string CreateModelLinesDescription = "Creates model lines and arcs in 3D from millimetre coordinates. Supports dryRun.";
    public const string CreateWorkPlaneToolId = "create_work_plane";
    public const string CreateWorkPlaneDescription = "Creates a named work plane (sketch plane) from an origin and normal in millimetres. Supports dryRun.";
    public const string CreateRoofToolId = "create_roof";
    public const string CreateRoofDescription = "Creates a footprint roof from a closed plan polygon with an optional slope. Supports dryRun.";
    public const string CreateCeilingToolId = "create_ceiling";
    public const string CreateCeilingDescription = "Creates a ceiling from a closed plan polygon at a height above a level. Supports dryRun.";
    public const string CreateStairsToolId = "create_stairs";
    public const string CreateStairsDescription = "Creates a straight stair run between two levels along a centre line in millimetres. Supports dryRun.";
    public const string CreateRailingToolId = "create_railing";
    public const string CreateRailingDescription = "Creates a railing along a polyline path in millimetres. Supports dryRun.";
    public const string CreateTopographyToolId = "create_topography";
    public const string CreateTopographyDescription = "Creates a topography surface from 3D points in millimetres. Supports dryRun.";
    public const string AlignElementsToolId = "align_elements";
    public const string AlignElementsDescription = "Aligns elements to another element or a coordinate along x, y or z by their bounding boxes. Supports dryRun.";
    public const string SplitElementToolId = "split_element";
    public const string SplitElementDescription = "Splits a wall, beam, pipe or duct with a straight location line at a distance or ratio. Supports dryRun.";
    public const string TrimExtendElementsToolId = "trim_extend_elements";
    public const string TrimExtendElementsDescription = "Trims or extends two straight walls or beams to their corner in plan. Supports dryRun.";
    public const string PinElementsToolId = "pin_elements";
    public const string PinElementsDescription = "Pins or unpins elements. Supports dryRun.";
    public const string GetProjectLocationToolId = "get_project_location";
    public const string GetProjectLocationDescription = "Reads site location, project position, project base point and survey point with shared coordinates.";
    public const string SetProjectPositionToolId = "set_project_position";
    public const string SetProjectPositionDescription = "Sets the shared coordinates and true north angle of the project origin. Supports dryRun.";
    public const string SetBasePointToolId = "set_base_point";
    public const string SetBasePointDescription = "Moves the project base point or survey point by shared coordinates. Supports dryRun.";
    public const string SetProjectInfoToolId = "set_project_info";
    public const string SetProjectInfoDescription = "Writes project information fields such as name, number, address, client and status. Supports dryRun.";
    public const string SetProjectUnitsToolId = "set_project_units";
    public const string SetProjectUnitsDescription = "Sets the display unit and rounding for length, area, volume or angle. Supports dryRun.";
    public const string AddRevitLinkToolId = "add_revit_link";
    public const string AddRevitLinkDescription = "Links a Revit file by absolute path and places an instance at the project origin.";
    public const string LinkCadToolId = "link_cad";
    public const string LinkCadDescription = "Links a DWG or DXF file by absolute path at the origin of the project, optionally rotated (degrees about the origin) and moved (originXMm/originYMm in millimetres) so it lines up with the model.";
    public const string ManageLinkToolId = "manage_link";
    public const string ManageLinkDescription = "Loads, unloads or reloads a Revit link by id or name.";
    public const string LinkIfcToolId = "link_ifc";
    public const string LinkIfcDescription = "Links an IFC file by creating a Revit file from it, and places an instance.";
    public const string SyncWithCentralToolId = "sync_with_central";
    public const string SyncWithCentralDescription = "Synchronises a workshared model with central and optionally relinquishes elements. Needs approval in Revit.";
    public const string CreateWorksetToolId = "create_workset";
    public const string CreateWorksetDescription = "Creates a user workset in a workshared model. Supports dryRun.";
    public const string RelinquishOwnershipToolId = "relinquish_ownership";
    public const string RelinquishOwnershipDescription = "Relinquishes all elements and worksets the user owns in a workshared model.";
    public const string ResolveWarningsToolId = "resolve_warnings";
    public const string ResolveWarningsDescription = "Deletes identical duplicate elements or joins overlapping walls and floors reported as warnings. Needs approval in Revit. Preview with dryRun.";
    public const string CreateCalloutToolId = "create_callout";
    public const string CreateCalloutDescription = "Creates a callout view inside a parent view from two corners in millimetres. Supports dryRun.";
    public const string CreateDraftingViewToolId = "create_drafting_view";
    public const string CreateDraftingViewDescription = "Creates a drafting view with an optional name and scale. Supports dryRun.";
    public const string CreateLegendToolId = "create_legend";
    public const string CreateLegendDescription = "Creates a legend by copying an existing legend of the project. Supports dryRun.";
    public const string CreateElevationViewToolId = "create_elevation_view";
    public const string CreateElevationViewDescription = "Creates an elevation marker in a plan view and elevation views for the chosen directions. Supports dryRun.";
    public const string ApplyColorSchemeToolId = "apply_color_scheme";
    public const string ApplyColorSchemeDescription = "Applies a colour fill scheme (for example rooms) to a view. Supports dryRun.";
    public const string ApplyScopeBoxToolId = "apply_scope_box";
    public const string ApplyScopeBoxDescription = "Assigns a scope box to views. Supports dryRun.";
    public const string UndoLastToolId = "undo_last";
    public const string UndoLastDescription = "Undoes the newest model-changing operation of this Revit session through Revit's Undo. Refused when the model changed since that operation. Needs approval in Revit. Confirm the outcome with get_operation_result.";
    public const string GetOperationResultToolId = "get_operation_result";
    public const string GetOperationResultDescription = "Returns the recorded outcome of a committed model change by operationId (or the latest, optionally of one tool): status, revisions and changed element ids. Use it after a timeout to learn what really happened.";
    public const string GeometryHealthCheckToolId = "geometry_health_check";
    public const string GeometryHealthCheckDescription = "Checks the solids of an element: surface kinds with real parameters (cylinder radius and axis, hermite control points), micro faces, micro edges and open edges. Read-only. Self-intersection is not tested.";
    public const string SolidBooleanToolId = "solid_boolean";
    public const string SolidBooleanDescription = "Union, difference or intersect between the solids of two groups of elements and writes the result as a DirectShape. Returns a failure, never zero volume, when the operation does not produce a valid solid; retries with tiny shifts of operand B. Supports dryRun.";
    public const string ExecuteRevitCodeToolId = "execute_revit_code";
    public const string ExecuteRevitCodeDescription = "Runs a short IronPython script against the active Revit document when no dedicated tool fits. Variables: doc, uidoc, app, uiapp; the Revit API (Autodesk.Revit.DB and UI) is already imported, so write e.g. FilteredElementCollector(doc).OfClass(Wall) directly. Put the value to return in a variable named result and use print() for logging. A transaction is already open: do not start your own. Element IDs are long values (ElementId(123), element.Id.Value). Only the Revit API, math and System.Collections.Generic are available: no files, network, processes or reflection. Always run with dryRun first (the script runs and every change is rolled back); a real run asks the person in Revit for approval and shows the code.";
    public const string DeleteElementsToolId = "delete_elements";
    public const string DeleteElementsDescription = "Deletes project elements. Run with dryRun first; a real delete needs confirmDeleteCount from the preview and refuses unexpected dependents.";
    public const string GetElementCountToolId = "get_element_count";
    public const string GetElementCountDescription = "Counts model elements by category.";
    public const string SearchElementsToolId = "search_elements";
    public const string SearchElementsDescription = "Searches elements by name, family, type, mark, or comments.";
    public const string GetFamilyTypesToolId = "get_family_types";
    public const string GetFamilyTypesDescription = "Lists types and parameters for a family.";
    public const string GetFamilyInstancesToolId = "get_family_instances";
    public const string GetFamilyInstancesDescription = "Lists placed instances of a family.";
    public const string ListRevitSessionsToolId = "list_revit_sessions";
    public const string ListRevitSessionsDescription = "Lists Revit processes and the model connected to this bridge.";
    public const string SetParameterToolId = "set_parameter";
    public const string SetParameterDescription = "Sets one writable parameter on one element, with dry-run preview.";
    public const string BatchSetParametersToolId = "batch_set_parameters";
    public const string BatchSetParametersDescription = "Sets one parameter on multiple elements in one transaction.";
    public const string UpdateTextNotesToolId = "update_text_notes";
    public const string UpdateTextNotesDescription = "Updates existing text notes with dry-run preview.";
    public const string GetSpotDimensionsToolId = "get_spot_dimensions";
    public const string GetSpotDimensionsDescription = "Reads spot elevations and spot coordinates in a view.";
    public const string FindUntaggedElementsToolId = "find_untagged_elements";
    public const string FindUntaggedElementsDescription = "Finds visible elements of selected categories without tags in a view.";
    public const string CheckAnnotationClashesToolId = "check_annotation_clashes";
    public const string CheckAnnotationClashesDescription = "Finds overlapping annotation bounding boxes in a view.";
    public const string RemoveEmptyTagsToolId = "remove_empty_tags";
    public const string RemoveEmptyTagsDescription = "Removes tags with blank displayed text, with dry-run preview.";
    public const string RemoveAnnotationsInViewToolId = "remove_annotations_in_view";
    public const string RemoveAnnotationsInViewDescription = "Removes dimensions, tags and text notes from a view, with dry-run preview.";
    public const string CreateTextNoteToolId = "create_text_note";
    public const string CreateTextNoteDescription = "Creates text notes in a view.";
    public const string CreateDetailLinesToolId = "create_detail_lines";
    public const string CreateDetailLinesDescription = "Creates detail lines in a view from point pairs.";
    public const string FindReplaceTextToolId = "find_replace_text";
    public const string FindReplaceTextDescription = "Finds and replaces text note content with dry-run preview.";
    public const string DeleteHiddenAnnotationsToolId = "delete_hidden_annotations";
    public const string DeleteHiddenAnnotationsDescription = "Finds manually hidden view annotations and removes them with dry-run preview.";
    public const string CreateLinePatternToolId = "create_line_pattern";
    public const string CreateLinePatternDescription = "Creates or updates a Revit line pattern from dash, dot, and space segments.";
    public const string CreateLineStyleToolId = "create_line_style";
    public const string CreateLineStyleDescription = "Creates or updates a Revit line style with color, weight, and pattern.";
    public const string CreateTextStyleToolId = "create_text_style";
    public const string CreateTextStyleDescription = "Creates a text note type by duplicating an existing type and applying graphics.";
    public const string CreateDimensionsToolId = "create_dimensions";
    public const string CreateDimensionsDescription = "Creates a linear dimension between references from elements in a view.";
    public const string TagElementsToolId = "tag_elements";
    public const string TagElementsDescription = "Tags exact Revit elements in a view at requested head positions.";
    public const string ToggleGridBubblesToolId = "toggle_grid_bubbles";
    public const string ToggleGridBubblesDescription = "Shows, hides, or swaps grid bubbles at one or both ends in a view.";
    public const string SetDatumExtentsToolId = "set_datum_extents";
    public const string SetDatumExtentsDescription = "Switches grid datum ends between 2D and 3D extents in a view.";
    public const string AlignAnnotationsToolId = "align_annotations";
    public const string AlignAnnotationsDescription = "Aligns text notes, tags, or dimensions to the selection bounds in a view.";
    public const string AutoDimensionCurtainWallsToolId = "auto_dimension_curtain_walls";
    public const string AutoDimensionCurtainWallsDescription = "Creates dimensions across visible curtain wall grids and mullions.";
    public const string AutoDimensionGridsToolId = "auto_dimension_grids";
    public const string AutoDimensionGridsDescription = "Creates dimensions across orthogonal grids in a view.";
    public const string AutoDimensionHostLayersToolId = "auto_dimension_host_layers";
    public const string AutoDimensionHostLayersDescription = "Creates dimensions for visible host element bounding extents.";
    public const string AutoDimensionLevelsToolId = "auto_dimension_levels";
    public const string AutoDimensionLevelsDescription = "Creates a vertical dimension string for levels in an elevation view.";
    public const string AutoDimensionOpeningsToolId = "auto_dimension_openings";
    public const string AutoDimensionOpeningsDescription = "Creates plan dimensions for visible doors and windows.";
    public const string AutoDimensionOpeningsElevationToolId = "auto_dimension_openings_in_elevation";
    public const string AutoDimensionOpeningsElevationDescription = "Creates elevation dimensions for visible doors and windows.";
    public const string AutoDimensionRoomsToolId = "auto_dimension_rooms";
    public const string AutoDimensionRoomsDescription = "Creates dimensions across visible rooms using their bounding extents.";
    public const string CreateFilledRegionToolId = "create_filled_region";
    public const string CreateFilledRegionDescription = "Creates a filled or masking region from a closed loop in a view.";
    public const string CreateSpotDimensionsToolId = "create_spot_dimensions";
    public const string CreateSpotDimensionsDescription = "Creates a spot elevation or coordinate annotation on an element.";
    public const string FitRoomTagsToolId = "fit_room_tags";
    public const string FitRoomTagsDescription = "Moves room tags toward the center of their room in a plan view.";
    public const string ManageKeynotesToolId = "manage_keynotes";
    public const string ManageKeynotesDescription = "Lists keynote tags and reports tags with missing displayed text.";
    public const string ModifyDetailLinesToolId = "modify_detail_lines";
    public const string ModifyDetailLinesDescription = "Changes detail line geometry or line style.";
    public const string OverrideDimensionsByValueToolId = "override_dimensions_by_value";
    public const string OverrideDimensionsByValueDescription = "Overrides dimension graphics by measured value with dry-run support.";
    public const string SetDatumLeadersToolId = "set_datum_leaders";
    public const string SetDatumLeadersDescription = "Adds datum leaders where supported by the active view; removal is rejected when unavailable in the Revit API.";
    public const string TagElementsInViewToolId = "tag_elements_in_view";
    public const string TagElementsInViewDescription = "Tags every visible instance of selected categories in a view.";
    public const string FamilySessionToolId = "family_session";
    public const string FamilySessionDescription = "Opens or closes a family editing session (a family from the active project, or an .rfa file) and returns a familySessionId used by the other family_* tools. Operations: open_family_session, close_family_session.";
    public const string FamilyInspectToolId = "family_inspect";
    public const string FamilyInspectDescription = "Reads a family session: document info, forms with materials and painted faces, nested family tree, parameter or project dependencies, and the type/size table. Operations: get_family_document_info, get_family_geometry, get_nested_family_tree, analyze_family_dependencies, get_family_sizes.";
    public const string FamilySearchToolId = "family_search";
    public const string FamilySearchDescription = "Finds families in the active project and/or a library folder, and compares two families. Operations: search_families, compare_families.";
    public const string FamilyValidateToolId = "family_validate";
    public const string FamilyValidateDescription = "Runs read-only structural checks on a family session. Operations: audit_family, validate_family_types.";
    public const string FamilyParametersToolId = "family_parameters";
    public const string FamilyParametersDescription = "Edits the parameters of a family session in one batch (add, delete, rename, set_formula, set_value, set_instance); supports dryRun and an optional expectedFamilyRevision. Operation: manage_family_parameters.";
    public const string FamilyTypesToolId = "family_types";
    public const string FamilyTypesDescription = "Edits the types of a family session (create, duplicate, rename, delete, set_values, import_rows) and its size tables (list, export, import, delete); supports dryRun and an optional expectedFamilyRevision. Operations: manage_family_types, manage_size_tables.";
    public const string FamilyLibraryToolId = "family_library";
    public const string FamilyLibraryDescription = "Loads families into the active project from a session or .rfa file, removes families (by id or unused), renames families and types, and exports families to .rfa files. Changes the project, so it needs the write guard; use dryRun first. Operations: load_families, remove_families, rename_families, export_families.";
    public const string FamilyGeometryToolId = "family_geometry";
    public const string FamilyGeometryDescription = "Edits geometry inside a family session: add (extrusion, blend, revolve, sweep, swept blend), edit and delete forms, combine or separate forms (preserving painted surface materials), paint or clear face materials, reference planes, text/detail-line annotations, family materials (list, create, import from the project or another family, rename, delete), and parametric constraints (labelled dimensions between reference planes, locked alignments, binding form properties to family parameters). Changes the family document only; use dryRun first and expectedFamilyRevision to detect stale sessions. Operations: manage_family_forms, merge_family_forms, paint_family_faces, manage_reference_planes_and_dimensions, manage_family_annotations, constrain_family_geometry, manage_family_materials.";
    public const string FamilyBuildToolId = "family_build";
    public const string FamilyBuildDescription = "Builds families inside family sessions: creates a new family from a .rft template, loads/places/deletes nested families, and copies forms (plus parameters, types and nested families) of several family sessions into one target session, and applies the same tool steps to many families (batch_process_families, up to 50). Never changes the project; use dryRun first. Operations: create_family, manage_nested_families, consolidate_families, batch_process_families.";
    public const string FamilyPlaceToolId = "family_place";
    public const string FamilyPlaceDescription = "Places instances of a loaded family type at given coordinates and replaces the type of existing instances with another type of the same category. Changes the project, so it needs the write guard; use dryRun first. Operations: place_family_instances, replace_families.";
}

public sealed class BridgeRequest
{
    public int ProtocolVersion { get; set; } = McpProtocol.Version;
    public string RequestId { get; set; } = Guid.NewGuid().ToString("N");
    public string SessionToken { get; set; } = string.Empty;
    public string ClientName { get; set; } = string.Empty;
    public string ToolId { get; set; } = string.Empty;
    public string ArgumentsJson { get; set; } = "{}";
    public McpExecutionOptions Execution { get; set; } = new McpExecutionOptions();
}

public sealed class McpExecutionOptions
{
    public string OperationId { get; set; } = Guid.NewGuid().ToString("N");
    public bool PlanOnly { get; set; }
    public bool DryRun { get; set; }
    public string ApprovalToken { get; set; } = string.Empty;
    public string ExpectedDocumentId { get; set; } = string.Empty;
    public long? ExpectedRevision { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;
}

public sealed class McpExecutionPlan
{
    public string OperationId { get; set; } = string.Empty;
    public string Tool { get; set; } = string.Empty;
    public string Risk { get; set; } = string.Empty;
    public bool ModifiesModel { get; set; }
    public bool RequiresTransaction { get; set; }
    public bool RequiresApproval { get; set; }
    public bool SupportsDryRun { get; set; }
    /// <summary>The tool may legitimately leave the model unchanged (a script that only reads); no document change is not a failure.</summary>
    public bool ChangeOptional { get; set; }
}

public sealed class McpExecutionResult
{
    public string OperationId { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public bool DryRun { get; set; }
    public bool RolledBack { get; set; }
    public long DurationMilliseconds { get; set; }
    public McpExecutionPlan? Plan { get; set; }
    public string ApprovalId { get; set; } = string.Empty;
    public OperationValidationResult? Validation { get; set; }
    public string DocumentId { get; set; } = string.Empty;
    public long BeforeRevision { get; set; }
    public long AfterRevision { get; set; }
    public bool Replayed { get; set; }
    /// <summary>Elements the operation added, modified or deleted; null for operations that do not change the model.</summary>
    public McpChangeSet? Changes { get; set; }
}

/// <summary>Element IDs touched by one operation. Each list is capped; the counts are exact.</summary>
public sealed class McpChangeSet
{
    public const int MaxIdsPerList = 100;
    public int AddedCount { get; set; }
    public int ModifiedCount { get; set; }
    public int DeletedCount { get; set; }
    public List<long> AddedIds { get; set; } = new List<long>();
    public List<long> ModifiedIds { get; set; } = new List<long>();
    public List<long> DeletedIds { get; set; } = new List<long>();
}

public sealed class McpOperationRecord
{
    public int SchemaVersion { get; set; } = 1;
    public string OperationId { get; set; } = string.Empty;
    public string IdempotencyKey { get; set; } = string.Empty;
    public string RequestFingerprint { get; set; } = string.Empty;
    public string ToolId { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public int HostProcessId { get; set; }
    public DateTime CreatedUtc { get; set; }
    public DateTime UpdatedUtc { get; set; }
    public BridgeResponse? Response { get; set; }
}

public sealed class BridgeError
{
    public string Code { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
}

public sealed class BridgeResponse
{
    public bool Success { get; set; }
    public string Tool { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public object Data { get; set; } = new Dictionary<string, object>();
    public List<string> Warnings { get; set; } = new List<string>();
    public List<BridgeError> Errors { get; set; } = new List<BridgeError>();
    public McpExecutionResult? Execution { get; set; }

    public static BridgeResponse Failure(string tool, string code, string message)
    {
        return new BridgeResponse
        {
            Success = false,
            Tool = tool,
            Summary = message,
            Errors = new List<BridgeError> { new BridgeError { Code = code, Message = message } }
        };
    }
}

public sealed class BridgeSessionInfo
{
    public int ProtocolVersion { get; set; } = McpProtocol.Version;
    /// <summary>Ürün kimliği; Modularis Desktop oturum kataloğu bunu okur.</summary>
    public string Product { get; set; } = "revit";
    public int ProcessId { get; set; }
    public string PipeName { get; set; } = string.Empty;
    public string SessionToken { get; set; } = string.Empty;
    public string RevitVersion { get; set; } = string.Empty;
    public string ServerPath { get; set; } = string.Empty;
    public DateTime StartedUtc { get; set; }
}
