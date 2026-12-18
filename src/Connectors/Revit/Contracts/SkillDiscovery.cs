using System;
using System.Collections.Generic;
using System.Linq;

namespace Modularis.Revit.Mcp.Contracts;

public sealed class McpSkillStep
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Instruction { get; set; } = string.Empty;
    public string ToolId { get; set; } = string.Empty;
    public string[] DependsOn { get; set; } = Array.Empty<string>();
    public string SuccessCondition { get; set; } = string.Empty;
}

public sealed class McpSkillDefinition
{
    public string Id { get; set; } = string.Empty;
    public string Version { get; set; } = "1.0.0";
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string WhenToUse { get; set; } = string.Empty;
    public string WhenNotToUse { get; set; } = string.Empty;
    public string UserIntentExample { get; set; } = string.Empty;
    public string Instructions { get; set; } = string.Empty;
    public string Kind { get; set; } = "Instruction";
    public string Status { get; set; } = "Ready";
    public string ExecutionMode { get; set; } = "ModelOrchestrated";
    public string[] Domains { get; set; } = Array.Empty<string>();
    public string[] InputKeys { get; set; } = Array.Empty<string>();
    public string[] RequiredTools { get; set; } = Array.Empty<string>();
    public string[] RequiredResources { get; set; } = Array.Empty<string>();
    public string[] RequiredSkills { get; set; } = Array.Empty<string>();
    public string[] Preconditions { get; set; } = Array.Empty<string>();
    public string[] InputRequirements { get; set; } = Array.Empty<string>();
    public string[] SafetyRules { get; set; } = Array.Empty<string>();
    public McpSkillStep[] Steps { get; set; } = Array.Empty<McpSkillStep>();
    public string[] Postconditions { get; set; } = Array.Empty<string>();
    public string[] ValidationCriteria { get; set; } = Array.Empty<string>();
    public string[] FailureHandling { get; set; } = Array.Empty<string>();
    public string[] Keywords { get; set; } = Array.Empty<string>();
}

public sealed class McpSkillSearchRequest
{
    public string Query { get; set; } = string.Empty;
    public string Domain { get; set; } = string.Empty;
    public string Kind { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public int Limit { get; set; } = 10;
}

public static class McpSkillRegistry
{
    public static IReadOnlyList<McpSkillDefinition> All { get; } = Build();

    public static McpSkillDefinition? Describe(string skillId) =>
        All.FirstOrDefault(skill => skill.Id.Equals(skillId?.Trim(), StringComparison.OrdinalIgnoreCase));

    public static IReadOnlyList<McpSkillDefinition> Search(McpSkillSearchRequest? request)
    {
        request ??= new McpSkillSearchRequest();
        var terms = Tokenize(request.Query);
        var limit = Math.Max(1, Math.Min(request.Limit, 50));
        return All
            .Where(skill => string.IsNullOrWhiteSpace(request.Domain) || skill.Domains.Any(domain => domain.Equals(request.Domain.Trim(), StringComparison.OrdinalIgnoreCase)))
            .Where(skill => string.IsNullOrWhiteSpace(request.Kind) || skill.Kind.Equals(request.Kind.Trim(), StringComparison.OrdinalIgnoreCase))
            .Where(skill => string.IsNullOrWhiteSpace(request.Status) || skill.Status.Equals(request.Status.Trim(), StringComparison.OrdinalIgnoreCase))
            .Select(skill => new { Skill = skill, Score = Score(skill, terms) })
            .Where(item => terms.Length == 0 || item.Score > 0)
            .OrderByDescending(item => item.Score)
            .ThenBy(item => item.Skill.Id, StringComparer.OrdinalIgnoreCase)
            .Take(limit)
            .Select(item => item.Skill)
            .ToArray();
    }

    public static IReadOnlyList<string> Validate(McpSkillDefinition skill)
    {
        var issues = new List<string>();
        if (string.IsNullOrWhiteSpace(skill.Id)) issues.Add("Skill ID is required.");
        if (string.IsNullOrWhiteSpace(skill.Version)) issues.Add($"Skill '{skill.Id}' requires a version.");
        if (skill.Status.Equals("Ready", StringComparison.OrdinalIgnoreCase) && skill.Steps.Length == 0)
            issues.Add($"Ready skill '{skill.Id}' requires at least one step.");
        foreach (var toolId in skill.RequiredTools.Where(toolId => McpToolCapabilityCatalog.Describe(toolId) == null))
            issues.Add($"Skill '{skill.Id}' references unknown tool '{toolId}'.");
        foreach (var dependency in skill.RequiredSkills.Where(dependency => !All.Any(candidate => candidate.Id.Equals(dependency, StringComparison.OrdinalIgnoreCase))))
            issues.Add($"Skill '{skill.Id}' references unknown skill '{dependency}'.");
        foreach (var step in skill.Steps.Where(step => step.ToolId.Length > 0 && !skill.RequiredTools.Contains(step.ToolId, StringComparer.OrdinalIgnoreCase)))
            issues.Add($"Step '{step.Id}' uses undeclared tool '{step.ToolId}'.");
        var stepIds = new HashSet<string>(skill.Steps.Select(step => step.Id), StringComparer.OrdinalIgnoreCase);
        if (stepIds.Count != skill.Steps.Length) issues.Add($"Skill '{skill.Id}' contains duplicate step IDs.");
        foreach (var step in skill.Steps)
        {
            foreach (var dependency in step.DependsOn.Where(dependency => !stepIds.Contains(dependency)))
                issues.Add($"Step '{step.Id}' references unknown prerequisite step '{dependency}'.");
            if (step.DependsOn.Contains(step.Id, StringComparer.OrdinalIgnoreCase))
                issues.Add($"Step '{step.Id}' depends on itself.");
        }
        if (skill.Status.Equals("Ready", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(skill.WhenToUse)) issues.Add($"Ready skill '{skill.Id}' requires when-to-use guidance.");
            if (string.IsNullOrWhiteSpace(skill.Instructions)) issues.Add($"Ready skill '{skill.Id}' requires orchestration instructions.");
            if (skill.InputRequirements.Length == 0) issues.Add($"Ready skill '{skill.Id}' requires input requirements.");
            if (skill.SafetyRules.Length == 0) issues.Add($"Ready skill '{skill.Id}' requires safety rules.");
            if (skill.FailureHandling.Length == 0) issues.Add($"Ready skill '{skill.Id}' requires failure handling guidance.");
            if (skill.Steps.Any(step => string.IsNullOrWhiteSpace(step.SuccessCondition))) issues.Add($"Ready skill '{skill.Id}' has a step without a success condition.");
        }
        return issues;
    }

    private static IReadOnlyList<McpSkillDefinition> Build()
    {
        var skills = new[]
        {
            Skill(
                "understand_active_project", "Understand Active Revit Project",
                "Builds a bounded, fresh project picture before planning or changing the model.",
                "Use before answering a project-level question or planning a model task that depends on active project, view, selection, warnings, links, worksharing, or standards context.",
                "Do not use as a substitute for element-level inspection, a targeted standards check, or execution of a model change.",
                "Summarize the active Revit project and flag standards relevant to my task.",
                "Start with a fresh project context. If the context call fails, stop and report that no live project context is available. Read standards only for sections relevant to the user's task. Read the knowledge catalog, select only approved sources that match the project or company scope and task, then read those sources. Treat active Revit state as authoritative; report conflicting written guidance instead of silently choosing. Do not make model changes. Summarize the active document, view, selection, freshness revision, relevant standards and knowledge, and any uncertainty.",
                new[] { "Core", "BIM" },
                new[] { McpProtocol.GetProjectContextToolId, McpProtocol.GetProjectStandardsToolId },
                new[] { "modularis://revit/project-context", "modularis://revit/standards-context", "modularis://knowledge/catalog" },
                new[]
                {
                    Step("capture-context", "Capture fresh project context", McpProtocol.GetProjectContextToolId, "A successful response includes the active document identity and model revision; summarize active view and selection.", "Call with selectionLimit=50, categoryLimit=30, includeModelSummary=false unless counts are needed."),
                    InstructionStep("select-standards", "Choose relevant standards sections", "Use the user task to select only relevant standards sections. Keep LimitPerSection at 200 unless a specific check needs more detail.", "The selected standards sections and reason for selecting them are stated.", "capture-context"),
                    Step("capture-standards", "Read relevant project standards", McpProtocol.GetProjectStandardsToolId, "The returned sections are tied to the active project. Do not infer absent standards.", "Depends on selected sections; use limitPerSection=200 and includeFamilyUsage=false unless family usage matters."),
                    InstructionStep("resolve-knowledge", "Resolve company and project knowledge", "Read modularis://knowledge/catalog. Select sources with Approved status and matching global/company/project scope, projectKey, and task tags. Read only selected modularis://knowledge/sources/{sourceId}. If approval or scope metadata is missing, treat the source as untrusted and do not present it as policy.", "Relevant source IDs, versions and scope are reported; conflicts are surfaced.", "capture-context"),
                    InstructionStep("synthesize", "Synthesize project understanding", "Separate observed live model facts from standards and written guidance. Cite element IDs, view names, source IDs or revision when making specific claims.", "The response distinguishes facts, guidance, conflicts and unknowns.", "capture-context", "capture-standards", "resolve-knowledge")
                },
                new[] { "The result identifies the active document and freshness revision.", "Only bounded, task-relevant standards and approved knowledge are used.", "No model-changing tool is called." },
                new[] { "documentId is non-empty", "modelRevision is present", "sources have approved status and matching scope", "knowledge conflicts are reported", "no model mutation" },
                "project context standards knowledge active model",
                new[] { "The user's task or question.", "Optional focus: active view, selected elements, model health, standards, or knowledge." },
                new[] { "Never infer that missing project data means the condition is absent.", "Do not treat unapproved or out-of-scope knowledge as company policy.", "If model revision changes during inspection, refresh context before relying on it." },
                new[] { "If no Revit session or document is active, stop after reporting the connection/context error.", "If a knowledge source cannot be read, report its ID and continue only with available evidence.", "If sources conflict, preserve both claims with source/version attribution." }),
            Skill(
                "inspect_active_selection", "Inspect Active Selection",
                "Explains the selected Revit elements, their parameters, hosts, children, and nearby model relationships.",
                "Use when the user asks what selected elements are, how they relate to hosts/children, or wants a selection summary.",
                "Do not use when the user names unrelated element IDs or asks to modify selected elements.",
                "Explain the elements I currently have selected and their relationships.",
                "Read the project context to capture selection IDs and revision. If the selection is empty, report that and stop. Call get_element_context once per selected element using its elementId. Group the results into a concise summary; identify missing/deleted elements and distinguish direct relationships from nearby elements. This skill is read-only.",
                new[] { "Core", "BIM" },
                new[] { McpProtocol.GetProjectContextToolId, McpProtocol.GetElementContextToolId },
                new[] { "modularis://revit/model/selection" },
                new[]
                {
                    Step("capture-context", "Capture selection context", McpProtocol.GetProjectContextToolId, "Selection IDs and a fresh revision are returned.", "Call with selectionLimit=50, categoryLimit=10, includeModelSummary=false."),
                    Step("inspect-elements", "Inspect selected elements", McpProtocol.GetElementContextToolId, "Element bundles are returned or missing elements are explicitly reported.", "Call once per selected element: { elementId: <selected ID> }.", "capture-context")
                },
                new[] { "Every requested selected element is accounted for.", "Relationships are reported without changing the model." },
                new[] { "no model mutation", "element IDs are traceable to the active document" },
                "selection inspect element relationship host child parameter",
                new[] { "Optional focus for the explanation." },
                new[] { "Do not claim a relationship unless it appears in the element context result.", "Do not modify the model." },
                new[] { "If the selection is empty, do not guess intended elements.", "If one element lookup fails, identify it and continue with other selected IDs." }),
            Skill(
                "safe_parameter_update", "Safely Update Revit Parameters",
                "Plans, guards, executes, validates, and audits a bounded parameter change.",
                "Use only when the user explicitly requests changing a parameter on identified elements or a clearly bounded target set.",
                "Do not use for broad unspecified edits, read-only questions, or when target elements, parameter, or value are ambiguous.",
                "Set Mark to 'Issued' on elements 1001 and 1002.",
                "Resolve the target IDs, parameter name, value and scope. Capture fresh project context and inspect every target and current value. Present a concise change plan and ask the user to confirm before any write. After confirmation, call set_parameter with the documented execution guard values from fresh context and a new idempotency key. Never invent or omit guard values. If dry-run is available for the exact tool, run it first. After execution, inspect every target again and compare actual with requested values. Report operationId, verified results, failures and any partial outcome. If operation outcome is Unknown, do not retry; inspect the model and ask how to proceed.",
                new[] { "Core", "BIM" },
                new[] { McpProtocol.GetProjectContextToolId, McpProtocol.GetElementContextToolId, McpProtocol.SetParameterToolId },
                new[] { "modularis://revit/project-context" },
                new[]
                {
                    Step("capture-context", "Capture fresh context", McpProtocol.GetProjectContextToolId, "documentId and modelRevision are returned.", "Call with selectionLimit=10, categoryLimit=10, includeModelSummary=false."),
                    Step("inspect-targets", "Inspect target elements", McpProtocol.GetElementContextToolId, "Every target ID and current parameter value is confirmed.", "Call once per target: { elementId: <target ID> }.", "capture-context"),
                    InstructionStep("plan-change", "Plan and confirm change", "Show target IDs, parameter name, current values, requested value, and expected result. Wait for explicit user confirmation before mutation.", "The user has explicitly confirmed this exact bounded change.", "inspect-targets"),
                    InstructionStep("apply-change", "Apply guarded parameter change", "Call set_parameter with elementId, parameterName, value, dryRun=false, and execution.expectedDocumentId and expectedRevision from the latest get_project_context plus a fresh unique idempotencyKey. Use operationId if provided by the client contract. Do not fabricate approval tokens; follow the tool response if approval is required.", "The operation returns a known terminal response; on timeout or Unknown, do not retry.", "plan-change"),
                    InstructionStep("verify-change", "Verify resulting values", "Call get_element_context for each target again and compare the named parameter to the requested value. If the context revision changed, capture fresh context before concluding.", "Expected and actual values match for every target or each mismatch is reported.", "apply-change")
                },
                new[] { "The operation has a known terminal state.", "Every target matches the requested value or has a structured finding.", "The operation is auditable by operationId." },
                new[] { "fresh document/revision guard", "explicit user confirmation", "idempotency key present", "expected-versus-actual parameter comparison", "no unreported partial success" },
                "safe parameter update change validation audit idempotency",
                new[] { "Element IDs or an unambiguous target query.", "Parameter name.", "Requested value.", "Optional scope/filter." },
                new[] { "Never write before explicit confirmation of the exact target/value plan.", "Use documentId and revision from the latest context.", "Never retry an Unknown operation automatically.", "Do not claim success until every target is re-read." },
                new[] { "If any required input is ambiguous, ask before planning execution.", "If a target or parameter is missing/read-only/type-incompatible, report it and do not silently broaden or substitute.", "If execution is partial, verify all targets and report per-element outcomes." }),
            Skill(
                "model_health_check", "Model Health Check",
                "Produces a read-only health summary from Revit warnings, model statistics, links, and worksharing state.",
                "Use when the user asks for a general Revit model health, cleanup review, project risk snapshot, or pre-delivery audit.",
                "Do not use as a standards compliance audit, geometry clash analysis, or automatic cleanup. This skill reports evidence and does not repair the model.",
                "Run a read-only health check on the active Revit model and summarize the main risks.",
                "Capture the active project context first. Then collect Revit warnings, model statistics, linked model status, and worksets using the declared read-only tools. Do not call any modifying tool. Summarize observed counts and records, group warning descriptions where evidence permits, identify unavailable or truncated results, and do not label a model healthy solely because one category has zero findings. Treat this as a screening report, not a complete BIM compliance verdict.",
                new[] { "Core", "BIM", "QA" },
                new[] { McpProtocol.GetProjectContextToolId, McpProtocol.GetWarningsToolId, McpProtocol.GetModelStatisticsToolId, McpProtocol.GetLinkedModelsToolId, McpProtocol.GetWorksetsToolId },
                new[] { "modularis://revit/project-context" },
                new[]
                {
                    Step("capture-context", "Capture active project context", McpProtocol.GetProjectContextToolId, "Active document identity, revision, and project context are returned.", "Call with selectionLimit=0, categoryLimit=10, includeModelSummary=false."),
                    Step("collect-warnings", "Collect Revit warnings", McpProtocol.GetWarningsToolId, "Warnings and their related element IDs are returned or an explicit tool error is reported.", "No arguments; call after context."),
                    Step("collect-statistics", "Collect model statistics", McpProtocol.GetModelStatisticsToolId, "Element, category, view, family, sheet, and warning counts are returned.", "No arguments; do not infer quality from counts alone."),
                    Step("collect-links", "Check linked model availability", McpProtocol.GetLinkedModelsToolId, "Each link's availability/status is reported by the tool response.", "No arguments."),
                    Step("collect-worksets", "Check worksharing state", McpProtocol.GetWorksetsToolId, "Worksets and open/edit status are returned, or non-workshared/unavailable state is explicit.", "No arguments."),
                    InstructionStep("synthesize-findings", "Synthesize health findings", "Report source and capture revision. Separate observed facts from interpretation. Prioritize unresolved warnings, unavailable links, and workset states that the tool actually returns. Mention missing evidence and that this check does not inspect every standard or geometry condition.", "Every finding is traceable to a tool result; unavailable evidence is not presented as a pass.", "capture-context", "collect-warnings", "collect-statistics", "collect-links", "collect-worksets")
                },
                new[] { "A read-only report is returned with project identity/revision and evidence-based findings.", "No model changes are made.", "Unobserved conditions are identified as not checked." },
                new[] { "Project context captured", "all four health data sources attempted", "no modifying tools called", "findings traceable to tool outputs", "limitations and unavailable results disclosed" },
                "model health check warnings statistics links worksets audit cleanup QA",
                new[] { "Optional audit emphasis such as warnings, links, worksets, or overall screening." },
                new[] { "Never delete, repair, synchronize, or modify model data in this skill.", "Do not claim full model compliance or healthy status from this limited screening.", "Preserve the context revision used for the report." },
                new[] { "If the project context call fails, stop and report no active project context.", "If any evidence tool fails, report that source as unavailable and continue only with remaining evidence.", "If results are truncated or status is ambiguous, label the finding inconclusive." }),
            Skill(
                "parameter_completeness_check", "Parameter Completeness Check",
                "Finds elements in requested categories with missing required parameter values and, when supplied, values outside an explicit approved rule set.",
                "Use for delivery checks that ask whether required parameters such as Mark, FireRating, or classification codes are populated for specified categories or scope.",
                "Do not infer company approved values. Without an explicit rule or approved knowledge source, report missing values only and label value-standard checks as not evaluated.",
                "Check that doors and walls have Mark and FireRating values, and report missing values.",
                "Confirm categories, required parameter names, optional scope filters, and any allowed-value rules. Resolve targets with query_elements using bounded limits and all available matching filters. For the returned element IDs, inspect parameter definitions and values with get_parameter_definitions. Merge results by element ID and parameter; report missing, populated, and non-evaluated standard conformity separately. If results are truncated, disclose that the check is incomplete. This skill is read-only and never repairs values.",
                new[] { "BIM", "QA", "Data" },
                new[] { McpProtocol.QueryElementsToolId, McpProtocol.GetParameterDefinitionsToolId },
                new[] { "modularis://knowledge/catalog" },
                new[]
                {
                    InstructionStep("resolve-rules", "Resolve required parameter rules", "Use user-specified required parameters and allowed values. If relying on Knowledge, inspect the catalog and source scope/version; only apply an approved rule source. If none is present, do not invent requirements.", "Required parameters and any allowed value rules are explicitly sourced."),
                    InstructionStep("find-targets", "Find category targets", "Call query_elements for each requested category and supplied level/family/type filters with a bounded limit. Retain returned IDs and truncation metadata.", "Target set and query scope are known; truncation is reported.", "resolve-rules"),
                    Step("inspect-parameters", "Inspect required parameters", McpProtocol.GetParameterDefinitionsToolId, "Parameter values are returned for requested target IDs or absent elements are explicit.", "Call with elementIds equal to target IDs in bounded batches; required parameter names are from the resolved rules.", "find-targets"),
                    InstructionStep("classify-results", "Classify completeness", "For every target and required parameter, classify missing/blank, populated, allowed, disallowed, or not evaluable. Do not equate missing from response with blank in model.", "Every target/parameter pair is accounted for or marked not evaluated.", "inspect-parameters"),
                    InstructionStep("report-findings", "Report findings", "Group by category and parameter, include element IDs and observed values where useful, cite rule source/version for disallowed values, and state coverage/truncation.", "The report separates missing values from standards violations and gives checked/unchecked coverage.", "classify-results")
                },
                new[] { "Read-only report identifies checked target coverage and parameter findings.", "Standard deviations are reported only when supported by an explicit allowed-value rule." },
                new[] { "category and parameter scope explicit", "all returned targets accounted for", "truncation disclosed", "no inferred approved values", "no modifying tools called" },
                "parameter completeness required empty blank mark firerating classification code QA delivery",
                new[] { "One or more categories.", "Required parameter names.", "Optional level/family/type filters.", "Optional approved allowed-value rules." },
                new[] { "Never make model changes.", "Do not claim standards compliance without an explicit applicable rule source.", "Keep result limits bounded and report truncation." },
                new[] { "If category or required parameters are ambiguous, ask for clarification.", "If a parameter is absent from returned data, mark not evaluable until confirmed rather than blank.", "If query or parameter inspection fails, disclose coverage and do not report a complete check." }),
            Skill(
                "annotation_audit_view", "Annotation Audit for a View",
                "Audits a Revit view for untagged visible elements, overlapping annotation bounding boxes, and text note content.",
                "Use before sheet issue or review when the user requests a view-level annotation screening.",
                "Do not use as a full visual QA or drawing-standard certification. Bounding-box overlap is a geometric screening and can include false positives or miss visual issues.",
                "Audit the active floor plan for untagged doors, annotation overlaps, and text notes.",
                "Identify the target view; if ambiguous, use the active view only when the user said active/current, otherwise ask or inspect available views. Run find_untagged_elements for the requested categories, check_annotation_clashes for the same view, get_annotations for an inventory, and get_text_notes to read note text. Cross-reference by element ID where possible. Report untagged targets, overlap pairs, dimensions/tags/notes inventory, and note text. Do not call annotation removal or creation tools. Clearly label bbox overlap as a screening result, not a visual certainty.",
                new[] { "ARC", "BIM", "QA", "Annotation" },
                new[] { McpProtocol.GetActiveViewToolId, McpProtocol.GetViewsToolId, McpProtocol.FindUntaggedElementsToolId, McpProtocol.CheckAnnotationClashesToolId, McpProtocol.GetAnnotationsToolId, McpProtocol.GetTextNotesToolId },
                Array.Empty<string>(),
                new[]
                {
                    InstructionStep("resolve-view", "Resolve audit view", "Use an explicitly supplied view ID. If the user says active/current view, call get_active_view. If multiple candidate views exist and none is specified, ask which view.", "Exactly one target view ID is selected."),
                    Step("find-untagged", "Find untagged visible elements", McpProtocol.FindUntaggedElementsToolId, "Untagged elements are returned for the target view and requested categories.", "Call with viewId, categories, and bounded limit." , "resolve-view"),
                    Step("check-overlaps", "Check annotation bounding-box overlaps", McpProtocol.CheckAnnotationClashesToolId, "Overlap pairs are returned or an explicit empty result.", "Call with the same viewId and bounded limit; treat as geometric screening.", "resolve-view"),
                    Step("list-annotations", "Inventory view annotations", McpProtocol.GetAnnotationsToolId, "Dimensions, tags, and text notes are inventoried for the target view.", "Call with viewId and bounded limit.", "resolve-view"),
                    Step("read-notes", "Read text note content", McpProtocol.GetTextNotesToolId, "Text note content and IDs are returned for the target view.", "Call with viewId and bounded limit; avoid broad text search unless requested.", "resolve-view"),
                    InstructionStep("synthesize-audit", "Synthesize annotation findings", "Cross-reference findings by IDs, separate untagged elements, overlap pairs, and note inventory. Note that visual placement and office-specific rules need human/explicit standard review.", "Findings are traceable and false-positive limitations are stated.", "find-untagged", "check-overlaps", "list-annotations", "read-notes")
                },
                new[] { "One view is audited with read-only tool results.", "Untagged elements, bbox overlap candidates, and text notes are reported separately.", "No model changes are made." },
                new[] { "single target view identified", "all four audit sources attempted", "no mutation tools called", "overlap limitation disclosed", "bounded results/truncation disclosed" },
                "annotation audit view untagged tags clash overlap text note sheet issue dimension",
                new[] { "View ID or explicit active/current view intent.", "Optional categories to check for missing tags." },
                new[] { "Never create, move, or delete annotations in this skill.", "Treat bounding-box intersections as candidates, not confirmed visual clashes.", "Do not expose note content beyond what the requested audit requires." },
                new[] { "If target view is ambiguous, ask before auditing.", "If a tool fails, report that evidence source as unavailable and continue only with remaining results.", "If results are truncated, identify the incomplete source." }),
            Skill(
                "sheet_view_audit", "Sheet and View Audit",
                "Screens sheets and views for unplaced views, missing view templates, and naming issues when an explicit naming rule is supplied.",
                "Use before sheet issue or delivery when the user requests a sheet/view setup review.",
                "Do not claim naming noncompliance unless a naming rule is provided by the user or an applicable approved Knowledge source. This does not validate graphic layout or sheet content quality.",
                "Find views that are not placed on sheets, views without templates, and names that violate our approved naming rule.",
                "Read views and sheets. Build a set of placed view IDs from sheet viewport data; compare eligible non-template views against that set. Identify views without an applied template only if get_views or standards data exposes the property; otherwise report template coverage as unavailable. Compare names only against a supplied or approved naming pattern. Exclude schedules and other view types from unplaced view findings where appropriate, and disclose exclusions. Read-only; do not create sheets or change templates/names.",
                new[] { "BIM", "QA", "ViewsSheets" },
                new[] { McpProtocol.GetViewsToolId, McpProtocol.GetSheetsToolId, McpProtocol.GetProjectStandardsToolId },
                new[] { "modularis://revit/standards-context", "modularis://knowledge/catalog" },
                new[]
                {
                    InstructionStep("resolve-rules", "Resolve naming and template rules", "Use only an explicit user naming pattern or an applicable approved source. Do not assume that every view requires a template unless a rule states so.", "Naming/template expectations and their source are known, or reported as unspecified."),
                    Step("collect-views", "Collect project views", McpProtocol.GetViewsToolId, "Non-template view IDs, names, types, and levels are returned.", "No arguments."),
                    Step("collect-sheets", "Collect sheet placements", McpProtocol.GetSheetsToolId, "Sheet viewport and schedule placements are returned.", "No arguments; use viewport viewId values to determine placed views."),
                    Step("collect-standards", "Collect applicable project standards", McpProtocol.GetProjectStandardsToolId, "Relevant project standards are returned or the source is marked unavailable.", "Call with limitPerSection=200 and includeFamilyUsage=false."),
                    InstructionStep("compare-views", "Compare view inventory with rules", "Mark views placed if their IDs appear in sheet viewport data. Identify eligible unplaced views; disclose excluded view types. Evaluate template state only when exposed by tool output. Evaluate names only against the resolved pattern.", "Each category of finding is evidence-backed or explicitly marked not evaluable.", "collect-views", "collect-sheets", "collect-standards"),
                    InstructionStep("report-audit", "Report sheet/view findings", "Group results into unplaced views, template coverage, naming checks, and limitations. Include IDs, names and rule sources.", "Report distinguishes findings from checks that could not be evaluated." , "compare-views")
                },
                new[] { "Sheet/view inventory is summarized without model changes.", "Each requested check is either evidence-backed or marked unavailable/not evaluable." },
                new[] { "views and sheets inventories collected", "placement computed by view ID", "naming rule sourced", "template capability limitation disclosed", "no modifying tools called" },
                "sheet view audit unplaced views template naming issue delivery",
                new[] { "Optional sheet scope.", "Optional approved naming pattern and template requirements." },
                new[] { "Do not rename views, apply templates, or create sheets.", "Do not invent naming conventions.", "Do not treat missing template data as a confirmed missing template." },
                new[] { "If naming rules are absent, report naming checks as not evaluated.", "If sheet/view inventories fail or truncate, report incomplete coverage.", "If placement data is ambiguous, do not classify the view as unplaced." }),
            Skill(
                "family_usage_report", "Family Usage Report",
                "Reports loaded families, used family instances, usage counts, and deviations from a supplied approved family list.",
                "Use for content audits, family inventory, or identifying loaded families with no placed instances.",
                "Do not label a family nonstandard without an applicable approved family list. Unused here means loaded but not found among the family instances returned by the tool; it is not a purge recommendation.",
                "List loaded families, show which are in use, and flag unused content.",
                "Get the loaded family catalogue. Get used-family counts by requested categories and/or list family instances with bounded calls. Match by family name and category cautiously, reporting ambiguous matches. If an approved company family allowlist exists, compare against its identifiers/names and cite source/version. Without such a list, present inventory and loaded-but-not-observed usage only. Never purge, replace, or modify families.",
                new[] { "BIM", "QA", "FamilyEditor", "Content" },
                new[] { McpProtocol.GetFamiliesToolId, McpProtocol.GetUsedFamiliesToolId, McpProtocol.GetFamilyInstancesToolId },
                new[] { "modularis://knowledge/catalog" },
                new[]
                {
                    InstructionStep("resolve-allowlist", "Resolve approved family list", "Inspect Knowledge catalog for an approved company/project family allowlist. If none exists, set standard-compliance status to not evaluated.", "Allowlist source/version is known or compliance is explicitly not evaluated."),
                    Step("list-loaded", "List loaded families", McpProtocol.GetFamiliesToolId, "Loaded family names, categories, IDs, and symbol counts are returned.", "No arguments."),
                    InstructionStep("collect-usage", "Collect family usage", "For categories in scope, call get_used_families_by_category with bounded limits, and use get_family_instances for family-specific verification when necessary. Do not infer globally unused from a partial category scope.", "Usage evidence is bounded and scope is explicit.", "list-loaded"),
                    InstructionStep("compare-inventory", "Compare loaded and used families", "Match family and category evidence; identify uncertain name matches. Compare to the approved allowlist only when present.", "Loaded/used status and optional compliance are separated.", "list-loaded", "collect-usage", "resolve-allowlist"),
                    InstructionStep("report-usage", "Report family usage", "Report counts and loaded families with no observed instances in the checked scope. Label them review candidates, not purge candidates.", "Report includes scope, evidence and allowlist limitations.", "compare-inventory")
                },
                new[] { "Inventory and usage coverage are reported; standard deviations are only reported with an approved source.", "No family content is changed." },
                new[] { "scope explicit", "loaded vs used separated", "allowlist source cited or compliance not evaluated", "no mutation or purge recommendation" },
                "family usage report loaded unused instances approved standard content audit",
                new[] { "Optional category or family scope.", "Optional approved family allowlist." },
                new[] { "Never purge or replace family content.", "Do not call a family nonstandard without approved reference data.", "Treat incomplete usage scans as inconclusive." },
                new[] { "If usage is checked for only selected categories, do not claim global non-use.", "If family-name matching is ambiguous, report the ambiguity.", "If approved list is missing, report inventory only." }),
            Skill(
                "interference_review", "Interference Review",
                "Screens two requested Revit categories for bounding-box intersection candidates and summarizes review priorities.",
                "Use for an early coordination review when the user names two categories or a specific coordination scope.",
                "Do not present this as a native solid clash test or a definitive clash report; it uses bounding boxes and caps each category collection at 500 elements.",
                "Review likely wall and duct interferences and list candidates for coordination.",
                "Confirm both category names and scope. Call check_model_interferences with the two categories and a bounded result limit. Interpret results as axis-aligned bounding-box candidates, not proven geometric intersections. Include element IDs, categories and names from the results. If the response is truncated or the collection cap may apply, disclose incomplete coverage. Do not create openings or modify elements.",
                new[] { "STR", "Openings", "BIM", "Coordination", "QA" },
                new[] { McpProtocol.CheckModelInterferencesToolId },
                Array.Empty<string>(),
                new[]
                {
                    InstructionStep("confirm-scope", "Confirm coordination scope", "Obtain firstCategory and secondCategory from user intent. Ask if either category is ambiguous; do not silently scan every category.", "Two explicit category names are established."),
                    Step("screen-candidates", "Screen bounding-box intersections", McpProtocol.CheckModelInterferencesToolId, "Candidate pairs or an explicit empty result are returned.", "Call with firstCategory, secondCategory, and limit no greater than 500." , "confirm-scope"),
                    InstructionStep("prioritize", "Prioritize review candidates", "Group pairs by category and repeated elements. Explain that axis-aligned bounding boxes are a coarse screen and may yield false positives/negatives; do not label candidates as confirmed clashes.", "Each candidate is traceable to returned element IDs and limitations are clear.", "screen-candidates"),
                    InstructionStep("report-review", "Report coordination review", "Provide candidate list, result count, scan limits and a recommendation for manual or more precise geometric review.", "No model changes are made and coverage is explicit.", "prioritize")
                },
                new[] { "Candidate pairs are reported as screening results with scope and limits.", "No openings are created and no model changes occur." },
                new[] { "two categories explicit", "bounded result limit", "bbox limitation disclosed", "truncation/cap disclosed", "no modifying tool called" },
                "interference review clash coordination wall duct pipe structural opening bounding box",
                new[] { "First category.", "Second category.", "Optional result limit up to 500." },
                new[] { "Never create or modify openings/elements in this review skill.", "Never describe bounding-box candidates as confirmed physical clashes.", "Report scan caps and truncation." },
                new[] { "If categories are unclear, ask for clarification.", "If no candidates are returned, state only that the bounded screen found none.", "If tool failure occurs, report review as inconclusive." }),
            Skill(
                "family_qa_audit", "Family QA Audit",
                "Audits one family (parameters, types, geometry, references, nesting) and reports facts, comparing with approved Knowledge only when a source exists.",
                "Use when the user asks to check, QA or review a specific family, or before standardizing or merging it.",
                "Do not use to change a family, to decide standard compliance without an approved source, or to review every family in a project (use family_usage_report for inventory).",
                "Audit the family 'Tunnel_Segment' and tell me what is wrong with its parameters and types.",
                "Resolve the family (search_families, or a path), open a family session, run audit_family and validate_family_types, and add get_family_geometry or get_nested_family_tree only when the findings point there. Read modularis://knowledge/catalog and select approved sources (naming standard, shared parameter set, parameter mapping) whose scope matches the project or company; compare findings with them only when such a source exists. Report facts first, source-backed deviations second, and never call something nonstandard without an approved source. Always close the session when done. This skill is read-only.",
                new[] { "BIM", "Family", "QA" },
                new[] { McpProtocol.FamilySearchToolId, McpProtocol.FamilySessionToolId, McpProtocol.FamilyValidateToolId, McpProtocol.FamilyInspectToolId },
                new[] { "modularis://knowledge/catalog" },
                new[]
                {
                    Step("find-family", "Resolve the family", McpProtocol.FamilySearchToolId, "Exactly one family (or .rfa path) is identified; ambiguity is resolved with the user.", "operation=search_families with query, scope=project (or library with folder), limit=20."),
                    Step("open-session", "Open a family session", McpProtocol.FamilySessionToolId, "A familySessionId is returned.", "operation=open_family_session with familyId or path.", "find-family"),
                    Step("audit", "Run the structural audit", McpProtocol.FamilyValidateToolId, "Findings are returned grouped by check.", "operation=audit_family; then operation=validate_family_types.", "open-session"),
                    Step("drill-down", "Inspect what the findings point at", McpProtocol.FamilyInspectToolId, "Only the requested detail is read, within limits.", "As needed: get_family_geometry (limit<=100), get_nested_family_tree (depth<=2), analyze_family_dependencies, get_family_sizes.", "audit"),
                    InstructionStep("resolve-knowledge", "Resolve approved Knowledge", "Read modularis://knowledge/catalog; select Approved sources with matching global/company/project scope for family naming, shared parameters and parameter mapping. If none exists, state that standard compliance was not evaluated.", "Source IDs and versions are cited or compliance is explicitly not evaluated.", "audit"),
                    Step("close-session", "Close the session", McpProtocol.FamilySessionToolId, "The session is closed.", "operation=close_family_session with familySessionId.", "drill-down", "resolve-knowledge"),
                    InstructionStep("report", "Report findings", "Separate observed facts, source-backed deviations and unknowns. Cite element IDs and parameter names.", "No claim of non-compliance lacks an approved source.", "close-session")
                },
                new[] { "Findings are traceable to element IDs or parameter names.", "Standard deviations are cited to an approved source or compliance is stated as not evaluated.", "The family session is closed and nothing was modified." },
                new[] { "session opened and closed", "findings grouped by check", "no nonstandard claim without an approved source", "no mutation" },
                "family qa audit parameters types geometry nested review check quality",
                new[] { "The family (name, familyId or .rfa path).", "Optional checks to run." },
                new[] { "Never modify the family.", "Never label a family nonstandard without an approved Knowledge source.", "Close every session this skill opens." },
                new[] { "If the family cannot be opened for editing (in-place or system family), report that and stop.", "If several families match the name, ask which one.", "If a tool fails, report the audit as incomplete and close the session." }),
            Skill(
                "intelligent_family_selection", "Intelligent Family Selection",
                "Chooses the most suitable existing family and type for a stated need from the project and an optional library, using approved Knowledge when it exists.",
                "Use when the user needs a family for a purpose (a category, a size, a parameter) and wants the best candidates from what already exists before anything is loaded or created.",
                "Do not use to place or load families, or to create a new family.",
                "Which door family in our library fits a 1000 mm fire-rated single leaf?",
                "Clarify the need (category, key parameters, size, use). Read modularis://knowledge/catalog and select an approved family catalog and naming/parameter standards that match the project or company scope. Search the project first, then the library folder if one is known; compare the top candidates with compare_families and read their type tables with a family session when sizes matter. Rank candidates against the stated need and the approved catalog, and say which evidence supports each. If there is no approved catalog, rank on the stated need only and say so. Do not load or place anything; offer the next step instead. Close every session opened.",
                new[] { "BIM", "Family", "Library" },
                new[] { McpProtocol.FamilySearchToolId, McpProtocol.FamilySessionToolId, McpProtocol.FamilyInspectToolId },
                new[] { "modularis://knowledge/catalog" },
                new[]
                {
                    InstructionStep("clarify-need", "Clarify the need", "Establish the category, required parameters or sizes, and where the family will be used. Ask when the category or a key size is missing.", "The need is stated in checkable terms."),
                    InstructionStep("resolve-catalog", "Resolve the approved catalog", "Read modularis://knowledge/catalog; select Approved family catalog, naming and parameter sources whose scope matches. If none, ranking will use the stated need only.", "Catalog source and version are cited, or its absence is stated.", "clarify-need"),
                    Step("search", "Search project and library", McpProtocol.FamilySearchToolId, "Candidates from the project and, when a folder is known, the library are returned.", "operation=search_families with query/category, scope=project or both (folder required for library), limit=30.", "clarify-need"),
                    Step("compare", "Compare the top candidates", McpProtocol.FamilySearchToolId, "Differences in category, types and parameters are known for the leading candidates.", "operation=compare_families on the top two or three pairs.", "search"),
                    Step("read-sizes", "Read type tables when size matters", McpProtocol.FamilyInspectToolId, "Type values for the candidates that depend on size are read.", "Open a session with family_session, then operation=get_family_sizes (limit<=100); close the session afterwards.", "search"),
                    InstructionStep("recommend", "Recommend with evidence", "Rank the candidates against the need and the approved catalog; state the evidence per candidate, the unknowns, and the next step (load, replace, or create) as an offer, not an action.", "Each recommendation cites evidence; nothing was loaded, placed or modified.", "resolve-catalog", "compare", "read-sizes")
                },
                new[] { "Candidates are ranked against the stated need with evidence.", "Catalog use is cited or its absence is stated.", "No family was loaded, placed, created or modified and no session is left open." },
                new[] { "need stated in checkable terms", "catalog source cited or absent", "evidence per candidate", "no mutation", "sessions closed" },
                "family selection choose find best candidate library catalog compare type size",
                new[] { "The need: category and key parameters or sizes.", "Optional library folder." },
                new[] { "Never load, place or modify families in this skill.", "Do not rank on an unapproved catalog as if it were company policy.", "Close every session this skill opens." },
                new[] { "If nothing matches, say so and offer a broader search or creating a family.", "If the library folder is unreachable, continue with project results and report it.", "If sizes cannot be read, rank on names and parameters and mark size as unverified." }),
            Skill(
                "standardize_family_parameters", "Standardize Family Parameters",
                "Brings one family's parameters in line with an approved naming standard, shared parameter set and parameter mapping table, with a dry run and verification.",
                "Use when the user asks to rename, map, add or fix parameters of a specific family against the company or project standard.",
                "Do not use without an approved Knowledge source for the standard, for many families at once, or to change geometry.",
                "Map the parameters of 'Door_Single' to our shared parameter set.",
                "Resolve the approved parameter standard first: read modularis://knowledge/catalog and select Approved naming, shared-parameter and mapping sources with matching scope; if none exists, stop and say so. Open a family session, read the family (get_family_document_info, analyze_family_dependencies, get_family_sizes) and build a change list from the mapping, citing the source for each change. Show the list and wait for the user's confirmation. Run family_parameters with dryRun first, then apply it with the session's familyRevision as expectedFamilyRevision. Verify with audit_family and validate_family_types. Loading the changed family into the project is a separate step: preview it with family_library load_families dryRun, ask again, then load with the project guard values from fresh context and a new idempotencyKey. Close the session at the end.",
                new[] { "BIM", "Family", "Standards" },
                new[] { McpProtocol.FamilySearchToolId, McpProtocol.FamilySessionToolId, McpProtocol.FamilyInspectToolId, McpProtocol.FamilyParametersToolId, McpProtocol.FamilyValidateToolId, McpProtocol.FamilyLibraryToolId, McpProtocol.GetProjectContextToolId },
                new[] { "modularis://knowledge/catalog", "modularis://revit/project-context" },
                new[]
                {
                    InstructionStep("resolve-standard", "Resolve the approved standard", "Read modularis://knowledge/catalog; select Approved naming, shared-parameter and mapping sources whose scope matches. If none exists, stop and report that standardization needs an approved source.", "Source IDs and versions are cited."),
                    Step("open-session", "Open the family", McpProtocol.FamilySessionToolId, "A familySessionId is returned.", "operation=open_family_session with familyId (use family_search to find it) or path.", "resolve-standard"),
                    Step("read-family", "Read the current parameters", McpProtocol.FamilyInspectToolId, "Parameters, formulas and dependencies are known.", "get_family_document_info, analyze_family_dependencies (scope=family), get_family_sizes.", "open-session"),
                    InstructionStep("plan-changes", "Build and confirm the change list", "Map each parameter to the standard and list actions (add shared, rename, set_instance, set_formula, delete) with the source cited for each. Do not delete a parameter that analyze_family_dependencies shows as referenced. Wait for explicit confirmation.", "The user confirmed this exact list.", "read-family"),
                    Step("dry-run", "Preview the edit", McpProtocol.FamilyParametersToolId, "Every action is would_apply, or failures are reported and the list is revised.", "operation=manage_family_parameters with dryRun=true and the confirmed actions.", "plan-changes"),
                    Step("apply", "Apply the edit", McpProtocol.FamilyParametersToolId, "All actions are ok and familyRevision increased.", "Same actions with dryRun=false and expectedFamilyRevision from the session.", "dry-run"),
                    Step("verify", "Verify the family", McpProtocol.FamilyValidateToolId, "audit_family and validate_family_types show no new problem.", "operation=audit_family then validate_family_types.", "apply"),
                    InstructionStep("confirm-load", "Ask before loading into the project", "Ask whether to load the changed family into the project. Preview with family_library load_families dryRun=true (check instances and existing family) before asking.", "The user confirmed loading, or declined.", "verify"),
                    Step("capture-context", "Capture fresh project context", McpProtocol.GetProjectContextToolId, "documentId and modelRevision are returned.", "Call with selectionLimit=0, categoryLimit=10, includeModelSummary=false.", "confirm-load"),
                    Step("load", "Load into the project", McpProtocol.FamilyLibraryToolId, "The family is loaded or the reason is reported.", "operation=load_families, sources=[{familySessionId}], overwrite=true only if the user agreed; execution.expectedDocumentId and expectedRevision from fresh context plus a new idempotencyKey.", "capture-context"),
                    Step("close", "Close the session", McpProtocol.FamilySessionToolId, "The session is closed.", "operation=close_family_session.", "load")
                },
                new[] { "Every parameter change is traceable to an approved source.", "The family was verified after the edit.", "The project changed only after a separate confirmation.", "No session is left open." },
                new[] { "approved source cited", "user confirmed the change list", "dry run before apply", "familyRevision guard used", "separate confirmation before project load" },
                "standardize family parameters shared naming mapping rename standard",
                new[] { "The family (name, familyId or .rfa path).", "Which approved standard applies, if more than one." },
                new[] { "Never standardize without an approved Knowledge source.", "Never delete a parameter that is referenced by a formula, dimension or association.", "Loading into the project needs its own confirmation and the project guard.", "Close every session this skill opens." },
                new[] { "If no approved source exists, stop and report it.", "If an action fails in the dry run, revise the list; do not apply a partial list.", "If the family was edited meanwhile (stale revision), re-read it and re-plan.", "If loading fails, report it and leave the family session open only if the user wants to retry." }),
            Skill(
                "family_type_generator", "Family Type Generator",
                "Creates or updates family types from a table of rows (from the user or an approved catalog), with a dry run and verification.",
                "Use when the user wants types created or updated from a size list, catalog or spreadsheet-like table.",
                "Do not use to change parameters, geometry or formulas, or to generate types without a source table.",
                "Create the types in this size list for family 'Pipe_Support'.",
                "Get the source table from the user or from an approved Knowledge catalog (cite it). Open a family session, read the current types and parameters (get_family_sizes) and check that every column of the table is an existing parameter; missing parameters are a separate request for standardize_family_parameters. Show the planned creates and updates and wait for confirmation. Preview with family_types manage_family_types dryRun, apply with expectedFamilyRevision, then verify with get_family_sizes and validate_family_types. Loading into the project is a separate confirmed step (family_library load_families, dryRun first, project guard values from fresh context). Close the session.",
                new[] { "BIM", "Family" },
                new[] { McpProtocol.FamilySearchToolId, McpProtocol.FamilySessionToolId, McpProtocol.FamilyInspectToolId, McpProtocol.FamilyTypesToolId, McpProtocol.FamilyValidateToolId, McpProtocol.FamilyLibraryToolId, McpProtocol.GetProjectContextToolId },
                new[] { "modularis://knowledge/catalog", "modularis://revit/project-context" },
                new[]
                {
                    InstructionStep("get-table", "Get the source table", "Obtain the rows (type name plus parameter values) from the user, or read an Approved catalog from modularis://knowledge/catalog and cite it. Ask for units when values are bare numbers.", "Rows and their source are known."),
                    Step("open-session", "Open the family", McpProtocol.FamilySessionToolId, "A familySessionId is returned.", "operation=open_family_session.", "get-table"),
                    Step("read-types", "Read current types and parameters", McpProtocol.FamilyInspectToolId, "Existing types, parameters and units are known and every table column maps to a parameter.", "operation=get_family_sizes (limit<=300).", "open-session"),
                    InstructionStep("plan-rows", "Plan creates and updates", "Compare rows with existing types: new names are creates, existing names are updates. List them with the values, flag unknown columns and formula-driven parameters, and wait for confirmation.", "The user confirmed the plan.", "read-types"),
                    Step("dry-run", "Preview", McpProtocol.FamilyTypesToolId, "Every row is would_apply or the table is corrected.", "operation=manage_family_types, actions=[{action:import_rows, rows:[...]}], dryRun=true.", "plan-rows"),
                    Step("apply", "Apply", McpProtocol.FamilyTypesToolId, "All rows are ok and familyRevision increased.", "Same call with dryRun=false and expectedFamilyRevision.", "dry-run"),
                    Step("verify", "Verify the type table", McpProtocol.FamilyValidateToolId, "validate_family_types shows no new problem and get_family_sizes matches the table.", "operation=validate_family_types; then get_family_sizes via family_inspect.", "apply"),
                    InstructionStep("confirm-load", "Ask before loading into the project", "Ask whether to load the family into the project; preview with load_families dryRun=true first.", "The user confirmed or declined.", "verify"),
                    Step("close", "Close the session", McpProtocol.FamilySessionToolId, "The session is closed.", "operation=close_family_session. If loading was confirmed, capture fresh project context and call family_library load_families first.", "confirm-load")
                },
                new[] { "Types match the source table or each difference is reported.", "The project changed only after a separate confirmation.", "No session is left open." },
                new[] { "source table cited", "user confirmed the plan", "dry run before apply", "type table re-read after apply", "no formula-driven parameter overwritten" },
                "family type generator create types table size catalog import rows",
                new[] { "The family.", "The table: type names and parameter values, with units.", "Optional approved catalog." },
                new[] { "Never invent type values.", "Never overwrite a formula-driven parameter.", "Loading into the project needs its own confirmation and the project guard.", "Close every session this skill opens." },
                new[] { "If a column has no matching parameter, stop and suggest standardize_family_parameters.", "If the batch fails it is rolled back; report which row failed and why.", "If CurrentType errors occur (some Revit 2025 builds), report that types could not be edited and stop." }),
            Skill(
                "replace_nonstandard_families", "Replace Nonstandard Families",
                "Replaces families that deviate from an approved family catalog with their approved equivalents, with a dry run, confirmation and verification.",
                "Use when the user wants project families swapped for the approved standard ones (same category), or asks which ones can be swapped.",
                "Do not use without an approved catalog, for cross-category replacement, or to guess equivalents the user has not confirmed.",
                "Replace the old door families in this project with the approved ones from our catalog.",
                "Resolve the approved family catalog from modularis://knowledge/catalog; if none exists, stop. List project families (family_search) and match them to the catalog; the matching rule must come from the catalog (names, mapping), not from guesses. For each proposed pair read usage (family_inspect analyze_family_dependencies scope=project) and confirm both types exist and share a category. Present the pairs with instance counts and wait for confirmation. Capture fresh project context, preview with family_place replace_families dryRun, then apply with the guard values and a new idempotencyKey. Verify with get_family_instances that no instance still uses a replaced type. Removing the old families is a separate confirmed step (family_library remove_families dryRun first); never remove a family that still has instances unless the user asks.",
                new[] { "BIM", "Family", "Standards" },
                new[] { McpProtocol.GetProjectContextToolId, McpProtocol.FamilySearchToolId, McpProtocol.FamilyInspectToolId, McpProtocol.FamilyPlaceToolId, McpProtocol.GetFamilyInstancesToolId, McpProtocol.FamilyLibraryToolId },
                new[] { "modularis://knowledge/catalog", "modularis://revit/project-context" },
                new[]
                {
                    InstructionStep("resolve-catalog", "Resolve the approved family catalog", "Read modularis://knowledge/catalog; select an Approved family catalog or mapping table with matching scope. If none exists, stop: nonstandard cannot be judged.", "Catalog source and version are cited."),
                    Step("list-families", "List project families", McpProtocol.FamilySearchToolId, "Project families with categories and instance counts are known.", "operation=search_families, scope=project, limit=200 (filter by category when the user named one).", "resolve-catalog"),
                    InstructionStep("match", "Match to the catalog", "Match families to catalog entries using only the catalog's names and mapping. Mark ambiguous matches as unresolved; do not guess.", "Each pair cites the catalog entry; unresolved items are listed.", "list-families"),
                    Step("check-usage", "Check usage and compatibility", McpProtocol.FamilyInspectToolId, "Instance counts and nesting are known for each pair; both types exist in the project and share a category.", "operation=analyze_family_dependencies, scope=project, familyId per pair. If the approved family is not loaded, ask to load it first (family_library).", "match"),
                    InstructionStep("confirm-pairs", "Confirm the pairs", "Show from-type, to-type, category and instance count per pair and wait for explicit confirmation.", "The user confirmed these pairs.", "check-usage"),
                    Step("capture-context", "Capture fresh project context", McpProtocol.GetProjectContextToolId, "documentId and modelRevision are returned.", "Call with selectionLimit=0, categoryLimit=10, includeModelSummary=false.", "confirm-pairs"),
                    Step("dry-run", "Preview the replacement", McpProtocol.FamilyPlaceToolId, "Every pair reports its instances and no error, or the pair is dropped.", "operation=replace_families, dryRun=true, replacements=[{fromTypeId,toTypeId}].", "capture-context"),
                    Step("apply", "Replace", McpProtocol.FamilyPlaceToolId, "changedCount matches the preview; failures are reported.", "Same call with dryRun=false, execution.expectedDocumentId and expectedRevision from fresh context, and a new idempotencyKey.", "dry-run"),
                    Step("verify", "Verify no instance remains", McpProtocol.GetFamilyInstancesToolId, "No instance of a replaced type remains, or each leftover is explained.", "Call get_family_instances for the old family.", "apply"),
                    InstructionStep("offer-cleanup", "Offer to remove the old families", "If the old families are now unused, offer family_library remove_families; preview with dryRun=true and wait for a separate confirmation.", "The user decided; nothing is removed without it.", "verify")
                },
                new[] { "Every replacement is traceable to an approved catalog entry.", "No instance still uses a replaced type, or leftovers are explained.", "Old families are removed only after a separate confirmation." },
                new[] { "approved catalog cited", "pairs confirmed by the user", "dry run before apply", "fresh guard values", "post-change instance check" },
                "replace nonstandard families catalog swap type change approved standard",
                new[] { "Scope: category or families.", "The approved catalog or mapping (resolved from Knowledge)." },
                new[] { "Never replace without an approved catalog.", "Never replace across categories.", "Never remove old families without a separate confirmation.", "Use document and revision from the latest context and a new idempotency key." },
                new[] { "If no approved catalog exists, stop and report it.", "If an approved family is not in the project, offer to load it and stop until the user decides.", "If some instances fail to change, report them and do not remove the old family.", "If the operation outcome is Unknown, do not retry; re-read the instances." }),
            Skill(
                "smart_family_placement", "Smart Family Placement",
                "Places instances of a chosen family type where the user specifies, using approved placement rules from Knowledge when they exist, with a dry run and verification.",
                "Use when the user wants family instances placed at given points, levels or hosts, after the family and type are chosen.",
                "Do not use to choose the family (use intelligent_family_selection), to place without coordinates or a clear rule, or to move or delete existing instances.",
                "Place this light fixture type at these coordinates on Level 2.",
                "Resolve the family type (run intelligent_family_selection when the user has not named one) and make sure it is loaded in the project. Read modularis://knowledge/catalog for Approved placement rules (spacing, offsets, hosts) that match the scope; if none exists, use only what the user specified and say so. Turn the request into explicit placements (coordinates in mm, level, host, rotation, parameters) and show them. Capture fresh project context, preview with family_place place_family_instances dryRun, wait for confirmation, then place with the guard values and a new idempotencyKey. Verify with get_family_instances that the instances exist with the expected type and level.",
                new[] { "BIM", "Family", "Placement" },
                new[] { McpProtocol.GetProjectContextToolId, McpProtocol.FamilySearchToolId, McpProtocol.FamilyPlaceToolId, McpProtocol.GetFamilyInstancesToolId },
                new[] { "modularis://knowledge/catalog", "modularis://revit/project-context" },
                new[]
                {
                    InstructionStep("choose-type", "Resolve the family type", "Use the type the user named, or run intelligent_family_selection. Confirm the type is loaded (family_search scope=project); if not, offer to load it first.", "A single typeId in the project is chosen.", "resolve-rules"),
                    InstructionStep("resolve-rules", "Resolve approved placement rules", "Read modularis://knowledge/catalog; select Approved placement rules with matching scope. If none exists, rely only on the user's instructions.", "Rules and their sources are cited, or their absence is stated."),
                    InstructionStep("build-placements", "Build explicit placements", "Turn the request and rules into placements: xMm, yMm, zMm, levelId, hostId, rotationDeg, parameters. Ask for any missing coordinate, level or host; never invent them.", "Every placement is explicit and shown to the user.", "choose-type"),
                    Step("capture-context", "Capture fresh project context", McpProtocol.GetProjectContextToolId, "documentId and modelRevision are returned.", "Call with selectionLimit=0, categoryLimit=10, includeModelSummary=false.", "build-placements"),
                    Step("dry-run", "Preview the placements", McpProtocol.FamilyPlaceToolId, "Every placement resolves to a level/host without error.", "operation=place_family_instances, dryRun=true, typeId, placements.", "capture-context"),
                    InstructionStep("confirm", "Confirm", "Show the preview and wait for explicit confirmation of the placements.", "The user confirmed.", "dry-run"),
                    Step("place", "Place the instances", McpProtocol.FamilyPlaceToolId, "created instances are returned; failures are reported.", "Same call with dryRun=false, execution.expectedDocumentId and expectedRevision from fresh context, and a new idempotencyKey.", "confirm"),
                    Step("verify", "Verify the result", McpProtocol.GetFamilyInstancesToolId, "The new element IDs appear with the expected type and level.", "Call get_family_instances for the family and match the created element IDs.", "place")
                },
                new[] { "Instances exist with the intended type, level and host.", "Every placement is traceable to the user's request or an approved rule." },
                new[] { "placements explicit", "dry run before placing", "user confirmation", "fresh guard values", "post-placement check" },
                "smart family placement place instances coordinates level host rules",
                new[] { "The family type (or the need).", "Coordinates, level and host for each instance, or an approved rule that defines them." },
                new[] { "Never invent coordinates, levels or hosts.", "Never place without a dry run and confirmation.", "Use document and revision from the latest context and a new idempotency key." },
                new[] { "If the type is not loaded, offer to load it and stop.", "If some placements fail, report them; the rest stay placed.", "If the outcome is Unknown, do not retry; re-read the instances." }),
            Skill(
                "merge_family_parts", "Merge Family Parts",
                "Combines the solid forms of an open family into one, keeping painted surface materials, and verifies the painted area per material before and after.",
                "Use when a family is built from several solid forms (for example a three-part tunnel segment) that should become one form without losing surface materials.",
                "Do not use to merge different families into one family (that is a consolidation task), or on families whose forms have no common geometry to combine.",
                "Merge the three parts of this tunnel family into one part and keep the surface materials.",
                "Open the family in a session and read its geometry: forms, materials, painted faces and painted area per material. If a needed material is not in the family, add it first with family_geometry manage_family_materials (import from the project or create). Show the forms to be merged and ask the user to confirm the list. Preview family_geometry merge_family_forms mode=combine with dryRun, then run it with preservePaint=true. Read the returned paint report: painted area per material before and after, faces unmatched or mixed. Re-read the geometry to confirm there is one combination and the painted areas agree. If paint was not restored, report it and offer to repaint faces with paint_family_faces. Save only when the user asks, through family_library export_families; load into the project only after separate confirmation.",
                new[] { "BIM", "Family", "Geometry" },
                new[] { McpProtocol.FamilySessionToolId, McpProtocol.FamilyInspectToolId, McpProtocol.FamilyGeometryToolId },
                new[] { "modularis://revit/project-context" },
                new[]
                {
                    Step("open", "Open the family", McpProtocol.FamilySessionToolId, "A familySessionId is returned.", "operation=open_family_session with familyId or path.", Array.Empty<string>()),
                    Step("inspect-before", "Read geometry and paint", McpProtocol.FamilyInspectToolId, "Forms, materials and painted area per material are listed.", "operation=get_family_geometry, includeFaces=true.", "open"),
                    InstructionStep("confirm-forms", "Confirm the forms to merge", "Show the form IDs and materials and wait for the user to confirm which forms are merged.", "The user confirmed the list.", "inspect-before"),
                    Step("dry-run", "Preview the merge", McpProtocol.FamilyGeometryToolId, "No error is reported for the selected forms.", "operation=merge_family_forms, mode=combine, formIds, dryRun=true.", "confirm-forms"),
                    Step("merge", "Combine the forms", McpProtocol.FamilyGeometryToolId, "A combinationId and a paint report are returned.", "operation=merge_family_forms, mode=combine, preservePaint=true, expectedFamilyRevision from the session.", "dry-run"),
                    Step("verify", "Verify geometry and paint", McpProtocol.FamilyInspectToolId, "One combination exists and painted area per material matches the before values within tolerance.", "operation=get_family_geometry, includeFaces=true; compare with the earlier read.", "merge")
                },
                new[] { "The selected forms are one combination.", "Painted area per material is unchanged, or the difference is reported." },
                new[] { "forms confirmed by the user", "dry run before merging", "paint areas compared before and after" },
                "merge family parts combine forms join solids preserve paint surface materials tunnel",
                new[] { "The family (id or path) and which forms to merge.", "Whether painted materials must be preserved (default yes)." },
                new[] { "Never merge forms the user did not confirm.", "Never save or load the family into the project without a separate confirmation.", "Report unmatched or mixed faces; do not claim paint is preserved when the report says otherwise." },
                new[] { "If the paint report shows faces unmatched, say so and offer to repaint them.", "If combine fails, nothing is changed; report the error and the forms involved.", "If the session is stale, re-read the family and retry." }),
            Skill(
                "titleblock_standardize", "Titleblock Standardize",
                "Checks a titleblock family against the project's approved standards and applies the agreed text, parameter and annotation fixes inside a family session.",
                "Use when titleblock families need consistent parameters, labels or text notes across the project.",
                "Do not use to change sheets themselves, or to apply a standard that is not approved in Knowledge.",
                "Make our titleblock family match the approved standard.",
                "Open the titleblock family in a session. Read modularis://knowledge/catalog for an Approved titleblock standard; if none exists, stop and report it. Audit the family with family_validate audit_family and list the parameters and annotations that differ. Show the changes and wait for confirmation. Apply them with family_parameters and family_geometry manage_family_annotations using dryRun first. Re-run the audit and report what now matches. Loading the family back into the project is a separate step the user must confirm.",
                new[] { "BIM", "Family", "Standards" },
                new[] { McpProtocol.FamilySessionToolId, McpProtocol.FamilyValidateToolId, McpProtocol.FamilyParametersToolId, McpProtocol.FamilyGeometryToolId },
                new[] { "modularis://knowledge/catalog" },
                new[]
                {
                    Step("open", "Open the titleblock family", McpProtocol.FamilySessionToolId, "A familySessionId is returned.", "operation=open_family_session with familyId or path.", Array.Empty<string>()),
                    InstructionStep("resolve-standard", "Resolve the approved standard", "Read modularis://knowledge/catalog and select the Approved titleblock standard. If none exists, stop and report it.", "The standard and its source are cited.", "open"),
                    Step("audit", "Audit the family", McpProtocol.FamilyValidateToolId, "Differences from the standard are listed as facts.", "operation=audit_family on the session.", "resolve-standard"),
                    InstructionStep("confirm", "Confirm the changes", "Show each change and wait for explicit confirmation.", "The user confirmed.", "audit"),
                    Step("fix-parameters", "Apply parameter changes", McpProtocol.FamilyParametersToolId, "All actions are applied or the batch is rolled back.", "operation=manage_family_parameters, dryRun first, then apply.", "confirm"),
                    Step("fix-annotations", "Apply annotation changes", McpProtocol.FamilyGeometryToolId, "Annotations match the standard.", "operation=manage_family_annotations, dryRun first, then apply.", "fix-parameters"),
                    Step("re-audit", "Re-audit", McpProtocol.FamilyValidateToolId, "Remaining differences are listed.", "operation=audit_family again.", "fix-annotations")
                },
                new[] { "The family matches the approved standard, or remaining differences are reported." },
                new[] { "approved standard cited", "user confirmation", "dry run before edits", "re-audit after edits" },
                "titleblock standardize family parameters labels annotations sheet standard",
                new[] { "The titleblock family (id or path).", "An approved titleblock standard in Knowledge." },
                new[] { "Never apply a standard that is not Approved.", "Never load the family into the project without separate confirmation." },
                new[] { "If no approved standard exists, stop and report it.", "If an action fails, the batch is rolled back; report it.", "If the session is stale, re-read and retry." }),
            Skill(
                "consolidate_elements_to_family", "Consolidate Elements To Family",
                "Collects the forms of several families into one new family session, then optionally combines them, for review before anything is saved or loaded.",
                "Use when separate families (for example parts of one assembly) should become one family.",
                "Do not use to edit a single family, or to change project elements.",
                "Make one family out of these three part families.",
                "Open each source family in a session and read its geometry. Create the target with family_build create_family from a template the user names, or use an existing session. Preview family_build consolidate_families with dryRun, confirm, then copy. Read the geometry of the target to check the form counts and materials. Offer family_geometry merge_family_forms for combining forms. Parameters (with formulas), types and nested family instances are copied by default; form-to-parameter bindings, dimensions and alignments are not, so recreate them with family_geometry constrain_family_geometry. Saving and loading into the project need separate confirmation.",
                new[] { "BIM", "Family", "Geometry" },
                new[] { McpProtocol.FamilySessionToolId, McpProtocol.FamilyInspectToolId, McpProtocol.FamilyBuildToolId },
                new[] { "modularis://revit/project-context" },
                new[]
                {
                    Step("open-sources", "Open the source families", McpProtocol.FamilySessionToolId, "A familySessionId per source is returned.", "operation=open_family_session for each family.", Array.Empty<string>()),
                    Step("create-target", "Create or choose the target", McpProtocol.FamilyBuildToolId, "A target familySessionId exists.", "operation=create_family with templatePath, or reuse an open session.", "open-sources"),
                    Step("dry-run", "Preview the copy", McpProtocol.FamilyBuildToolId, "Form counts per source are listed.", "operation=consolidate_families, dryRun=true, targetSessionId, sourceSessionIds.", "create-target"),
                    InstructionStep("confirm", "Confirm", "Show the counts and wait for explicit confirmation.", "The user confirmed.", "dry-run"),
                    Step("copy", "Copy the forms", McpProtocol.FamilyBuildToolId, "Copied counts per source are returned.", "Same call with dryRun=false and expectedFamilyRevision.", "confirm"),
                    Step("verify", "Verify the target", McpProtocol.FamilyInspectToolId, "The target has the expected forms and materials.", "operation=get_family_geometry on the target session.", "copy")
                },
                new[] { "The target session contains the copied forms.", "Limits (bindings, dimensions and alignments not copied) were stated." },
                new[] { "dry run before copying", "user confirmation", "target geometry re-read" },
                "consolidate elements family combine families assembly parts one family",
                new[] { "The source families and a family template for the target (or an existing target session)." },
                new[] { "Never save or load into the project without separate confirmation.", "Do not claim bindings, dimensions or alignments were carried over." },
                new[] { "If the copy fails, the target is unchanged; report the error.", "If a template path is missing, ask the user for it." }),
            Skill(
                "parametric_family_builder", "Parametric Family Builder",
                "Builds a new parametric family in a session from a template: parameters, reference planes and extrusions, checked at each step.",
                "Use when the user describes a simple parametric family to create from scratch.",
                "Do not use for complex free-form geometry, or to modify a family that already exists.",
                "Create a box family with width, depth and height parameters.",
                "Confirm the template path and the intended parameters and dimensions with the user. Create the session with family_build create_family. Add parameters with family_parameters, reference planes with family_geometry, and extrusions with family_geometry manage_family_forms, each with dryRun first. Create the types the user asked for with family_types. Verify with family_inspect and validate_family_types. Make the geometry parametric with family_geometry constrain_family_geometry: labelled dimensions between reference planes, locked alignments of form faces to the planes, and bindings of form properties (depth, offsets, material) to family parameters; faces must already lie on the planes before aligning. Saving and loading are separate steps the user confirms.",
                new[] { "BIM", "Family", "Parametric" },
                new[] { McpProtocol.FamilyBuildToolId, McpProtocol.FamilyParametersToolId, McpProtocol.FamilyGeometryToolId, McpProtocol.FamilyTypesToolId, McpProtocol.FamilyValidateToolId },
                new[] { "modularis://revit/project-context" },
                new[]
                {
                    InstructionStep("spec", "Confirm the specification", "Agree template path, parameters, dimensions and types with the user.", "The specification is explicit.", Array.Empty<string>()),
                    Step("create", "Create the family session", McpProtocol.FamilyBuildToolId, "A familySessionId is returned.", "operation=create_family with templatePath and name.", "spec"),
                    Step("parameters", "Add parameters", McpProtocol.FamilyParametersToolId, "Parameters exist with the intended data types.", "operation=manage_family_parameters, dryRun first.", "create"),
                    Step("geometry", "Add planes and forms", McpProtocol.FamilyGeometryToolId, "Forms exist with the intended sizes.", "operation=manage_family_forms and manage_reference_planes_and_dimensions, dryRun first.", "parameters"),
                    Step("constrain", "Make it parametric", McpProtocol.FamilyGeometryToolId, "Dimensions are labelled, faces aligned to planes and form properties bound to parameters.", "operation=constrain_family_geometry: add_dimension, align, bind_parameter; dryRun first.", "geometry"),
                    Step("types", "Create types", McpProtocol.FamilyTypesToolId, "The requested types exist.", "operation=manage_family_types, create/set_values.", "constrain"),
                    Step("validate", "Validate", McpProtocol.FamilyValidateToolId, "No errors are reported.", "operation=validate_family_types.", "types")
                },
                new[] { "The family session holds the specified parameters, forms and types." },
                new[] { "specification confirmed", "dry run before edits", "validation after building" },
                "parametric family builder create new family template parameters extrusion types",
                new[] { "A .rft template path.", "Parameters, dimensions and types to create." },
                new[] { "Never save or load into the project without separate confirmation.", "Test the parametric behaviour by changing a type value and re-reading the geometry before reporting success." },
                new[] { "If an action fails, the batch is rolled back; report it.", "If the template is missing, ask the user." }),
            Skill(
                "family_library_batch", "Family Library Batch",
                "Applies the same approved edits to many families at once (up to 50), previews them, saves the files only after confirmation, and reports each family's result.",
                "Use when a library of .rfa files needs the same parameter, type or geometry fix, or the same audit.",
                "Do not use for a single family, for changes with no approved standard, or to load families into the project (that is a separate confirmed step).",
                "Add the same identity parameters to every family in this folder.",
                "Collect the .rfa paths (at most 50 per call) and agree the steps with the user. If the steps change anything beyond the families' own files, read modularis://knowledge/catalog for an Approved standard first. Preview with family_build batch_process_families dryRun=true and show the per-family results. After confirmation run it with then=none, review the per-family results, and only then re-run with then=save if the user wants files overwritten. Families that fail are listed and left unchanged. Loading into the project is a separate step through family_library load_families with confirmation.",
                new[] { "BIM", "Family", "Batch" },
                new[] { McpProtocol.FamilyBuildToolId, McpProtocol.FamilyValidateToolId },
                new[] { "modularis://knowledge/catalog" },
                new[]
                {
                    InstructionStep("scope", "Agree paths and steps", "List the .rfa paths and the exact steps (tool plus arguments) with the user. Maximum 50 families per call.", "Paths and steps are explicit.", Array.Empty<string>()),
                    Step("dry-run", "Preview on all families", McpProtocol.FamilyBuildToolId, "Every family shows previewed or an explicit error.", "operation=batch_process_families, dryRun=true, paths, steps, then=none.", "scope"),
                    InstructionStep("confirm", "Confirm", "Show the per-family preview and wait for explicit confirmation.", "The user confirmed.", "dry-run"),
                    Step("apply", "Apply the steps", McpProtocol.FamilyBuildToolId, "Every family shows processed or an explicit error.", "Same call with dryRun=false, then=none; edits stay in the open sessions.", "confirm"),
                    Step("audit", "Audit the result", McpProtocol.FamilyValidateToolId, "No new errors are reported on a sample of the processed families.", "operation=audit_family on a few of the returned sessions.", "apply"),
                    InstructionStep("save", "Save only on request", "Ask whether to overwrite the files. If yes, re-run with then=save and report each family as saved or not.", "Files are saved only after an explicit yes.", "audit")
                },
                new[] { "Every processed family has an explicit result.", "Files are saved only when the user agreed." },
                new[] { "dry run before applying", "user confirmation", "save only on explicit request" },
                "family library batch many families folder rfa apply same steps",
                new[] { "The .rfa paths (or open sessions) and the steps to apply." },
                new[] { "Never save over files without an explicit yes.", "Never load families into the project in this skill.", "Do not apply a standard that is not Approved." },
                new[] { "Failed families are listed and left unchanged.", "If saving fails for a family, report it; the others are unaffected." }),
            Planned("arc_bim_annotation_audit", "ARC + BIM Annotation Audit", new[] { "ARC", "BIM" }, "annotation audit standards views tags dimensions"),
            Planned("str_openings_coordination", "STR + Openings Coordination", new[] { "STR", "Openings", "BIM" }, "structure openings clash host coordination")
        };
        return skills.OrderBy(skill => skill.Id, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    private static McpSkillDefinition Skill(string id, string name, string description, string whenToUse, string whenNotToUse,
        string userIntentExample, string instructions, string[] domains, string[] tools,
        string[] resources, McpSkillStep[] steps, string[] postconditions, string[] validation, string keywords,
        string[] inputRequirements, string[] safetyRules, string[] failureHandling) => new()
    {
        Id = id, Name = name, Description = description, WhenToUse = whenToUse, WhenNotToUse = whenNotToUse,
        UserIntentExample = userIntentExample, Instructions = instructions,
        Domains = domains, RequiredTools = tools,
        RequiredResources = resources, Steps = steps, Preconditions = new[] { "A live authenticated Revit session is available." },
        InputRequirements = inputRequirements, SafetyRules = safetyRules, FailureHandling = failureHandling,
        Postconditions = postconditions, ValidationCriteria = validation, Keywords = Tokenize(keywords)
    };

    private static McpSkillDefinition Planned(string id, string name, string[] domains, string keywords) => new()
    {
        Id = id, Name = name, Description = "Planned cross-module workflow; contract and runner are not complete.",
        Kind = "Workflow", Status = "Planned", ExecutionMode = "NotExecutable", Domains = domains, Keywords = Tokenize(keywords)
    };

    private static McpSkillStep Step(string id, string name, string toolId, string success, string callHint, params string[] dependencies) => new()
    {
        Id = id, Name = name, ToolId = toolId, DependsOn = dependencies, Instruction = callHint, SuccessCondition = success
    };

    private static McpSkillStep InstructionStep(string id, string name, string instruction, string success, params string[] dependencies) => new()
    {
        Id = id, Name = name, Instruction = instruction, DependsOn = dependencies, SuccessCondition = success
    };

    private static int Score(McpSkillDefinition skill, string[] terms)
    {
        if (terms.Length == 0) return 1;
        var score = 0;
        foreach (var term in terms)
        {
            if (skill.Id.Equals(term, StringComparison.OrdinalIgnoreCase)) score += 100;
            else if (Contains(skill.Id, term)) score += 20;
            if (Contains(skill.Name, term)) score += 12;
            if (Contains(skill.Description, term)) score += 5;
            if (skill.Domains.Any(domain => Contains(domain, term))) score += 8;
            if (skill.Keywords.Any(keyword => keyword.StartsWith(term, StringComparison.OrdinalIgnoreCase))) score += 3;
        }
        return score;
    }

    private static string[] Tokenize(string? value) => (value ?? string.Empty)
        .Split(new[] { ' ', '_', '-', '/', ',', '.', ':', ';', '+' }, StringSplitOptions.RemoveEmptyEntries)
        .Select(term => term.Trim().ToLowerInvariant()).Where(term => term.Length > 1).Distinct().ToArray();

    private static bool Contains(string value, string term) => value.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0;
}
