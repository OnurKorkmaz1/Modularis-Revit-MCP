using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Compatibility;
using Modularis.Revit.Mcp.Context;
using Modularis.Revit.Mcp.Contracts;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Modularis.Revit.Mcp.Tools;

/// <summary>
/// family_library: load_families, remove_families, rename_families, export_families.
/// These change the active project (or write files), so they run under the project write guard.
/// </summary>
public sealed class FamilyLibraryTool : IMcpRevitTool
{
    private static readonly Guid UnusedElementsRule = new("e8c63650-70b7-435a-9010-ec97660c1bda");
    private const string InvalidNameChars = Modularis.Revit.Mcp.Core.Families.FamilyNameRules.InvalidCharacters;

    public string Id => McpProtocol.FamilyLibraryToolId;
    public string Description => McpProtocol.FamilyLibraryDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var args = FamilyToolSupport.Read<FamilyLibraryArguments>(request);
        var project = application.ActiveUIDocument?.Document;
        if (project == null) return RevitInspectionTools.NoDocument(Id);
        if (project.IsFamilyDocument)
            return BridgeResponse.Failure(Id, "ACTIVE_DOCUMENT_IS_FAMILY", "The active document is a family; family_library works on the active project.");
        try
        {
            return (args.Operation ?? string.Empty).Trim().ToLowerInvariant() switch
            {
                "load_families" => Load(project, args, request),
                "remove_families" => Remove(project, args, request),
                "rename_families" => Rename(project, args, request),
                "export_families" => Export(project, args, request),
                _ => FamilyToolSupport.BadOperation(Id, args.Operation, "load_families", "remove_families", "rename_families", "export_families")
            };
        }
        catch (Exception exception)
        {
            return BridgeResponse.Failure(Id, "FAMILY_LIBRARY_FAILED", exception.Message);
        }
    }

    private static Dictionary<long, int> InstanceCounts(Document project)
    {
        var counts = new Dictionary<long, int>();
        foreach (var instance in FamilyToolSupport.Collect<FamilyInstance>(project))
        {
            var family = instance.Symbol?.Family;
            if (family == null) continue;
            var id = FamilyToolSupport.IdOf(family.Id);
            counts[id] = counts.TryGetValue(id, out var n) ? n + 1 : 1;
        }
        return counts;
    }

    // ---- load_families ------------------------------------------------------------------------

    private BridgeResponse Load(Document project, FamilyLibraryArguments args, BridgeRequest request)
    {
        if (args.Sources == null || args.Sources.Length == 0)
            return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "sources is required: each entry has familySessionId or path (.rfa).");
        if (args.Sources.Length > 100) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "At most 100 sources per call.");

        var projectId = McpDocumentIdentity.Create(project);
        var existing = new Dictionary<string, Family>(StringComparer.OrdinalIgnoreCase);
        foreach (var family in FamilyToolSupport.Collect<Family>(project)) existing[family.Name] = family;
        var counts = InstanceCounts(project);

        var plan = new List<LoadItem>();
        foreach (var source in args.Sources)
        {
            var item = new LoadItem { Source = source };
            if (!string.IsNullOrWhiteSpace(source.FamilySessionId))
            {
                var session = FamilySessionStore.Find(source.FamilySessionId);
                if (session == null) item.Error = $"Family session '{source.FamilySessionId}' is not open.";
                else if (session.ProjectDocumentId.Length > 0 && session.ProjectDocumentId != projectId) item.Error = "The session was opened from a different project than the active one.";
                else
                {
                    item.Session = session;
                    item.Name = session.FamilyName;
                    item.Category = session.Document.OwnerFamily?.FamilyCategory?.Name;
                    item.TypeNames = FamilyToolSupport.Types(session.Document).Select(t => t.Name).ToArray();
                }
            }
            else if (!string.IsNullOrWhiteSpace(source.Path))
            {
                var path = source.Path.Trim();
                if (!path.EndsWith(".rfa", StringComparison.OrdinalIgnoreCase) || !File.Exists(path)) item.Error = "path must be an existing .rfa file.";
                else { item.Path = path; item.Name = Path.GetFileNameWithoutExtension(path); }
            }
            else item.Error = "Each source needs familySessionId or path.";

            if (item.Error == null && item.Name != null && existing.TryGetValue(item.Name, out var found))
            {
                item.Existing = found;
                item.ExistingInstances = counts.TryGetValue(FamilyToolSupport.IdOf(found.Id), out var c) ? c : 0;
            }
            plan.Add(item);
        }

        var dryRun = request.Execution.DryRun;
        if (dryRun)
        {
            return RevitInspectionTools.Success(Id, $"Load previewed for {plan.Count} source(s).", new
            {
                dryRun = true,
                overwrite = args.Overwrite,
                overwriteParameterValues = args.OverwriteParameterValues,
                items = plan.Select(i => new
                {
                    name = i.Name,
                    source = i.Session != null ? "session" : i.Path != null ? "file" : null,
                    category = i.Category,
                    typeNames = i.TypeNames,
                    existsInProject = i.Existing != null,
                    existingInstances = i.ExistingInstances,
                    outcome = i.Error != null ? "error" : i.Existing != null && !args.Overwrite ? "skipped_exists" : i.Existing != null ? "would_overwrite" : "would_load",
                    error = i.Error
                }).ToArray()
            });
        }

        var results = new List<object>();
        var loaded = 0;
        foreach (var item in plan)
        {
            if (item.Error != null) { results.Add(new { name = item.Name, outcome = "error", message = item.Error }); continue; }
            if (item.Existing != null && !args.Overwrite) { results.Add(new { name = item.Name, outcome = "skipped_exists", familyId = FamilyToolSupport.IdOf(item.Existing.Id) }); continue; }
            try
            {
                var options = new LoadOptions(args.Overwrite, args.OverwriteParameterValues);
                Family? family = null;
                if (item.Session != null) family = item.Session.Document.LoadFamily(project, options);
                else project.LoadFamily(item.Path!, options, out family);
                if (family == null)
                {
                    string reason;
                    if (options.ExistingFound && !args.Overwrite)
                        reason = $"A family with the same name already exists in the project{(options.ExistingInUse ? " and is in use" : string.Empty)}, and overwrite is false. Set overwrite to true to replace it.";
                    else if (options.ExistingFound)
                        reason = "Revit found the family in the project but declined to replace it.";
                    else
                        reason = "Revit returned no family and reported no name clash. Typical causes: the file was saved in a newer Revit version, belongs to an unsupported template or is damaged. Check that the file opens in this Revit version.";
                    results.Add(new { name = item.Name, outcome = "not_loaded", message = reason, existingFound = options.ExistingFound, existingInUse = options.ExistingInUse });
                    continue;
                }
                loaded++;
                results.Add(new { name = family.Name, outcome = item.Existing != null ? "overwritten" : "loaded", familyId = FamilyToolSupport.IdOf(family.Id), typeCount = family.GetFamilySymbolIds().Count });
            }
            catch (Exception exception)
            {
                results.Add(new { name = item.Name, outcome = "error", message = exception.Message });
            }
        }
        return RevitInspectionTools.Success(Id, $"Loaded {loaded} of {plan.Count} family(ies).", new { dryRun = false, results });
    }

    private sealed class LoadItem
    {
        public FamilyLoadSource Source { get; set; } = new();
        public FamilySession? Session { get; set; }
        public string? Path { get; set; }
        public string? Name { get; set; }
        public string? Category { get; set; }
        public string[]? TypeNames { get; set; }
        public Family? Existing { get; set; }
        public int ExistingInstances { get; set; }
        public string? Error { get; set; }
    }

    private sealed class LoadOptions : IFamilyLoadOptions
    {
        private readonly bool _overwrite;
        private readonly bool _overwriteValues;
        public LoadOptions(bool overwrite, bool overwriteValues) { _overwrite = overwrite; _overwriteValues = overwriteValues; }

        public bool ExistingFound { get; private set; }
        public bool ExistingInUse { get; private set; }

        public bool OnFamilyFound(bool familyInUse, out bool overwriteParameterValues)
        {
            ExistingFound = true;
            ExistingInUse = familyInUse;
            overwriteParameterValues = _overwriteValues;
            return _overwrite;
        }

        public bool OnSharedFamilyFound(Family sharedFamily, bool familyInUse, out FamilySource source, out bool overwriteParameterValues)
        {
            ExistingFound = true;
            ExistingInUse = familyInUse;
            source = FamilySource.Family;
            overwriteParameterValues = _overwriteValues;
            return _overwrite;
        }
    }

    // ---- remove_families ----------------------------------------------------------------------

    private BridgeResponse Remove(Document project, FamilyLibraryArguments args, BridgeRequest request)
    {
        var mode = (args.Mode ?? "ids").Trim().ToLowerInvariant();
        if (mode is not ("ids" or "unused")) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "mode must be ids or unused.");
        var counts = InstanceCounts(project);
        var warnings = new List<string>();
        List<Family> candidates;

        if (mode == "ids")
        {
            if (args.FamilyIds == null || args.FamilyIds.Length == 0) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "familyIds is required for mode=ids.");
            candidates = args.FamilyIds.Distinct().Select(id => project.GetElement(ElementIdCompat.FromInt64(id)) as Family).Where(f => f != null).Select(f => f!).ToList();
            var missing = args.FamilyIds.Distinct().Count() - candidates.Count;
            if (missing > 0) warnings.Add($"{missing} id(s) are not families in the active project and were ignored.");
        }
        else
        {
            HashSet<long> unusedTypeIds;
            try
            {
                var adviser = PerformanceAdviser.GetPerformanceAdviser();
                var messages = adviser.ExecuteRules(project, new List<PerformanceAdviserRuleId> { new PerformanceAdviserRuleId(UnusedElementsRule) });
                unusedTypeIds = messages.SelectMany(m => m.GetFailingElements()).Select(FamilyToolSupport.IdOf).ToHashSet();
            }
            catch (Exception exception)
            {
                return BridgeResponse.Failure(Id, "PURGE_RULE_FAILED", $"Revit's unused-elements rule could not run: {exception.Message}");
            }
            candidates = FamilyToolSupport.Collect<Family>(project)
                .Where(f => !f.IsInPlace)
                .Where(f => { var symbols = f.GetFamilySymbolIds(); return symbols.Count > 0 && symbols.All(s => unusedTypeIds.Contains(FamilyToolSupport.IdOf(s))); })
                .ToList();
            warnings.Add("mode=unused uses Revit's own 'unused families and types' rule, so families referenced by other types (profiles, balusters, tags) are not listed.");
        }

        if (!string.IsNullOrWhiteSpace(args.Category))
            candidates = candidates.Where(f => string.Equals(f.FamilyCategory?.Name, args.Category!.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();

        var rows = candidates.Select(f =>
        {
            var instances = counts.TryGetValue(FamilyToolSupport.IdOf(f.Id), out var c) ? c : 0;
            var skip = f.IsInPlace ? "in-place family" : instances > 0 && !args.DeleteInstances ? $"{instances} placed instance(s); pass deleteInstances=true to delete them too" : null;
            return new { family = f, id = FamilyToolSupport.IdOf(f.Id), name = f.Name, category = f.FamilyCategory?.Name, typeCount = f.GetFamilySymbolIds().Count, instances, skip };
        }).ToList();

        if (request.Execution.DryRun)
            return RevitInspectionTools.Success(Id, $"{rows.Count(r => r.skip == null)} of {rows.Count} family(ies) would be removed.", new
            {
                dryRun = true,
                families = rows.Select(r => new { r.id, r.name, r.category, r.typeCount, r.instances, wouldRemove = r.skip == null, reason = r.skip }).ToArray()
            }, warnings);

        var removable = rows.Where(r => r.skip == null).ToList();
        var removed = new List<object>();
        using var transaction = new Transaction(project, "Modularis MCP - Remove families");
        transaction.Start();
        foreach (var row in removable)
        {
            try
            {
                project.Delete(row.family.Id);
                removed.Add(new { row.id, row.name, row.instances });
            }
            catch (Exception exception)
            {
                warnings.Add($"Could not remove '{row.name}': {exception.Message}");
            }
        }
        transaction.Commit();
        return RevitInspectionTools.Success(Id, $"Removed {removed.Count} family(ies).", new
        {
            dryRun = false,
            removed,
            skipped = rows.Where(r => r.skip != null).Select(r => new { r.id, r.name, reason = r.skip }).ToArray()
        }, warnings);
    }

    // ---- rename_families ----------------------------------------------------------------------

    private BridgeResponse Rename(Document project, FamilyLibraryArguments args, BridgeRequest request)
    {
        if (args.Renames == null || args.Renames.Length == 0)
            return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "renames is required: [{ elementId, newName }] for families or family types.");
        if (args.Renames.Length > 500) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "At most 500 renames per call.");

        var familyNames = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        foreach (var family in FamilyToolSupport.Collect<Family>(project)) familyNames[family.Name] = FamilyToolSupport.IdOf(family.Id);
        var plan = new List<(Element element, string oldName, string newName, string? error)>();

        foreach (var rename in args.Renames)
        {
            var element = project.GetElement(ElementIdCompat.FromInt64(rename.ElementId));
            var newName = (rename.NewName ?? string.Empty).Trim();
            string? error = null;
            if (element == null || (element is not Family && element is not FamilySymbol)) error = "elementId is not a family or family type.";
            else if (newName.Length == 0) error = "newName is empty.";
            else if (newName.IndexOfAny(InvalidNameChars.ToCharArray()) >= 0) error = $"newName contains a character Revit does not allow ({InvalidNameChars}).";
            else if (element is Family family)
            {
                if (familyNames.TryGetValue(newName, out var other) && other != FamilyToolSupport.IdOf(family.Id)) error = "Another family already has this name.";
            }
            else if (element is FamilySymbol symbol)
            {
                var clash = symbol.Family.GetFamilySymbolIds().Select(id => project.GetElement(id)).Any(e => e != null && e.Id != symbol.Id && string.Equals(e.Name, newName, StringComparison.OrdinalIgnoreCase));
                if (clash) error = "Another type of this family already has this name.";
            }
            plan.Add((element!, element?.Name ?? string.Empty, newName, error));
            if (error == null && element is Family renamed) { familyNames.Remove(element.Name); familyNames[newName] = FamilyToolSupport.IdOf(renamed.Id); }
        }

        var items = plan.Select(p => new
        {
            elementId = p.element == null ? (long?)null : FamilyToolSupport.IdOf(p.element.Id),
            kind = p.element is Family ? "family" : p.element is FamilySymbol ? "type" : null,
            from = p.oldName,
            to = p.newName,
            error = p.error
        }).ToArray();

        if (request.Execution.DryRun)
            return RevitInspectionTools.Success(Id, $"{plan.Count(p => p.error == null)} of {plan.Count} rename(s) would apply.", new { dryRun = true, items });
        if (plan.Any(p => p.error != null))
            return BridgeResponse.Failure(Id, "RENAME_VALIDATION_FAILED", $"{plan.Count(p => p.error != null)} rename(s) are invalid; nothing was changed. Run with dryRun to see which.");

        using var transaction = new Transaction(project, "Modularis MCP - Rename families");
        transaction.Start();
        foreach (var item in plan) item.element.Name = item.newName;
        transaction.Commit();
        return RevitInspectionTools.Success(Id, $"Renamed {plan.Count} element(s).", new { dryRun = false, items });
    }

    // ---- export_families ----------------------------------------------------------------------

    private BridgeResponse Export(Document project, FamilyLibraryArguments args, BridgeRequest request)
    {
        if (string.IsNullOrWhiteSpace(args.Folder)) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "folder is required.");
        var hasIds = args.FamilyIds is { Length: > 0 };
        var hasSessions = args.FamilySessionIds is { Length: > 0 };
        if (!hasIds && !hasSessions) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "Provide familyIds (project families) and/or familySessionIds.");
        var folder = args.Folder!.Trim();
        var dryRun = request.Execution.DryRun;
        if (!dryRun) Directory.CreateDirectory(folder);

        var jobs = new List<(string name, Family? family, FamilySession? session)>();
        var results = new List<object>();
        foreach (var id in (args.FamilyIds ?? Array.Empty<long>()).Distinct())
        {
            if (project.GetElement(ElementIdCompat.FromInt64(id)) is Family family && family.IsEditable) jobs.Add((family.Name, family, null));
            else results.Add(new { source = $"familyId {id}", outcome = "error", message = "Not an editable family in the active project." });
        }
        foreach (var sessionId in (args.FamilySessionIds ?? Array.Empty<string>()).Distinct())
        {
            var session = FamilySessionStore.Find(sessionId);
            if (session != null) jobs.Add((session.FamilyName, null, session));
            else results.Add(new { source = sessionId, outcome = "error", message = "Family session is not open." });
        }

        foreach (var job in jobs)
        {
            var fileName = string.Concat(job.name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)) + ".rfa";
            var path = Path.Combine(folder, fileName);
            var exists = File.Exists(path);
            if (exists && !args.Overwrite) { results.Add(new { name = job.name, path, outcome = "skipped_exists" }); continue; }
            if (dryRun) { results.Add(new { name = job.name, path, outcome = exists ? "would_overwrite" : "would_export" }); continue; }

            Document? familyDocument = null;
            var closeAfter = false;
            try
            {
                if (job.session != null) familyDocument = job.session.Document;
                else { familyDocument = project.EditFamily(job.family!); closeAfter = true; }
                familyDocument.SaveAs(path, new SaveAsOptions { OverwriteExistingFile = true, MaximumBackups = 1, Compact = args.Compact });
                results.Add(new { name = job.name, path, outcome = exists ? "overwritten" : "exported" });
            }
            catch (Exception exception)
            {
                results.Add(new { name = job.name, path, outcome = "error", message = exception.Message });
            }
            finally
            {
                if (closeAfter && familyDocument != null) { try { familyDocument.Close(false); } catch { } }
            }
        }
        return RevitInspectionTools.Success(Id, dryRun ? "Export previewed." : "Export finished.", new { dryRun, folder, results });
    }



}
