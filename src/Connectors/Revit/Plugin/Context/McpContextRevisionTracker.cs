using Autodesk.Revit.ApplicationServices;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Events;
using Modularis.Revit.Mcp.Compatibility;
using Modularis.Revit.Mcp.Contracts;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace Modularis.Revit.Mcp.Context;

public sealed class McpContextRevisionTracker : IDisposable
{
    private readonly object _sync = new();
    private readonly Dictionary<string, long> _revisions = new(StringComparer.Ordinal);
    private ControlledApplication? _application;

    public static McpContextRevisionTracker Current { get; } = new();

    public void Attach(ControlledApplication application)
    {
        if (ReferenceEquals(_application, application)) return;
        Detach();
        _application = application;
        _application.DocumentChanged += OnDocumentChanged;
    }

    public long GetRevision(Document document)
    {
        lock (_sync) return _revisions.TryGetValue(Key(document), out var revision) ? revision : 0;
    }

    public const string TemporaryViewTransactionPrefix = "Modularis MCP - Temp view: ";

    private void OnDocumentChanged(object? sender, DocumentChangedEventArgs args)
    {
        // A rolled-back transaction (a preview) leaves the model as it was, so it is not a revision.
        if (args.Operation == UndoOperation.TransactionRolledBack) return;
        // Temporary view modes (isolate/reset) do not change the model; their transaction is only a technical requirement.
        var names = args.GetTransactionNames();
        if (names.Count > 0 && names.All(n => n.StartsWith(TemporaryViewTransactionPrefix, StringComparison.Ordinal))) return;
        var document = args.GetDocument();
        lock (_sync)
        {
            var key = Key(document);
            _revisions[key] = _revisions.TryGetValue(key, out var revision) ? revision + 1 : 1;
            if (args.Operation == UndoOperation.TransactionUndone) Modularis.Revit.Mcp.Execution.McpOperationJournal.Current.ConfirmUndo(key, _revisions[key]);
            if (_capture != null && _capture.DocumentKey == key) _capture.Record(args, document);
        }
    }

    private ChangeCapture? _capture;

    /// <summary>Starts collecting the element IDs changed in this document until <see cref="EndCapture"/>.</summary>
    public void BeginCapture(Document document)
    {
        lock (_sync) _capture = new ChangeCapture(Key(document));
    }

    /// <summary>Stops collecting; returns null when no capture was active.</summary>
    public McpChangeSet? EndCapture()
    {
        lock (_sync)
        {
            var capture = _capture;
            _capture = null;
            return capture?.ToChangeSet();
        }
    }

    private sealed class ChangeCapture
    {
        private readonly HashSet<long> _added = new();
        private readonly HashSet<long> _modified = new();
        private readonly HashSet<long> _deleted = new();
        public ChangeCapture(string documentKey) { DocumentKey = documentKey; }
        public string DocumentKey { get; }

        public void Record(DocumentChangedEventArgs args, Document document)
        {
            foreach (var id in args.GetAddedElementIds()) _added.Add(ElementIdCompat.ToInt64(id));
            foreach (var id in args.GetModifiedElementIds())
            {
                var value = ElementIdCompat.ToInt64(id);
                if (!_added.Contains(value)) _modified.Add(value);
            }
            foreach (var id in args.GetDeletedElementIds())
            {
                var value = ElementIdCompat.ToInt64(id);
                _modified.Remove(value);
                // Created and deleted inside the same operation leaves no trace in the model.
                if (!_added.Remove(value)) _deleted.Add(value);
            }
        }

        public McpChangeSet ToChangeSet() => new()
        {
            AddedCount = _added.Count, ModifiedCount = _modified.Count, DeletedCount = _deleted.Count,
            AddedIds = _added.OrderBy(i => i).Take(McpChangeSet.MaxIdsPerList).ToList(),
            ModifiedIds = _modified.OrderBy(i => i).Take(McpChangeSet.MaxIdsPerList).ToList(),
            DeletedIds = _deleted.OrderBy(i => i).Take(McpChangeSet.MaxIdsPerList).ToList()
        };
    }

    // Document nesnesinin referans kimliği yerine belge kimliği kullanılır: DocumentChanged olayındaki
    // Document ile aracın okuduğu Document aynı nesne olmayabilir; bu durumda sayaç hiç artmazdı.
    private static string Key(Document document) => McpDocumentIdentity.Create(document);

    private void Detach()
    {
        if (_application != null) _application.DocumentChanged -= OnDocumentChanged;
        _application = null;
        lock (_sync) _revisions.Clear();
    }

    public void Dispose() => Detach();
}
