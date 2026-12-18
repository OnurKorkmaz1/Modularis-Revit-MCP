using Autodesk.Revit.DB;
using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text.Json;
using Modularis.Revit.Mcp.Services;

namespace Modularis.Revit.Mcp.Tools;

/// <summary>
/// A family editing session: a family document opened in the background (EditFamily or an .rfa file).
/// Sessions live only in this Revit process; their lifecycle (open, edit, orphaned, closed, discarded at shutdown)
/// is written to a JSONL journal so unsaved work that was lost can be traced afterwards.
/// </summary>
internal sealed class FamilySession
{
    public string Id { get; init; } = string.Empty;
    public Document Document { get; init; } = null!;
    public string Source { get; init; } = string.Empty;
    public long? FamilyId { get; init; }
    public string FamilyName { get; init; } = string.Empty;
    public string? Path { get; init; }
    public bool OwnsDocument { get; init; }
    public string ProjectDocumentId { get; init; } = string.Empty;
    public DateTime OpenedUtc { get; init; }
    public long FamilyRevision { get; set; }
    /// <summary>Set when the project this family was opened from closes; the session can then only be closed.</summary>
    public string? OrphanReason { get; set; }
}

internal static class FamilySessionStore
{
    private static readonly object Gate = new();
    private static readonly Dictionary<string, FamilySession> Sessions = new(StringComparer.Ordinal);

    public static FamilySession Add(Document document, string source, long? familyId, string familyName, string? path, bool ownsDocument, string projectDocumentId)
    {
        var session = new FamilySession
        {
            Id = "fs_" + Guid.NewGuid().ToString("N").Substring(0, 12),
            Document = document,
            Source = source,
            FamilyId = familyId,
            FamilyName = familyName,
            Path = path,
            OwnsDocument = ownsDocument,
            ProjectDocumentId = projectDocumentId,
            OpenedUtc = DateTime.UtcNow
        };
        lock (Gate) Sessions[session.Id] = session;
        FamilySessionJournal.Write("opened", session);
        return session;
    }

    public static FamilySession? Find(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        lock (Gate)
        {
            PurgeDeadLocked();
            return Sessions.TryGetValue(id.Trim(), out var session) ? session : null;
        }
    }

    public static FamilySession? FindByFamily(string projectDocumentId, long familyId)
    {
        lock (Gate)
        {
            PurgeDeadLocked();
            return Sessions.Values.FirstOrDefault(s => s.FamilyId == familyId && s.ProjectDocumentId == projectDocumentId);
        }
    }

    public static FamilySession? FindByPath(string path)
    {
        lock (Gate)
        {
            PurgeDeadLocked();
            return Sessions.Values.FirstOrDefault(s => s.Path != null && string.Equals(s.Path, path, StringComparison.OrdinalIgnoreCase));
        }
    }

    public static IReadOnlyList<FamilySession> List()
    {
        lock (Gate)
        {
            PurgeDeadLocked();
            return Sessions.Values.OrderBy(s => s.OpenedUtc).ToArray();
        }
    }

    public static bool Remove(string id)
    {
        FamilySession? removed;
        lock (Gate)
        {
            if (!Sessions.TryGetValue(id, out removed)) return false;
            Sessions.Remove(id);
        }
        FamilySessionJournal.Write("closed", removed);
        return true;
    }

    /// <summary>Records a committed edit: bumps familyRevision and journals which tool changed the family.</summary>
    public static void Touch(FamilySession session, string toolId)
    {
        session.FamilyRevision++;
        FamilySessionJournal.Write("edited", session, toolId);
    }

    /// <summary>
    /// Called when a project document is closing. Sessions opened from that project (EditFamily) can no longer be
    /// loaded back, so they are marked orphaned; tools refuse to edit them and close_family_session discards them.
    /// Documents are not closed here, because Revit does not allow closing documents inside its closing event.
    /// </summary>
    public static void MarkProjectClosing(string projectDocumentId)
    {
        List<FamilySession> affected;
        lock (Gate)
            affected = Sessions.Values.Where(s => s.ProjectDocumentId.Length > 0 && s.ProjectDocumentId == projectDocumentId && s.OrphanReason == null).ToList();
        foreach (var session in affected)
        {
            session.OrphanReason = "The project this family was opened from was closed.";
            FamilySessionJournal.Write("orphaned", session);
        }
    }

    /// <summary>
    /// Called from Application.OnShutdown. Revit closes the documents itself; this records each open session
    /// (and whether it had unsaved changes) and empties the store.
    /// </summary>
    public static void ShutdownAll()
    {
        List<FamilySession> open;
        lock (Gate)
        {
            open = Sessions.Values.ToList();
            Sessions.Clear();
        }
        foreach (var session in open) FamilySessionJournal.Write("discarded_at_shutdown", session);
    }

    public static bool IsAlive(Document document)
    {
        try { return document.IsFamilyDocument; }
        catch { return false; }
    }

    private static void PurgeDeadLocked()
    {
        foreach (var dead in Sessions.Where(pair => !IsAlive(pair.Value.Document)).ToArray())
        {
            Sessions.Remove(dead.Key);
            FamilySessionJournal.Write("closed_outside_mcp", dead.Value);
        }
    }
}

/// <summary>
/// Append-only JSONL journal of family session events: %AppData%\Modularis\MCP\revit\family-sessions\yyyyMMdd.jsonl.
/// Fail-open: a journal error never changes a tool result.
/// </summary>
internal static class FamilySessionJournal
{
    private static readonly object Gate = new();

    public static string Directory => Path.Combine(McpPaths.RootDirectory, "family-sessions");

    public static void Write(string kind, FamilySession session, string? toolId = null)
    {
        try
        {
            var modified = false;
            try { modified = FamilySessionStore.IsAlive(session.Document) && session.Document.IsModified; } catch { }
            var line = JsonSerializer.Serialize(new
            {
                utc = DateTime.UtcNow,
                kind,
                familySessionId = session.Id,
                familyName = session.FamilyName,
                source = session.Source,
                path = session.Path,
                familyRevision = session.FamilyRevision,
                unsavedChanges = modified,
                tool = toolId,
                reason = session.OrphanReason
            });
            lock (Gate)
            {
                System.IO.Directory.CreateDirectory(Directory);
                File.AppendAllText(Path.Combine(Directory, DateTime.UtcNow.ToString("yyyyMMdd") + ".jsonl"), line + Environment.NewLine);
            }
        }
        catch
        {
            // Journal is best-effort.
        }
    }
}
