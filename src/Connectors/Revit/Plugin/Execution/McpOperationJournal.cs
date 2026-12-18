using Modularis.Revit.Mcp.Contracts;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Modularis.Revit.Mcp.Execution;

/// <summary>
/// In-memory record of the committed model-changing operations of this Revit session. It answers
/// "what was the real result of operation X" (get_operation_result) and decides what undo_last may undo.
/// It is lost when Revit closes; only the most recent entries are kept.
/// </summary>
public sealed class McpOperationJournal
{
    private const int MaxEntries = 200;
    private readonly object _sync = new();
    private readonly List<Entry> _entries = new();

    public static McpOperationJournal Current { get; } = new();

    public sealed class Entry
    {
        public string OperationId { get; set; } = string.Empty;
        public string Tool { get; set; } = string.Empty;
        public string DocumentKey { get; set; } = string.Empty;
        public DateTimeOffset CommittedAt { get; set; }
        public long BeforeRevision { get; set; }
        public long AfterRevision { get; set; }
        public McpChangeSet? Changes { get; set; }
        /// <summary>committed, undo_requested or undone.</summary>
        public string Status { get; set; } = "committed";
        public DateTimeOffset? UndoRequestedAt { get; set; }
    }

    public void Record(string operationId, string tool, string documentKey, long beforeRevision, long afterRevision, McpChangeSet? changes)
    {
        lock (_sync)
        {
            _entries.Add(new Entry
            {
                OperationId = operationId, Tool = tool, DocumentKey = documentKey, CommittedAt = DateTimeOffset.Now,
                BeforeRevision = beforeRevision, AfterRevision = afterRevision, Changes = changes
            });
            if (_entries.Count > MaxEntries) _entries.RemoveRange(0, _entries.Count - MaxEntries);
        }
    }

    public Entry? Find(string operationId)
    {
        lock (_sync) return _entries.LastOrDefault(e => string.Equals(e.OperationId, operationId, StringComparison.Ordinal));
    }

    public Entry? Latest(string? tool, string documentKey)
    {
        lock (_sync)
            return _entries.LastOrDefault(e => e.DocumentKey == documentKey && (string.IsNullOrEmpty(tool) || string.Equals(e.Tool, tool, StringComparison.OrdinalIgnoreCase)));
    }

    /// <summary>The newest operation of the document that is still in the model, or null when none is left or an undo is already pending.</summary>
    public Entry? NextUndoable(string documentKey)
    {
        lock (_sync)
        {
            var entry = _entries.LastOrDefault(e => e.DocumentKey == documentKey && e.Status != "undone");
            return entry != null && entry.Status == "committed" ? entry : null;
        }
    }

    public void MarkUndoRequested(Entry entry)
    {
        lock (_sync) { entry.Status = "undo_requested"; entry.UndoRequestedAt = DateTimeOffset.Now; }
    }

    /// <summary>Called when Revit reports an undo. Confirms a pending request; the previous operation becomes the new top.</summary>
    public void ConfirmUndo(string documentKey, long newRevision)
    {
        lock (_sync)
        {
            var pending = _entries.LastOrDefault(e => e.DocumentKey == documentKey && e.Status == "undo_requested");
            if (pending == null) return;
            pending.Status = "undone";
            var previous = _entries.LastOrDefault(e => e.DocumentKey == documentKey && e.Status == "committed");
            if (previous != null) previous.AfterRevision = newRevision;
        }
    }
}
