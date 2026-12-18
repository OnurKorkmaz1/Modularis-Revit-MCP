# Family Editor

Family, type and family-editor workflows.

## Family package (in progress)

Public tools use an `operation` field over internal operations. Family work happens inside a
**family session** (`family_session`): a family from the active project (EditFamily) or an `.rfa` file,
opened in the background. Every other `family_*` tool takes the returned `familySessionId`.

| Phase | Public tool | Operations | Risk |
|---|---|---|---|
| 1 | `family_session` | `open_family_session`, `close_family_session` | UIAction |
| 1 | `family_inspect` | `get_family_document_info`, `get_family_geometry`, `get_nested_family_tree`, `analyze_family_dependencies`, `get_family_sizes` | ReadOnly |
| 1 | `family_search` | `search_families`, `compare_families` | ReadOnly |
| 1 | `family_validate` | `audit_family`, `validate_family_types` | ReadOnly |

| 2 | `family_parameters` | `manage_family_parameters` (add, delete, rename, set_formula, set_value, set_instance) | FamilyModify (own `familyRevision`, dryRun) |
| 2 | `family_types` | `manage_family_types` (create, duplicate, rename, delete, set_values, import_rows), `manage_size_tables` (list, export, import, delete) | FamilyModify (own `familyRevision`, dryRun) |
| 2 | `family_library` | `load_families`, `remove_families`, `rename_families`, `export_families` | ModelModify (project guard, dryRun) |
| 2 | `family_place` | `place_family_instances`, `replace_families` | ModelModify (project guard, dryRun) |
| 3 | `family_geometry` | `manage_family_forms`, `merge_family_forms`, `paint_family_faces`, `manage_reference_planes_and_dimensions`, `manage_family_annotations` | FamilyModify (family session only, dryRun) |
| 4 | `family_build` | `create_family`, `manage_nested_families`, `consolidate_families` | FamilyModify (family sessions only, dryRun) |

Phase 1 skills: `family_qa_audit`, `intelligent_family_selection` (both read-only, tied to the Knowledge catalog).

Notes
- Type values are read with `FamilyType.As*(parameter)`; `FamilyManager.CurrentType` is never set in read-only operations (unreliable in some Revit 2025 builds).
- Findings are facts. Judging them against company standards needs an approved Knowledge source (done by the skills).
- Phase 2 skills: `standardize_family_parameters`, `family_type_generator`, `replace_nonstandard_families`, `smart_family_placement`. All of them need an approved Knowledge source before judging anything nonstandard, and ask separately before the project changes.
- Phase 3: `merge_family_forms` captures painted-face triangles before `CombineElements` and re-applies paint afterwards (2 mm tolerance); the result reports painted area per material before/after, so unmatched faces are visible. Skills: `merge_family_parts`, `titleblock_standardize`. `batch_process_families` and the `family_library_batch` skill are not implemented yet.
- Phase 4: `consolidate_families` copies forms between sessions (parameters, types and nested families are not copied). Skills: `consolidate_elements_to_family`, `parametric_family_builder`.
- Phase 5 (gap closing): `family_geometry` adds blend/revolve/sweep/swept_blend forms and `constrain_family_geometry` (labelled dimensions, locked alignments, form-property to parameter binding); `family_build` consolidation also copies parameters (with formulas), types and nested instances; `batch_process_families` (in `family_build`, not `family_library`, because it opens .rfa files and must not run inside the project write transaction) applies steps to up to 50 families with `then=none|save`. Skill: `family_library_batch`.
- Materials: `family_geometry manage_family_materials` lists, creates (shading color/transparency only, no texture asset), imports (copies with assets from the active project or another family session), renames and deletes family materials. Form assignment and face painting only accept materials already in the family.
- In-family edits (`family_parameters`, `family_types`) change only the background family document; they use the session's `familyRevision` instead of the project guard. The change reaches the project only through `family_library load_families`, which runs under the project guard.
- Changing a type's values or deleting/renaming a type goes through `FamilyManager.CurrentType`, which can fail in some Revit 2025 builds; the tools report that and roll back.
- Phases 3-4 add geometry, batch processing, family creation and consolidation.
