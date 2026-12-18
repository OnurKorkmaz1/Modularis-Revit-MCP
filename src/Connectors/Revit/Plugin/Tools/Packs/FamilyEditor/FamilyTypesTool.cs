using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Modularis.Revit.Mcp.Tools;

/// <summary>
/// family_types: manage_family_types (create, duplicate, rename, delete, set_values, import_rows) and
/// manage_size_tables (list, export, import, delete) on a family session.
/// </summary>
public sealed class FamilyTypesTool : IMcpRevitTool
{
    public string Id => McpProtocol.FamilyTypesToolId;
    public string Description => McpProtocol.FamilyTypesDescription;
 // edits a background family document, never the project

    private static readonly string[] TypeActions = { "create", "duplicate", "rename", "delete", "set_values", "import_rows" };
    private static readonly string[] SizeActions = { "list", "export", "import", "delete" };

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var args = FamilyToolSupport.Read<FamilyTypesArguments>(request);
        var operation = (args.Operation ?? string.Empty).Trim().ToLowerInvariant();
        if (operation is not ("manage_family_types" or "manage_size_tables"))
            return FamilyToolSupport.BadOperation(Id, args.Operation, "manage_family_types", "manage_size_tables");
        var session = FamilyToolSupport.RequireSession(Id, args.FamilySessionId, out var failure);
        if (session == null) return failure!;
        try
        {
            return operation == "manage_family_types" ? ManageTypes(session, args, request) : ManageSizeTables(session, args, request);
        }
        catch (Exception exception)
        {
            return BridgeResponse.Failure(Id, "FAMILY_TYPES_FAILED", exception.Message);
        }
    }

    // ---- manage_family_types ------------------------------------------------------------------

    private BridgeResponse ManageTypes(FamilySession session, FamilyTypesArguments args, BridgeRequest request)
    {
        var stale = FamilyEditSupport.CheckRevision(Id, session, args.ExpectedFamilyRevision);
        if (stale != null) return stale;
        if (args.Actions == null || args.Actions.Length == 0)
            return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", $"actions is required. Each action is one of: {string.Join(", ", TypeActions)}.");
        var rowCount = args.Actions.Sum(a => 1 + (a.Rows?.Length ?? 0));
        if (rowCount > 500) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "At most 500 actions and rows per call.");

        var document = session.Document;
        var manager = document.FamilyManager;
        var dryRun = FamilyEditSupport.IsDryRun(request);
        var results = new List<FamilyActionResult>();

        // Dry run: work on names only, tracking the types that would exist after each action.
        if (dryRun)
        {
            var names = new HashSet<string>(FamilyToolSupport.Types(document).Select(t => t.Name), StringComparer.Ordinal);
            foreach (var action in args.Actions) PreviewAction(manager, action, names, results);
            return RevitInspectionTools.Success(Id, $"Previewed {results.Count} action(s): {results.Count(r => r.Status == "error")} would fail.", new
            {
                familyName = session.FamilyName, familyRevision = session.FamilyRevision, dryRun = true, results = FamilyEditSupport.Summarize(results)
            });
        }

        using var transaction = new Transaction(document, "Modularis MCP - Family types");
        if (transaction.Start() != TransactionStatus.Started)
            return BridgeResponse.Failure(Id, "TRANSACTION_FAILED", "Could not start a transaction on the family document.");
        FamilyType? original = null;
        try { original = manager.CurrentType; } catch { }

        foreach (var action in args.Actions)
        {
            try { ApplyAction(document, action, results); }
            catch (Exception exception) { results.Add(new FamilyActionResult(action.Action ?? string.Empty, action.Name, "error", exception.Message)); }
            if (results.Any(r => r.Status == "error") && !args.ContinueOnError) break;
        }

        var failed = results.Count(r => r.Status == "error");
        if (failed > 0 && !args.ContinueOnError)
        {
            transaction.RollBack();
            var response = BridgeResponse.Failure(Id, "FAMILY_EDIT_FAILED", "An action failed; the whole batch was rolled back.");
            response.Data = new { familyName = session.FamilyName, familyRevision = session.FamilyRevision, rolledBack = true, results = FamilyEditSupport.Summarize(results) };
            return response;
        }

        if (original != null && FamilyEditSupport.FindType(manager, original.Name) is { } stillThere) FamilyEditSupport.TryUseType(manager, stillThere, out _);
        transaction.Commit();
        FamilySessionStore.Touch(session, Id);
        return RevitInspectionTools.Success(Id, $"Applied {results.Count - failed} of {results.Count} step(s); the family now has {FamilyToolSupport.Types(document).Count} type(s).", new
        {
            familyName = session.FamilyName, familyRevision = session.FamilyRevision, dryRun = false, results = FamilyEditSupport.Summarize(results)
        });
    }

    private static void PreviewAction(FamilyManager manager, FamilyTypeAction action, HashSet<string> names, List<FamilyActionResult> results)
    {
        var verb = (action.Action ?? string.Empty).Trim().ToLowerInvariant();
        FamilyActionResult Err(string message, string? rowName = null) => new(verb, rowName ?? action.Name, "error", message);
        if (!TypeActions.Contains(verb)) { results.Add(Err($"Unknown action. Use one of: {string.Join(", ", TypeActions)}.")); return; }

        if (verb == "import_rows")
        {
            if (action.Rows == null || action.Rows.Length == 0) { results.Add(Err("rows is required.")); return; }
            foreach (var row in action.Rows)
            {
                if (string.IsNullOrWhiteSpace(row.Name)) { results.Add(Err("A row has no name.", row.Name)); continue; }
                var bad = UnknownParameters(manager, row.Values);
                if (bad.Length > 0) { results.Add(Err($"Unknown parameter(s): {string.Join(", ", bad)}.", row.Name)); continue; }
                names.Add(row.Name.Trim());
                results.Add(new FamilyActionResult("import_row", row.Name, "would_apply", null));
            }
            return;
        }

        if (string.IsNullOrWhiteSpace(action.Name)) { results.Add(Err("name is required.")); return; }
        var name = action.Name.Trim();
        switch (verb)
        {
            case "create":
            case "duplicate":
                if (names.Contains(name)) { results.Add(Err("A type with this name already exists.")); return; }
                if (verb == "duplicate" && (string.IsNullOrWhiteSpace(action.CopyFrom) || !names.Contains(action.CopyFrom.Trim()))) { results.Add(Err("copyFrom must name an existing type.")); return; }
                var unknown = UnknownParameters(manager, action.Values);
                if (unknown.Length > 0) { results.Add(Err($"Unknown parameter(s): {string.Join(", ", unknown)}.")); return; }
                names.Add(name);
                break;
            case "rename":
                if (!names.Contains(name)) { results.Add(Err("Type not found.")); return; }
                if (string.IsNullOrWhiteSpace(action.NewName)) { results.Add(Err("newName is required.")); return; }
                if (names.Contains(action.NewName.Trim())) { results.Add(Err("newName already exists.")); return; }
                names.Remove(name); names.Add(action.NewName.Trim());
                break;
            case "delete":
                if (!names.Contains(name)) { results.Add(Err("Type not found.")); return; }
                if (names.Count <= 1) { results.Add(Err("A family must keep at least one type.")); return; }
                names.Remove(name);
                break;
            case "set_values":
                if (!names.Contains(name)) { results.Add(Err("Type not found.")); return; }
                var missing = UnknownParameters(manager, action.Values);
                if (missing.Length > 0) { results.Add(Err($"Unknown parameter(s): {string.Join(", ", missing)}.")); return; }
                break;
        }
        results.Add(new FamilyActionResult(verb, name, "would_apply", null));
    }

    private static string[] UnknownParameters(FamilyManager manager, Dictionary<string, string>? values) =>
        values == null ? Array.Empty<string>() : values.Keys.Where(k => FamilyEditSupport.FindParameter(manager, k) == null).ToArray();

    private static void ApplyAction(Document document, FamilyTypeAction action, List<FamilyActionResult> results)
    {
        var manager = document.FamilyManager;
        var verb = (action.Action ?? string.Empty).Trim().ToLowerInvariant();
        var preview = new List<FamilyActionResult>();
        var names = new HashSet<string>(FamilyToolSupport.Types(document).Select(t => t.Name), StringComparer.Ordinal);
        PreviewAction(manager, action, names, preview);
        if (preview.Any(r => r.Status == "error")) { results.AddRange(preview.Where(r => r.Status == "error")); return; }

        if (verb == "import_rows")
        {
            foreach (var row in action.Rows!)
            {
                var name = row.Name!.Trim();
                var existing = FamilyEditSupport.FindType(manager, name);
                if (existing == null) existing = manager.NewType(name);
                results.Add(SetValues(document, existing, row.Values, "import_row", name));
            }
            return;
        }

        var typeName = action.Name!.Trim();
        switch (verb)
        {
            case "create":
            case "duplicate":
            {
                var source = verb == "duplicate" ? FamilyEditSupport.FindType(manager, action.CopyFrom) : null;
                var created = manager.NewType(typeName);
                if (source != null) FamilyEditSupport.CopyTypeValues(manager, source, FamilyToolSupport.Parameters(document));
                results.Add(action.Values is { Count: > 0 } ? SetValues(document, created, action.Values, verb, typeName) : new FamilyActionResult(verb, typeName, "ok", null));
                break;
            }
            case "rename":
            {
                var type = FamilyEditSupport.FindType(manager, typeName)!;
                if (!FamilyEditSupport.TryUseType(manager, type, out var error)) { results.Add(new FamilyActionResult(verb, typeName, "error", error)); break; }
                manager.RenameCurrentType(action.NewName!.Trim());
                results.Add(new FamilyActionResult(verb, typeName, "ok", $"Renamed to '{action.NewName!.Trim()}'."));
                break;
            }
            case "delete":
            {
                var type = FamilyEditSupport.FindType(manager, typeName)!;
                if (!FamilyEditSupport.TryUseType(manager, type, out var error)) { results.Add(new FamilyActionResult(verb, typeName, "error", error)); break; }
                manager.DeleteCurrentType();
                results.Add(new FamilyActionResult(verb, typeName, "ok", null));
                break;
            }
            case "set_values":
                results.Add(SetValues(document, FamilyEditSupport.FindType(manager, typeName)!, action.Values, verb, typeName));
                break;
        }
    }

    private static FamilyActionResult SetValues(Document document, FamilyType type, Dictionary<string, string>? values, string verb, string typeName)
    {
        var manager = document.FamilyManager;
        if (!FamilyEditSupport.TryUseType(manager, type, out var typeError)) return new FamilyActionResult(verb, typeName, "error", typeError);
        if (values == null || values.Count == 0) return new FamilyActionResult(verb, typeName, "ok", null);
        var problems = new List<string>();
        foreach (var pair in values)
        {
            var parameter = FamilyEditSupport.FindParameter(manager, pair.Key);
            if (parameter == null) { problems.Add($"{pair.Key}: not found"); continue; }
            if (parameter.IsDeterminedByFormula) { problems.Add($"{pair.Key}: driven by a formula"); continue; }
            if (!FamilyEditSupport.TrySetValue(document, parameter, pair.Value, out var error)) problems.Add($"{pair.Key}: {error}");
        }
        return problems.Count == 0
            ? new FamilyActionResult(verb, typeName, "ok", null)
            : new FamilyActionResult(verb, typeName, "error", string.Join("; ", problems));
    }

    // ---- manage_size_tables -------------------------------------------------------------------

    private BridgeResponse ManageSizeTables(FamilySession session, FamilyTypesArguments args, BridgeRequest request)
    {
        var action = (args.Action ?? string.Empty).Trim().ToLowerInvariant();
        if (!SizeActions.Contains(action))
            return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", $"action is required: {string.Join(", ", SizeActions)}.");
        var document = session.Document;
        var familyId = document.OwnerFamily.Id;
        var manager = FamilySizeTableManager.GetFamilySizeTableManager(document, familyId);

        if (action == "list")
        {
            var tables = new List<object>();
            if (manager != null)
            {
                foreach (var name in manager.GetAllSizeTableNames())
                {
                    int? rows = null, columns = null;
                    try { var table = manager.GetSizeTable(name); rows = table.NumberOfRows; columns = table.NumberOfColumns; } catch { }
                    tables.Add(new { name, rows, columns });
                }
            }
            return RevitInspectionTools.Success(Id, $"{tables.Count} size table(s).", new { familyName = session.FamilyName, tables });
        }

        var stale = FamilyEditSupport.CheckRevision(Id, session, args.ExpectedFamilyRevision);
        if (stale != null) return stale;
        var dryRun = FamilyEditSupport.IsDryRun(request);

        switch (action)
        {
            case "export":
            {
                if (manager == null) return BridgeResponse.Failure(Id, "NO_SIZE_TABLES", "The family has no size tables.");
                if (string.IsNullOrWhiteSpace(args.TableName) || string.IsNullOrWhiteSpace(args.Path))
                    return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "tableName and path (a .csv file) are required.");
                if (dryRun) return RevitInspectionTools.Success(Id, "Export previewed.", new { tableName = args.TableName, path = args.Path, dryRun = true });
                var directory = Path.GetDirectoryName(args.Path!.Trim());
                if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                var exported = manager.ExportSizeTable(args.TableName!.Trim(), args.Path!.Trim());
                return exported
                    ? RevitInspectionTools.Success(Id, "Size table exported.", new { tableName = args.TableName, path = args.Path })
                    : BridgeResponse.Failure(Id, "EXPORT_FAILED", "Revit could not export the size table (check the name and path).");
            }
            case "import":
            {
                if (string.IsNullOrWhiteSpace(args.Path) || !File.Exists(args.Path.Trim()))
                    return BridgeResponse.Failure(Id, "FILE_NOT_FOUND", "path must point to an existing size table .csv file.");
                if (dryRun) return RevitInspectionTools.Success(Id, "Import previewed.", new { path = args.Path, dryRun = true });
                using var transaction = new Transaction(document, "Modularis MCP - Import size table");
                transaction.Start();
                if (manager == null)
                {
                    FamilySizeTableManager.CreateFamilySizeTableManager(document, familyId);
                    manager = FamilySizeTableManager.GetFamilySizeTableManager(document, familyId);
                    if (manager == null) { transaction.RollBack(); return BridgeResponse.Failure(Id, "SIZE_TABLE_FAILED", "Revit could not create a size table manager for this family."); }
                }
                var errorInfo = new FamilySizeTableErrorInfo();
                var ok = manager.ImportSizeTable(document, args.Path.Trim(), errorInfo);
                if (!ok)
                {
                    transaction.RollBack();
                    return BridgeResponse.Failure(Id, "IMPORT_FAILED", $"Revit rejected the size table: {errorInfo.FamilySizeTableErrorType}.");
                }
                transaction.Commit();
                FamilySessionStore.Touch(session, Id);
                return RevitInspectionTools.Success(Id, "Size table imported.", new { path = args.Path, familyRevision = session.FamilyRevision });
            }
            default: // delete
            {
                if (manager == null || string.IsNullOrWhiteSpace(args.TableName))
                    return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "tableName is required and the family must have size tables.");
                if (dryRun) return RevitInspectionTools.Success(Id, "Delete previewed.", new { tableName = args.TableName, dryRun = true });
                using var transaction = new Transaction(document, "Modularis MCP - Delete size table");
                transaction.Start();
                var removed = manager.RemoveSizeTable(args.TableName!.Trim());
                if (!removed) { transaction.RollBack(); return BridgeResponse.Failure(Id, "DELETE_FAILED", "Revit could not remove the size table."); }
                transaction.Commit();
                FamilySessionStore.Touch(session, Id);
                return RevitInspectionTools.Success(Id, "Size table removed.", new { tableName = args.TableName, familyRevision = session.FamilyRevision });
            }
        }
    }



}
