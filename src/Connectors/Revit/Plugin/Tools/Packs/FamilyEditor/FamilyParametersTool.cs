using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Modularis.Revit.Mcp.Tools;

/// <summary>
/// family_parameters: manage_family_parameters. Applies a list of actions (add, delete, rename, set_formula,
/// set_value, set_instance) to a family session in one transaction on the family document.
/// </summary>
public sealed class FamilyParametersTool : IMcpRevitTool
{
    public string Id => McpProtocol.FamilyParametersToolId;
    public string Description => McpProtocol.FamilyParametersDescription;
 // edits a background family document, never the project

    private static readonly string[] Actions = { "add", "delete", "rename", "set_formula", "set_value", "set_instance" };

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var args = FamilyToolSupport.Read<FamilyParametersArguments>(request);
        if (!string.Equals(args.Operation?.Trim(), "manage_family_parameters", StringComparison.OrdinalIgnoreCase))
            return FamilyToolSupport.BadOperation(Id, args.Operation, "manage_family_parameters");
        var session = FamilyToolSupport.RequireSession(Id, args.FamilySessionId, out var failure);
        if (session == null) return failure!;
        var stale = FamilyEditSupport.CheckRevision(Id, session, args.ExpectedFamilyRevision);
        if (stale != null) return stale;
        if (args.Actions == null || args.Actions.Length == 0)
            return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", $"actions is required. Each action is one of: {string.Join(", ", Actions)}.");
        if (args.Actions.Length > 200)
            return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "At most 200 actions per call.");

        var dryRun = FamilyEditSupport.IsDryRun(request);
        var document = session.Document;
        var results = new List<FamilyActionResult>();

        if (dryRun)
        {
            foreach (var action in args.Actions) results.Add(Preview(document, action));
            var wouldFail = results.Count(r => r.Status == "error");
            return RevitInspectionTools.Success(Id, $"Previewed {results.Count} action(s): {wouldFail} would fail.", new
            {
                familyName = session.FamilyName, familyRevision = session.FamilyRevision, dryRun = true, results = FamilyEditSupport.Summarize(results)
            });
        }

        using var transaction = new Transaction(document, "Modularis MCP - Family parameters");
        if (transaction.Start() != TransactionStatus.Started)
            return BridgeResponse.Failure(Id, "TRANSACTION_FAILED", "Could not start a transaction on the family document.");
        FamilyType? originalType = null;
        try { originalType = document.FamilyManager.CurrentType; } catch { }

        foreach (var action in args.Actions)
        {
            FamilyActionResult result;
            try { result = Apply(application, document, action); }
            catch (Exception exception) { result = new FamilyActionResult(action.Action ?? string.Empty, action.Name, "error", exception.Message); }
            results.Add(result);
            if (result.Status == "error" && !args.ContinueOnError) break;
        }

        var failed = results.Count(r => r.Status == "error");
        if (originalType != null) { FamilyEditSupport.TryUseType(document.FamilyManager, originalType, out _); }
        if (failed > 0 && !args.ContinueOnError)
        {
            transaction.RollBack();
            var response = BridgeResponse.Failure(Id, "FAMILY_EDIT_FAILED", $"Action {results.Count} of {args.Actions.Length} failed; the whole batch was rolled back.");
            response.Data = new { familyName = session.FamilyName, familyRevision = session.FamilyRevision, rolledBack = true, results = FamilyEditSupport.Summarize(results) };
            return response;
        }

        transaction.Commit();
        FamilySessionStore.Touch(session, Id);
        return RevitInspectionTools.Success(Id, $"Applied {results.Count - failed} of {args.Actions.Length} action(s).", new
        {
            familyName = session.FamilyName, familyRevision = session.FamilyRevision, dryRun = false, results = FamilyEditSupport.Summarize(results)
        });
    }

    private static FamilyActionResult Preview(Document document, FamilyParameterAction action)
    {
        var manager = document.FamilyManager;
        var verb = (action.Action ?? string.Empty).Trim().ToLowerInvariant();
        var existing = FamilyEditSupport.FindParameter(manager, action.Name);
        if (!Actions.Contains(verb)) return new FamilyActionResult(verb, action.Name, "error", $"Unknown action. Use one of: {string.Join(", ", Actions)}.");
        if (string.IsNullOrWhiteSpace(action.Name)) return new FamilyActionResult(verb, action.Name, "error", "name is required.");
        switch (verb)
        {
            case "add":
                if (existing != null) return new FamilyActionResult(verb, action.Name, "error", "A parameter with this name already exists.");
                if (!action.Shared && FamilyEditSupport.ParseDataType(action.DataType) == null)
                    return new FamilyActionResult(verb, action.Name, "error", "dataType is required (length, area, volume, angle, number, integer, text, url, yesno, material, or a spec type id).");
                return new FamilyActionResult(verb, action.Name, "would_apply", null);
            case "rename":
                if (existing == null) return Missing(verb, action);
                if (string.IsNullOrWhiteSpace(action.NewName)) return new FamilyActionResult(verb, action.Name, "error", "newName is required.");
                if (FamilyEditSupport.FindParameter(manager, action.NewName) != null) return new FamilyActionResult(verb, action.Name, "error", "newName already exists.");
                return new FamilyActionResult(verb, action.Name, "would_apply", null);
            case "set_formula":
                if (existing == null) return Missing(verb, action);
                if (!existing.CanAssignFormula) return new FamilyActionResult(verb, action.Name, "error", "This parameter cannot take a formula.");
                return new FamilyActionResult(verb, action.Name, "would_apply", null);
            case "set_value":
                if (existing == null) return Missing(verb, action);
                if (existing.IsDeterminedByFormula) return new FamilyActionResult(verb, action.Name, "error", "The parameter is driven by a formula; clear the formula first.");
                if (!string.IsNullOrWhiteSpace(action.Type) && FamilyEditSupport.FindType(manager, action.Type) == null)
                    return new FamilyActionResult(verb, action.Name, "error", $"Type '{action.Type}' does not exist.");
                return new FamilyActionResult(verb, action.Name, "would_apply", null);
            default: // delete, set_instance
                return existing == null ? Missing(verb, action) : new FamilyActionResult(verb, action.Name, "would_apply", null);
        }
    }

    private static FamilyActionResult Missing(string verb, FamilyParameterAction action) => new(verb, action.Name, "error", "Parameter not found.");

    private static FamilyActionResult Apply(UIApplication application, Document document, FamilyParameterAction action)
    {
        var manager = document.FamilyManager;
        var verb = (action.Action ?? string.Empty).Trim().ToLowerInvariant();
        var preview = Preview(document, action);
        if (preview.Status == "error") return preview;
        var parameter = FamilyEditSupport.FindParameter(manager, action.Name);

        switch (verb)
        {
            case "add":
                if (action.Shared)
                {
                    var definition = FindSharedDefinition(application, action.Name!, action.SharedGroup, out var sharedError);
                    if (definition == null) return new FamilyActionResult(verb, action.Name, "error", sharedError);
                    manager.AddParameter(definition, FamilyEditSupport.ParseGroup(action.Group), action.IsInstance);
                }
                else
                {
                    manager.AddParameter(action.Name!.Trim(), FamilyEditSupport.ParseGroup(action.Group), FamilyEditSupport.ParseDataType(action.DataType)!, action.IsInstance);
                }
                if (!string.IsNullOrWhiteSpace(action.Formula))
                {
                    var created = FamilyEditSupport.FindParameter(manager, action.Name);
                    if (created != null && manager.CurrentType != null) manager.SetFormula(created, action.Formula);
                }
                return new FamilyActionResult(verb, action.Name, "ok", null);
            case "delete":
                manager.RemoveParameter(parameter!);
                return new FamilyActionResult(verb, action.Name, "ok", null);
            case "rename":
                manager.RenameParameter(parameter!, action.NewName!.Trim());
                return new FamilyActionResult(verb, action.Name, "ok", $"Renamed to '{action.NewName!.Trim()}'.");
            case "set_formula":
                if (manager.CurrentType == null) return new FamilyActionResult(verb, action.Name, "error", "The family has no current type; create a type first.");
                manager.SetFormula(parameter!, string.IsNullOrWhiteSpace(action.Formula) ? null : action.Formula);
                return new FamilyActionResult(verb, action.Name, "ok", string.IsNullOrWhiteSpace(action.Formula) ? "Formula cleared." : null);
            case "set_value":
                if (!string.IsNullOrWhiteSpace(action.Type))
                {
                    var type = FamilyEditSupport.FindType(manager, action.Type)!;
                    if (!FamilyEditSupport.TryUseType(manager, type, out var typeError)) return new FamilyActionResult(verb, action.Name, "error", typeError);
                }
                else if (manager.CurrentType == null)
                {
                    return new FamilyActionResult(verb, action.Name, "error", "The family has no current type; create a type first.");
                }
                return FamilyEditSupport.TrySetValue(document, parameter!, action.Value, out var valueError)
                    ? new FamilyActionResult(verb, action.Name, "ok", null)
                    : new FamilyActionResult(verb, action.Name, "error", valueError);
            case "set_instance":
                if (action.IsInstance) manager.MakeInstance(parameter!); else manager.MakeType(parameter!);
                return new FamilyActionResult(verb, action.Name, "ok", action.IsInstance ? "Now an instance parameter." : "Now a type parameter.");
            default:
                return new FamilyActionResult(verb, action.Name, "error", "Unknown action.");
        }
    }

    private static ExternalDefinition? FindSharedDefinition(UIApplication application, string name, string? groupName, out string? error)
    {
        error = null;
        DefinitionFile? file = null;
        try { file = application.Application.OpenSharedParameterFile(); } catch { }
        if (file == null) { error = "No shared parameter file is set in Revit (Manage > Shared Parameters)."; return null; }
        foreach (DefinitionGroup group in file.Groups)
        {
            if (!string.IsNullOrWhiteSpace(groupName) && !string.Equals(group.Name, groupName.Trim(), StringComparison.Ordinal)) continue;
            foreach (Definition definition in group.Definitions)
                if (definition is ExternalDefinition external && string.Equals(external.Name, name.Trim(), StringComparison.Ordinal)) return external;
        }
        error = $"Shared parameter '{name}' was not found in the current shared parameter file.";
        return null;
    }


}
