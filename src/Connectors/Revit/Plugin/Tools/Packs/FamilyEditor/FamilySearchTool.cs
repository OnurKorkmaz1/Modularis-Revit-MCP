using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Compatibility;
using Modularis.Revit.Mcp.Contracts;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Modularis.Revit.Mcp.Tools;

/// <summary>family_search: search_families (project and/or library folder), compare_families.</summary>
public sealed class FamilySearchTool : IMcpRevitTool
{
    public string Id => McpProtocol.FamilySearchToolId;
    public string Description => McpProtocol.FamilySearchDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var args = FamilyToolSupport.Read<FamilySearchArguments>(request);
        try
        {
            return (args.Operation ?? string.Empty).Trim().ToLowerInvariant() switch
            {
                "search_families" => Search(application, args),
                "compare_families" => Compare(application, args),
                _ => FamilyToolSupport.BadOperation(Id, args.Operation, "search_families", "compare_families")
            };
        }
        catch (Exception exception)
        {
            return BridgeResponse.Failure(Id, "FAMILY_SEARCH_FAILED", exception.Message);
        }
    }

    // ---- search_families ----------------------------------------------------------------------

    private BridgeResponse Search(UIApplication application, FamilySearchArguments args)
    {
        var scope = (args.Scope ?? "project").Trim().ToLowerInvariant();
        if (scope is not ("project" or "library" or "both"))
            return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "scope must be project, library or both.");
        var limit = FamilyToolSupport.Cap(args.Limit, 50, 200);
        var tokens = Tokens(args.Query);
        var warnings = new List<string>();
        object? project = null;
        object? library = null;

        if (scope is "project" or "both")
        {
            var document = application.ActiveUIDocument?.Document;
            if (document == null) { if (scope == "project") return RevitInspectionTools.NoDocument(Id); warnings.Add("No active document; project scope skipped."); }
            else if (document.IsFamilyDocument) { if (scope == "project") return BridgeResponse.Failure(Id, "ACTIVE_DOCUMENT_IS_FAMILY", "The active document is a family; project search needs a project."); warnings.Add("Active document is a family; project scope skipped."); }
            else project = SearchProject(document, args, tokens, limit, warnings);
        }
        if (scope is "library" or "both")
        {
            if (string.IsNullOrWhiteSpace(args.Folder))
            {
                if (scope == "library") return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "folder is required for scope=library.");
                warnings.Add("No folder given; library scope skipped.");
            }
            else
            {
                var result = SearchLibrary(args.Folder!.Trim(), tokens, limit, warnings, out var failure);
                if (failure != null) return failure;
                library = result;
            }
        }

        return RevitInspectionTools.Success(Id, "Family search completed.", new { scope, query = args.Query, project, library }, warnings);
    }

    private object SearchProject(Document document, FamilySearchArguments args, string[] tokens, int limit, List<string> warnings)
    {
        var counts = new Dictionary<long, int>();
        foreach (var instance in FamilyToolSupport.Collect<FamilyInstance>(document))
        {
            var family = instance.Symbol?.Family;
            if (family == null) continue;
            var id = FamilyToolSupport.IdOf(family.Id);
            counts[id] = counts.TryGetValue(id, out var n) ? n + 1 : 1;
        }

        var usage = (args.Usage ?? "any").Trim().ToLowerInvariant();
        var matches = new List<(Family family, int score, int instances)>();
        foreach (var family in FamilyToolSupport.Collect<Family>(document))
        {
            if (!string.IsNullOrWhiteSpace(args.Category) &&
                !string.Equals(family.FamilyCategory?.Name, args.Category!.Trim(), StringComparison.OrdinalIgnoreCase)) continue;
            var instances = counts.TryGetValue(FamilyToolSupport.IdOf(family.Id), out var c) ? c : 0;
            if (usage == "used" && instances == 0) continue;
            if (usage == "unused" && instances > 0) continue;
            if (args.EditableOnly && !family.IsEditable) continue;

            var score = Score(family.Name, tokens);
            if (tokens.Length > 0 && score == 0) continue;
            if (!string.IsNullOrWhiteSpace(args.ParameterName) && !HasTypeParameter(document, family, args.ParameterName!.Trim())) continue;
            matches.Add((family, score, instances));
        }

        var ordered = matches.OrderByDescending(m => m.score).ThenBy(m => m.family.Name, StringComparer.OrdinalIgnoreCase).ToList();
        if (ordered.Count > limit) warnings.Add($"Project scope: returned {limit} of {ordered.Count} families; narrow the query or raise limit.");
        warnings.Add("instanceCount counts FamilyInstance elements only; tag, title block and other non-instance families report 0.");
        return new
        {
            total = ordered.Count,
            families = ordered.Take(limit).Select(m => new
            {
                familyId = FamilyToolSupport.IdOf(m.family.Id),
                name = m.family.Name,
                category = m.family.FamilyCategory?.Name,
                typeCount = m.family.GetFamilySymbolIds().Count,
                instanceCount = m.instances,
                isEditable = m.family.IsEditable,
                isInPlace = m.family.IsInPlace
            }).ToArray()
        };
    }

    private static bool HasTypeParameter(Document document, Family family, string parameterName)
    {
        foreach (var symbolId in family.GetFamilySymbolIds())
        {
            var symbol = document.GetElement(symbolId) as FamilySymbol;
            if (symbol == null) continue;
            foreach (Parameter parameter in symbol.Parameters)
                if (parameter.Definition != null && parameter.Definition.Name.IndexOf(parameterName, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false; // type parameters are shared across a family's types; the first symbol is enough
        }
        return false;
    }

    private static readonly Regex BackupFile = new(@"\.\d{4}\.rfa$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private object? SearchLibrary(string folder, string[] tokens, int limit, List<string> warnings, out BridgeResponse? failure)
    {
        failure = null;
        if (!Directory.Exists(folder))
        {
            failure = BridgeResponse.Failure(Id, "FOLDER_NOT_FOUND", "The library folder does not exist or is not reachable.");
            return null;
        }
        const int scanCap = 5000;
        var scanned = 0;
        var hits = new List<(string path, int score, FileInfo info)>();
        var truncated = false;
        try
        {
            foreach (var path in Directory.EnumerateFiles(folder, "*.rfa", SearchOption.AllDirectories))
            {
                if (BackupFile.IsMatch(path)) continue;
                if (++scanned > scanCap) { truncated = true; break; }
                var name = Path.GetFileNameWithoutExtension(path);
                var score = Score(name, tokens);
                if (tokens.Length > 0 && score == 0) continue;
                hits.Add((path, score, new FileInfo(path)));
            }
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or IOException)
        {
            warnings.Add($"Library scan stopped early: {exception.Message}");
        }
        if (truncated) warnings.Add($"Library scan stopped after {scanCap} files; narrow the query or folder.");

        var ordered = hits.OrderByDescending(h => h.score).ThenBy(h => h.path, StringComparer.OrdinalIgnoreCase).ToList();
        if (ordered.Count > limit) warnings.Add($"Library scope: returned {limit} of {ordered.Count} files.");
        return new
        {
            folder,
            scannedFiles = Math.Min(scanned, scanCap),
            total = ordered.Count,
            files = ordered.Take(limit).Select(h => new
            {
                name = Path.GetFileNameWithoutExtension(h.path),
                relativePath = Path.GetRelativePath(folder, h.path),
                path = h.path,
                sizeKb = h.info.Length / 1024,
                lastWriteUtc = h.info.LastWriteTimeUtc
            }).ToArray()
        };
    }

    private static string[] Tokens(string? query) =>
        (query ?? string.Empty).Split(new[] { ' ', '_', '-', '/', ',', '.', ':', ';' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(t => t.Trim().ToLowerInvariant()).Where(t => t.Length > 0).ToArray();

    private static int Score(string name, string[] tokens)
    {
        if (tokens.Length == 0) return 1;
        var lower = name.ToLowerInvariant();
        var score = 0;
        foreach (var token in tokens)
        {
            if (!lower.Contains(token)) return 0; // every token must match
            score += lower == token ? 100 : lower.StartsWith(token, StringComparison.Ordinal) ? 30 : 10;
        }
        return score;
    }

    // ---- compare_families ---------------------------------------------------------------------

    private BridgeResponse Compare(UIApplication application, FamilySearchArguments args)
    {
        if (args.Left == null || args.Right == null)
            return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "left and right are required; each needs familyId (project family) or familySessionId.");
        var left = BuildProfile(application, args.Left, "left", out var leftFailure);
        if (left == null) return leftFailure!;
        var right = BuildProfile(application, args.Right, "right", out var rightFailure);
        if (right == null) return rightFailure!;

        var bothDetailed = left.Detailed && right.Detailed;
        var onlyLeft = left.Parameters.Keys.Except(right.Parameters.Keys, StringComparer.Ordinal).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToArray();
        var onlyRight = right.Parameters.Keys.Except(left.Parameters.Keys, StringComparer.Ordinal).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToArray();
        var different = left.Parameters.Keys.Intersect(right.Parameters.Keys, StringComparer.Ordinal)
            .Select(name => new { name, l = left.Parameters[name], r = right.Parameters[name] })
            .Where(x => x.l.Storage != x.r.Storage || x.l.DataType != x.r.DataType || (bothDetailed && x.l.IsInstance != x.r.IsInstance))
            .Select(x => new
            {
                parameter = x.name,
                left = new { storageType = x.l.Storage, dataType = x.l.DataType, isInstance = bothDetailed ? x.l.IsInstance : null },
                right = new { storageType = x.r.Storage, dataType = x.r.DataType, isInstance = bothDetailed ? x.r.IsInstance : null }
            }).ToArray();
        var typesOnlyLeft = left.TypeNames.Except(right.TypeNames, StringComparer.Ordinal).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToArray();
        var typesOnlyRight = right.TypeNames.Except(left.TypeNames, StringComparer.Ordinal).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToArray();
        var typesInCommon = left.TypeNames.Intersect(right.TypeNames, StringComparer.Ordinal).Count();
        var identical = left.Category == right.Category && onlyLeft.Length == 0 && onlyRight.Length == 0 && different.Length == 0 && typesOnlyLeft.Length == 0 && typesOnlyRight.Length == 0;

        var warnings = new List<string>();
        if (!bothDetailed) warnings.Add("At least one side is a project family: its parameters are type parameters only, so instance/type scope is not compared. Use familySessionId on both sides for a full comparison.");
        return RevitInspectionTools.Success(Id, identical ? "Families match on category, types and parameters." : "Families differ.", new
        {
            left = new { left.Name, left.Category, typeCount = left.TypeNames.Count, parameterCount = left.Parameters.Count },
            right = new { right.Name, right.Category, typeCount = right.TypeNames.Count, parameterCount = right.Parameters.Count },
            categoryMatches = left.Category == right.Category,
            identicalStructure = identical,
            parametersOnlyInLeft = onlyLeft,
            parametersOnlyInRight = onlyRight,
            parametersWithDifferences = different,
            typesOnlyInLeft = typesOnlyLeft,
            typesOnlyInRight = typesOnlyRight,
            typesInCommon
        }, warnings);
    }

    private sealed record ParameterShape(string Storage, string? DataType, bool? IsInstance);

    private sealed class Profile
    {
        public string Name { get; set; } = string.Empty;
        public string? Category { get; set; }
        public bool Detailed { get; set; }
        public HashSet<string> TypeNames { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, ParameterShape> Parameters { get; } = new(StringComparer.Ordinal);
    }

    private Profile? BuildProfile(UIApplication application, FamilyRefArguments reference, string side, out BridgeResponse? failure)
    {
        failure = null;
        if (!string.IsNullOrWhiteSpace(reference.FamilySessionId))
        {
            var session = FamilyToolSupport.RequireSession(Id, reference.FamilySessionId, out failure);
            if (session == null) return null;
            var profile = new Profile { Name = session.FamilyName, Category = session.Document.OwnerFamily?.FamilyCategory?.Name, Detailed = true };
            foreach (var type in FamilyToolSupport.Types(session.Document)) profile.TypeNames.Add(type.Name);
            foreach (var parameter in FamilyToolSupport.Parameters(session.Document))
                profile.Parameters[parameter.Definition.Name] = new ParameterShape(parameter.StorageType.ToString(), FamilyToolSupport.DataType(parameter), parameter.IsInstance);
            return profile;
        }

        if (reference.FamilyId.HasValue)
        {
            var document = application.ActiveUIDocument?.Document;
            if (document == null) { failure = RevitInspectionTools.NoDocument(Id); return null; }
            var family = document.GetElement(ElementIdCompat.FromInt64(reference.FamilyId.Value)) as Family;
            if (family == null) { failure = BridgeResponse.Failure(Id, "FAMILY_NOT_FOUND", $"The {side} family was not found in the active project."); return null; }
            var profile = new Profile { Name = family.Name, Category = family.FamilyCategory?.Name, Detailed = false };
            var first = true;
            foreach (var symbolId in family.GetFamilySymbolIds())
            {
                var symbol = document.GetElement(symbolId) as FamilySymbol;
                if (symbol == null) continue;
                profile.TypeNames.Add(symbol.Name);
                if (!first) continue;
                first = false;
                foreach (Parameter parameter in symbol.Parameters)
                {
                    if (parameter.Definition == null) continue;
                    string? dataType = null;
                    try { dataType = parameter.Definition.GetDataType().TypeId; } catch { }
                    profile.Parameters[parameter.Definition.Name] = new ParameterShape(parameter.StorageType.ToString(), dataType, null);
                }
            }
            return profile;
        }

        failure = BridgeResponse.Failure(Id, "INVALID_ARGUMENT", $"{side} needs familyId or familySessionId.");
        return null;
    }


}
