# MCP Connect

MCP Connect exposes the Revit Core toolset to local MCP clients through a PID-scoped named-pipe bridge. The MCP server is a separate `net8.0` process and never references the Autodesk Revit API directly.

## Runtime Architecture

```text
MCP client (Claude, Codex CLI, Cursor, ...)
        |
        | STDIO
        v
Modularis.MCP.Server.exe
        |
        | named pipe + session token
        v
RevitAddIn.dll -> Modularis.MCP.Revit.dll -> ExternalEvent -> McpToolRegistry -> Revit API
```

The source projects have separate responsibilities:

- `RevitAddIn`: product startup, ribbon UI, MCP Connect window, and license boundary.
- `Modularis.MCP.Revit`: Revit bridge, context, execution engine, tool registry, and tool implementations.
- `Modularis.MCP.Server`: MCP SDK, STDIO transport, tool wrappers, and bridge client.
- `Modularis.MCP.Contracts`: shared request, response, session, and tool ID contracts.

The registry is the runtime source of truth for available Revit tools:
`Modularis.MCP.Revit/Tools/McpToolRegistry.cs`. The MCP SDK wrapper surface is in
`Modularis.MCP.Server/Tools/RevitTools.cs`, and shared IDs/descriptions are in
`Modularis.MCP.Contracts/McpProtocol.cs`.

## Deployment Layout

The Core publish output contains the server under the add-in directory:

```text
RevitAddIn/
|-- RevitAddIn.dll
|-- Modularis.MCP.Contracts.dll
|-- RevitAddIn.addin
`-- MCP/
    |-- Modularis.MCP.Server.exe
    |-- Modularis.MCP.Server.dll
    |-- Modularis.MCP.Server.deps.json
    |-- Modularis.MCP.Server.runtimeconfig.json
    |-- Modularis.MCP.Contracts.dll
    `-- server dependencies
```

`RevitAddIn.csproj` builds the server and copies its complete output to `MCP/`.
The installer must include this directory recursively. The add-in resolves the
server from `MCP/Modularis.MCP.Server.exe` next to the loaded add-in assembly.

## Registered Tool Packs

### Connection

- `get_revit_status`
- `get_project_info`
- `get_session_info`
- `list_revit_sessions`

### Annotation

- `get_annotations`
- `get_tags`
- `get_text_notes`
- `get_dimension_types`
- `get_spot_dimensions`
- `find_untagged_elements`
- `check_annotation_clashes`
- `align_annotations`
- `auto_dimension_curtain_walls`
- `auto_dimension_grids`
- `auto_dimension_host_layers`
- `auto_dimension_levels`
- `auto_dimension_openings`
- `auto_dimension_openings_in_elevation`
- `auto_dimension_rooms`
- `create_dimensions`
- `create_detail_lines`
- `create_filled_region`
- `create_line_pattern`
- `create_line_style`
- `create_spot_dimensions`
- `create_text_note`
- `create_text_style`
- `delete_hidden_annotations`
- `find_replace_text`
- `fit_room_tags`
- `manage_keynotes`
- `modify_detail_lines`
- `override_dimensions_by_value`
- `remove_annotations_in_view`
- `remove_empty_tags`
- `set_datum_extents`
- `set_datum_leaders`
- `tag_elements`
- `tag_elements_in_view`
- `toggle_grid_bubbles`
- `update_text_notes`

### Data

- `get_parameter_definitions`
- `set_parameter`
- `batch_set_parameters`
- `get_model_statistics`
- `get_model_categories`
- `search_elements`
- `get_element_count`

### Coordination

- `get_linked_models`
- `get_interference_candidates`
- `check_model_interferences`
- `get_elements_by_proximity`

### Family Editor

- `get_all_families`
- `get_family_details`
- `get_family_types`
- `get_family_instances`
- `get_used_families_by_category`
- `get_element_types`

### Views & Sheets

- `get_views`
- `get_sheets`
- `get_schedules`
- `get_viewports`
- `open_view`
- `isolate_elements`
- `reset_view_isolation`
- `hide_elements`
- `unhide_elements`
- `set_view_state`
- `set_section_box`
- `create_3d_view`
- `duplicate_view`
- `override_graphics`
- `capture_view`
- `get_view_state`
- `get_element_quantities`

### Worksharing

- `get_worksets`
- `get_worksharing_information`

### Selection

- `get_selected_elements`
- `select_elements`
- `show_elements`
- `clear_selection`

### Model Inspection

- `get_project_context`
- `get_active_view`
- `get_levels`
- `get_element_properties`
- `query_elements`
- `get_elements_in_view`
- `get_bounding_boxes`
- `get_element_locations`
- `get_element_classes`
- `get_children_for_elements`
- `get_host_elements`
- `get_material_layers`
- `get_boundary_lines`
- `get_worksharing_information`
- `get_view_filters`
- `get_rooms`
- `get_spaces`

### Warnings

- `get_warnings`

## Project Context Resource

Clients can read `modularis://revit/project-context` to obtain the same live,
versioned snapshot exposed by `get_project_context`. The snapshot includes:

- capture time, context version, Revit process and document freshness metadata;
- project identity and active view;
- bounded selection details with truncation metadata;
- levels, linked models and worksharing state;
- warning count and bounded category/model statistics.

`selectionLimit`, `categoryLimit`, and `includeModelSummary` keep tool responses
bounded. The resource uses the safe defaults. Values are captured from the live
Revit API thread and are not a cached document copy.

Additional context resources:

- `modularis://revit/model/selection` returns the current Revit selection.
- `modularis://revit/model/elements/{elementId}` returns one element context bundle.
- `modularis://revit/standards-context` returns bounded project standards and usage data.
- `modularis://knowledge/catalog` lists company and project knowledge metadata.
- `modularis://knowledge/sources/{sourceId}` returns one bounded knowledge source.
- `modularis://memory/projects/{projectKey}` returns proposed and reviewed project memory.

Knowledge sources are read from `%AppData%\\Modularis\\MCP\\knowledge`. See
`docs/mcp/KNOWLEDGE-SOURCES.md` for metadata, scope, priority, and safety rules.

`propose_project_memory` is a gateway-local tool. It creates append-only
`proposed` records only; MCP clients cannot mark project memory as accepted.

## Safety and Transactions

- Every request is authenticated with the session token written to `%AppData%\\Modularis\\MCP\\sessions`.
- Revit API calls run through `ExternalEvent` on Revit's API thread.
- Every registered tool is executed through the shared execution engine and returns operation status, duration, risk, and plan metadata.
- Model-changing tools declare `RequiresTransaction`. Their tool-owned transactions run inside one `TransactionGroup`; a failed response or exception rolls the complete group back.
- `planOnly` returns the execution plan without invoking the tool. Tools with native preview support accept `dryRun`; unsupported dry-runs return a safe plan instead of changing the model.
- Approval-required tools fail closed. Approval is represented by a short-lived, single-use token bound to the Revit session, tool, and exact arguments; a client-supplied boolean is never trusted.
- Destructive tools are blocked by the registry until an explicit product policy enables them.

Transaction rollback covers changes made to the active Revit document. UI actions,
network calls, and files written outside Revit must be handled explicitly by the
tool because Revit cannot roll those side effects back.

## Client Configuration

MCP Connect writes a client-specific entry using the deployed server path and the
current Revit PID. If Revit restarts, configure the client again so the server
targets the new Revit session. When the server is launched with `--revit-pid`, it
stops automatically after the owning Revit process exits.

## Verification

Build the server and contracts with:

```text
dotnet build Modularis.MCP.Server/Modularis.MCP.Server.csproj -c Debug.R26 --no-restore
```

For an end-to-end check, start Revit with MCP Connect enabled, configure a local
MCP client, and verify that the client lists the registered tool IDs above.
