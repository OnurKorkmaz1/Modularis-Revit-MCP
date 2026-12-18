using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Structure;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Modularis.Revit.Mcp.Tools;

/// <summary>
/// family_build: create_family (new family document from a template, as a session), manage_nested_families
/// (list/load/place/delete nested families inside a session) and consolidate_families (copy the forms of
/// several family sessions into one target session). Works on family sessions only; the project is never changed.
/// </summary>
public sealed class FamilyBuildTool : IMcpRevitTool
{
    public string Id => McpProtocol.FamilyBuildToolId;
    public string Description => McpProtocol.FamilyBuildDescription;

    private static readonly string[] Operations = { "create_family", "manage_nested_families", "consolidate_families", "batch_process_families" };

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var args = FamilyToolSupport.Read<FamilyBuildArguments>(request);
        var operation = (args.Operation ?? string.Empty).Trim().ToLowerInvariant();
        if (!Operations.Contains(operation)) return FamilyToolSupport.BadOperation(Id, args.Operation, Operations);
        var dryRun = FamilyEditSupport.IsDryRun(request);
        try
        {
            return operation switch
            {
                "create_family" => Create(application, args, dryRun),
                "manage_nested_families" => Nested(application, args, dryRun),
                "batch_process_families" => Batch(application, args, dryRun),
                _ => Consolidate(args, dryRun)
            };
        }
        catch (Exception exception)
        {
            return BridgeResponse.Failure(Id, "FAMILY_BUILD_FAILED", exception.Message);
        }
    }

    private BridgeResponse Create(UIApplication application, FamilyBuildArguments args, bool dryRun)
    {
        var template = args.TemplatePath?.Trim();
        if (string.IsNullOrWhiteSpace(template) || !template!.EndsWith(".rft", StringComparison.OrdinalIgnoreCase) || !File.Exists(template))
            return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "templatePath must point to an existing .rft family template file.");
        var savePath = args.SavePath?.Trim();
        if (!string.IsNullOrEmpty(savePath))
        {
            if (!savePath!.EndsWith(".rfa", StringComparison.OrdinalIgnoreCase)) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "savePath must end with .rfa.");
            if (File.Exists(savePath) && !args.Overwrite) return BridgeResponse.Failure(Id, "FILE_EXISTS", "savePath already exists; set overwrite=true to replace it.");
        }
        if (dryRun) return RevitInspectionTools.Success(Id, "Template found; the family would be created.", new { dryRun = true, templatePath = template, savePath });

        var document = application.Application.NewFamilyDocument(template);
        if (document == null) return BridgeResponse.Failure(Id, "FAMILY_BUILD_FAILED", "Revit could not create a family from the template.");
        var name = string.IsNullOrWhiteSpace(args.Name) ? "New Family" : args.Name!.Trim();
        var warnings = new List<string>();
        if (!string.IsNullOrEmpty(savePath))
        {
            try { document.SaveAs(savePath!, new SaveAsOptions { OverwriteExistingFile = args.Overwrite }); }
            catch (Exception exception) { warnings.Add($"The family was created but could not be saved: {exception.Message}"); savePath = null; }
        }
        var session = FamilySessionStore.Add(document, "new", null, name, savePath, true, string.Empty);
        return RevitInspectionTools.Success(Id, $"Created family session '{session.Id}'.", new { dryRun = false, session = FamilyToolSupport.Describe(session), warnings });
    }

    private BridgeResponse Nested(UIApplication application, FamilyBuildArguments args, bool dryRun)
    {
        var session = FamilyToolSupport.RequireSession(Id, args.FamilySessionId, out var failure);
        if (session == null) return failure!;
        var stale = FamilyEditSupport.CheckRevision(Id, session, args.ExpectedFamilyRevision);
        if (stale != null) return stale;
        var document = session.Document;
        var results = new List<FamilyActionResult>();

        using var transaction = new Transaction(document, "Modularis MCP - Nested families");
        if (!dryRun && transaction.Start() != TransactionStatus.Started)
            return BridgeResponse.Failure(Id, "TRANSACTION_FAILED", "Could not start a transaction on the family document.");

        foreach (var action in args.Nested ?? Array.Empty<FamilyNestedAction>())
        {
            var verb = (action.Action ?? string.Empty).Trim().ToLowerInvariant();
            try
            {
                switch (verb)
                {
                    case "load":
                        if (string.IsNullOrWhiteSpace(action.Path) || !File.Exists(action.Path)) { results.Add(new FamilyActionResult(verb, action.Path, "error", "path must be an existing .rfa file.")); break; }
                        if (dryRun) { results.Add(new FamilyActionResult(verb, action.Path, "would_apply", null)); break; }
                        results.Add(document.LoadFamily(action.Path!, new NestedLoadOptions(), out Family _) ? new FamilyActionResult(verb, action.Path, "applied", null) : new FamilyActionResult(verb, action.Path, "error", "Revit did not load the family (already loaded or incompatible)."));
                        break;
                    case "place":
                    {
                        var symbol = FamilyToolSupport.Collect<FamilySymbol>(document).FirstOrDefault(s =>
                            string.Equals(s.FamilyName, action.FamilyName?.Trim(), StringComparison.Ordinal) &&
                            (string.IsNullOrWhiteSpace(action.TypeName) || string.Equals(s.Name, action.TypeName.Trim(), StringComparison.Ordinal)));
                        if (symbol == null) { results.Add(new FamilyActionResult(verb, action.FamilyName, "error", "Nested family type not found in this family; load it first.")); break; }
                        if (dryRun) { results.Add(new FamilyActionResult(verb, action.FamilyName, "would_apply", null)); break; }
                        if (!symbol.IsActive) symbol.Activate();
                        var point = new XYZ((action.XMm ?? 0) / FamilyToolSupport.FeetToMm, (action.YMm ?? 0) / FamilyToolSupport.FeetToMm, (action.ZMm ?? 0) / FamilyToolSupport.FeetToMm);
                        var instance = document.FamilyCreate.NewFamilyInstance(point, symbol, StructuralType.NonStructural);
                        results.Add(new FamilyActionResult(verb, instance.Id.ToString(), "applied", null));
                        break;
                    }
                    case "delete":
                        if (!action.ElementId.HasValue || document.GetElement(FamilyToolSupport.ElementIdFrom(action.ElementId.Value)) is not FamilyInstance) { results.Add(new FamilyActionResult(verb, action.ElementId?.ToString(), "error", "Nested instance not found.")); break; }
                        if (!dryRun) document.Delete(FamilyToolSupport.ElementIdFrom(action.ElementId.Value));
                        results.Add(new FamilyActionResult(verb, action.ElementId.ToString(), dryRun ? "would_apply" : "applied", null));
                        break;
                    case "list": break;
                    default: results.Add(new FamilyActionResult(verb, null, "error", "Unknown action. Use list, load, place or delete.")); break;
                }
            }
            catch (Exception exception) { results.Add(new FamilyActionResult(verb, action.FamilyName ?? action.Path, "error", exception.Message)); }
            if (results.Count > 0 && results[^1].Status == "error" && !args.ContinueOnError) break;
        }

        var failed = results.Count(r => r.Status == "error");
        var nested = new
        {
            symbols = FamilyToolSupport.Collect<FamilySymbol>(document).Take(200).Select(s => new { id = FamilyToolSupport.IdOf(s.Id), family = s.FamilyName, type = s.Name }).ToArray(),
            instances = FamilyToolSupport.Collect<FamilyInstance>(document).Take(200).Select(i => new { id = FamilyToolSupport.IdOf(i.Id), family = i.Symbol?.FamilyName, type = i.Symbol?.Name }).ToArray()
        };
        if (dryRun) return RevitInspectionTools.Success(Id, $"Previewed {results.Count} action(s): {failed} would fail.", new { dryRun = true, results = FamilyEditSupport.Summarize(results), nested });
        if (failed > 0 && !args.ContinueOnError)
        {
            transaction.RollBack();
            var response = BridgeResponse.Failure(Id, "FAMILY_EDIT_FAILED", "An action failed; the whole batch was rolled back.");
            response.Data = new { rolledBack = true, results = FamilyEditSupport.Summarize(results) };
            return response;
        }
        if (transaction.GetStatus() == TransactionStatus.Started) { transaction.Commit(); FamilySessionStore.Touch(session, Id); }
        return RevitInspectionTools.Success(Id, $"{results.Count - failed} of {results.Count} action(s) applied.", new { familyName = session.FamilyName, familyRevision = session.FamilyRevision, dryRun = false, results = FamilyEditSupport.Summarize(results), nested });
    }

    private BridgeResponse Consolidate(FamilyBuildArguments args, bool dryRun)
    {
        var target = FamilyToolSupport.RequireSession(Id, args.TargetSessionId, out var failure);
        if (target == null) return failure!;
        var stale = FamilyEditSupport.CheckRevision(Id, target, args.ExpectedFamilyRevision);
        if (stale != null) return stale;
        var sourceIds = (args.SourceSessionIds ?? Array.Empty<string>()).Distinct().ToList();
        if (sourceIds.Count == 0) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "sourceSessionIds is required (family sessions to copy forms from).");
        if (sourceIds.Contains(target.Id)) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "The target session cannot also be a source.");

        var plan = new List<(FamilySession session, List<ElementId> ids)>();
        foreach (var sourceId in sourceIds)
        {
            var source = FamilyToolSupport.RequireSession(Id, sourceId, out var sourceFailure);
            if (source == null) return sourceFailure!;
            var ids = FamilyToolSupport.Forms(source.Document).Select(f => f.Id).ToList();
            if (args.IncludeNested ?? true) ids.AddRange(FamilyToolSupport.Collect<FamilyInstance>(source.Document).Select(i => i.Id));
            plan.Add((source, ids));
        }
        var summary = plan.Select(p => new { familySessionId = p.session.Id, family = p.session.FamilyName, forms = p.ids.Count }).ToArray();
        if (dryRun) return RevitInspectionTools.Success(Id, $"Would copy {plan.Sum(p => p.ids.Count)} form(s) from {plan.Count} family session(s).", new { dryRun = true, sources = summary });

        var offset = new XYZ((args.OffsetXMm ?? 0) / FamilyToolSupport.FeetToMm, (args.OffsetYMm ?? 0) / FamilyToolSupport.FeetToMm, (args.OffsetZMm ?? 0) / FamilyToolSupport.FeetToMm);
        using var transaction = new Transaction(target.Document, "Modularis MCP - Consolidate families");
        if (transaction.Start() != TransactionStatus.Started) return BridgeResponse.Failure(Id, "TRANSACTION_FAILED", "Could not start a transaction on the target family document.");
        var copied = new List<object>();
        var copyWarnings = new List<string>();
        try
        {
            foreach (var (session, ids) in plan)
            {
                if (args.IncludeParameters ?? true) CopyParameters(session.Document, target.Document, copyWarnings);
                if (args.IncludeTypes ?? true) CopyTypes(session.Document, target.Document, copyWarnings);
                if (ids.Count == 0) { copied.Add(new { familySessionId = session.Id, copied = 0 }); continue; }
                var created = ElementTransformUtils.CopyElements(session.Document, ids, target.Document, Transform.CreateTranslation(offset), new CopyPasteOptions());
                copied.Add(new { familySessionId = session.Id, copied = created.Count });
            }
        }
        catch (Exception exception)
        {
            transaction.RollBack();
            var response = BridgeResponse.Failure(Id, "FAMILY_EDIT_FAILED", $"Copy failed and the target was left unchanged: {exception.Message}");
            return response;
        }
        transaction.Commit();
        FamilySessionStore.Touch(target, Id);
        return RevitInspectionTools.Success(Id, $"Copied forms from {plan.Count} family session(s) into '{target.FamilyName}'.", new
        {
            targetFamilySessionId = target.Id, familyRevision = target.FamilyRevision, dryRun = false, sources = copied,
            warnings = copyWarnings,
            note = "Forms were copied as separate elements; use family_geometry merge_family_forms to combine them. Form-to-parameter bindings, dimensions and alignments are not copied; recreate them with family_geometry constrain_family_geometry."
        });
    }

    private static void CopyParameters(Document source, Document target, List<string> warnings)
    {
        var sourceManager = source.FamilyManager; var targetManager = target.FamilyManager;
        var added = new List<(FamilyParameter source, FamilyParameter target)>();
        foreach (FamilyParameter sp in sourceManager.Parameters)
        {
            var definition = sp.Definition;
            if (definition == null) continue;
            if (definition is InternalDefinition internalDefinition && internalDefinition.BuiltInParameter != BuiltInParameter.INVALID) continue;
            if (FamilyEditSupport.FindParameter(targetManager, definition.Name) != null) continue;
            if (sp.IsShared) { warnings.Add($"Shared parameter '{definition.Name}' was not copied; add it from the shared parameter file."); continue; }
            if (sp.IsReporting) { warnings.Add($"Reporting parameter '{definition.Name}' was not copied."); continue; }
            try { added.Add((sp, targetManager.AddParameter(definition.Name, definition.GetGroupTypeId(), definition.GetDataType(), sp.IsInstance))); }
            catch (Exception exception) { warnings.Add($"Parameter '{definition.Name}' was not copied: {exception.Message}"); }
        }
        foreach (var (sp, tp) in added)
        {
            if (!sp.IsDeterminedByFormula || string.IsNullOrWhiteSpace(sp.Formula) || !tp.CanAssignFormula) continue;
            try { targetManager.SetFormula(tp, sp.Formula); }
            catch (Exception exception) { warnings.Add($"Formula of '{tp.Definition.Name}' was not copied: {exception.Message}"); }
        }
    }

    private static void CopyTypes(Document source, Document target, List<string> warnings)
    {
        var targetManager = target.FamilyManager;
        var mapped = new List<(FamilyParameter source, FamilyParameter target)>();
        foreach (FamilyParameter sp in source.FamilyManager.Parameters)
        {
            if (sp.Definition == null || sp.IsInstance || sp.IsDeterminedByFormula || sp.IsReporting) continue;
            var tp = FamilyEditSupport.FindParameter(targetManager, sp.Definition.Name);
            if (tp != null && !tp.IsInstance && !tp.IsDeterminedByFormula && !tp.IsReporting && tp.StorageType == sp.StorageType) mapped.Add((sp, tp));
        }
        foreach (var sourceType in FamilyToolSupport.Types(source))
        {
            if (string.IsNullOrWhiteSpace(sourceType.Name) || FamilyEditSupport.FindType(targetManager, sourceType.Name) != null) continue;
            try
            {
                var created = targetManager.NewType(sourceType.Name);
                if (!FamilyEditSupport.TryUseType(targetManager, created, out var error)) { warnings.Add($"Type '{sourceType.Name}' was created but its values were not copied: {error}"); continue; }
                foreach (var (sp, tp) in mapped)
                {
                    try
                    {
                        switch (sp.StorageType)
                        {
                            case StorageType.Double: { var v = sourceType.AsDouble(sp); if (v.HasValue) targetManager.Set(tp, v.Value); break; }
                            case StorageType.Integer: { var v = sourceType.AsInteger(sp); if (v.HasValue) targetManager.Set(tp, v.Value); break; }
                            case StorageType.String: { var v = sourceType.AsString(sp); if (v != null) targetManager.Set(tp, v); break; }
                        }
                    }
                    catch { }
                }
            }
            catch (Exception exception) { warnings.Add($"Type '{sourceType.Name}' was not copied: {exception.Message}"); }
        }
    }

    // ---- batch_process_families ----
    private static readonly Dictionary<string, IMcpRevitTool> BatchTools = new IMcpRevitTool[]
    {
        new FamilyInspectTool(), new FamilyValidateTool(), new FamilyParametersTool(), new FamilyTypesTool(), new FamilyGeometryTool()
    }.ToDictionary(t => t.Id, StringComparer.OrdinalIgnoreCase);

    private BridgeResponse Batch(UIApplication application, FamilyBuildArguments args, bool dryRun)
    {
        var paths = (args.Paths ?? Array.Empty<string>()).Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var sessionIds = (args.FamilySessionIds ?? Array.Empty<string>()).Distinct().ToList();
        var countError = Modularis.Revit.Mcp.Core.Families.FamilyBatchRules.ValidateCount(paths.Count + sessionIds.Count);
        if (countError != null) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", countError);
        if (args.Steps == null || args.Steps.Length == 0) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "steps is required: each step has tool and arguments.");
        var then = (args.Then ?? "none").Trim().ToLowerInvariant();
        var thenError = Modularis.Revit.Mcp.Core.Families.FamilyBatchRules.ValidateThen(then);
        if (thenError != null) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", thenError);
        foreach (var step in args.Steps)
            if (string.IsNullOrWhiteSpace(step.Tool) || !BatchTools.ContainsKey(step.Tool!.Trim()))
                return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", $"Step tool '{step.Tool}' is not allowed. Use: {string.Join(", ", BatchTools.Keys)}.");

        var keepOpen = args.KeepOpen ?? true;
        var rows = new List<object>();
        var warnings = new List<string>();
        var succeeded = 0;

        var targets = new List<(string label, FamilySession? session, string? error, bool openedHere)>();
        foreach (var id in sessionIds)
        {
            var existing = FamilySessionStore.Find(id);
            if (existing == null) targets.Add((id, null, "Family session is not open.", false));
            else targets.Add((existing.FamilyName, existing, null, false));
        }
        foreach (var path in paths)
        {
            if (!path.EndsWith(".rfa", StringComparison.OrdinalIgnoreCase) || !File.Exists(path)) { targets.Add((path, null, "Not an existing .rfa file.", false)); continue; }
            var existing = FamilySessionStore.FindByPath(path);
            if (existing != null) { targets.Add((existing.FamilyName, existing, null, false)); continue; }
            try
            {
                var opened = application.Application.OpenDocumentFile(path);
                if (!opened.IsFamilyDocument) { try { opened.Close(false); } catch { } targets.Add((path, null, "Not a family document.", false)); continue; }
                targets.Add((Path.GetFileNameWithoutExtension(path), FamilySessionStore.Add(opened, "file", null, Path.GetFileNameWithoutExtension(path), path, true, string.Empty), null, true));
            }
            catch (Exception exception) { targets.Add((path, null, exception.Message, false)); }
        }

        foreach (var (label, session, error, openedHere) in targets)
        {
            if (session == null) { rows.Add(new { family = label, status = "error", message = error }); continue; }
            var stepRows = new List<object>();
            var allOk = true;
            foreach (var step in args.Steps)
            {
                var tool = BatchTools[step.Tool!.Trim()];
                var node = step.Arguments != null ? JsonSerializer.SerializeToNode(step.Arguments) as JsonObject ?? new JsonObject() : new JsonObject();
                node["familySessionId"] = session.Id;
                node.Remove("expectedFamilyRevision");
                var stepRequest = new BridgeRequest { ToolId = tool.Id, ArgumentsJson = node.ToJsonString(), Execution = new McpExecutionOptions { DryRun = dryRun } };
                BridgeResponse response;
                try { response = tool.Execute(application, stepRequest); }
                catch (Exception exception) { response = BridgeResponse.Failure(tool.Id, "STEP_FAILED", exception.Message); }
                stepRows.Add(new { tool = tool.Id, success = response.Success, summary = response.Summary, data = args.IncludeStepData ? response.Data : null });
                if (!response.Success) { allOk = false; break; }
            }
            string status = allOk ? (dryRun ? "previewed" : "processed") : "failed";
            string? saveMessage = null;
            if (allOk && !dryRun && then == "save")
            {
                try
                {
                    if (string.IsNullOrEmpty(session.Document.PathName)) { status = "processed_not_saved"; saveMessage = "The family has no file path, so it was not saved."; }
                    else { session.Document.Save(); status = "saved"; }
                }
                catch (Exception exception) { status = "processed_not_saved"; saveMessage = exception.Message; }
            }
            if (allOk) succeeded++;
            rows.Add(new { family = label, familySessionId = session.Id, status, message = saveMessage, steps = stepRows });
            if (!keepOpen && openedHere && session.OwnsDocument)
            {
                try { session.Document.Close(false); FamilySessionStore.Remove(session.Id); }
                catch (Exception exception) { warnings.Add($"Session '{session.Id}' could not be closed: {exception.Message}"); }
            }
        }
        if (!keepOpen && then == "none" && !dryRun) warnings.Add("keepOpen=false with then=none: opened families were closed and their edits discarded.");
        var summary = $"{succeeded} of {targets.Count} family(ies) {(dryRun ? "previewed" : "processed")}.";
        return RevitInspectionTools.Success(Id, summary, new { dryRun, then, families = rows }, warnings);
    }

    private sealed class NestedLoadOptions : IFamilyLoadOptions
    {
        public bool OnFamilyFound(bool familyInUse, out bool overwriteParameterValues) { overwriteParameterValues = false; return true; }
        public bool OnSharedFamilyFound(Family sharedFamily, bool familyInUse, out FamilySource source, out bool overwriteParameterValues)
        { source = FamilySource.Family; overwriteParameterValues = false; return true; }
    }



}
