using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;

namespace Modularis.Revit.Mcp.Agent;

/// <summary>
/// Panelden "Select in Revit": eleman kimliklerini Revit'te seçer ve görünümde gösterir.
/// Revit API'sine yalnızca Revit iş parçacığından erişilir, bu yüzden istek bir ExternalEvent ile sıraya konur.
/// </summary>
internal static class RevitSelection
{
    private static readonly ConcurrentQueue<long[]> Requests = new();
    private static ExternalEvent? _event;

    /// <summary>Seçimden sonra: (seçilen, istenen) sayıları. Revit iş parçacığından tetiklenir.</summary>
    public static event Action<int, int>? Completed;

    public static bool IsAvailable => _event != null;

    /// <summary>Application.OnStartup içinde çağrılır.</summary>
    public static void Initialize()
    {
        if (_event != null) return;
        _event = ExternalEvent.Create(new Handler());
    }

    public static void Select(IEnumerable<long> ids)
    {
        var list = ids.Distinct().ToArray();
        if (list.Length == 0 || _event == null) return;
        Requests.Enqueue(list);
        _event.Raise();
    }

    private sealed class Handler : IExternalEventHandler
    {
        public void Execute(UIApplication app)
        {
            while (Requests.TryDequeue(out var ids))
            {
                try
                {
                    var uidocument = app.ActiveUIDocument;
                    if (uidocument == null) { Completed?.Invoke(0, ids.Length); continue; }

                    var document = uidocument.Document;
                    var found = new List<ElementId>();
                    foreach (var value in ids)
                    {
                        var id = ElementIdCompat.FromInt64(value);
                        var element = document.GetElement(id);
                        if (element != null && element is not ElementType) found.Add(id);
                    }

                    uidocument.Selection.SetElementIds(found);
                    if (found.Count > 0) uidocument.ShowElements(found);
                    Completed?.Invoke(found.Count, ids.Length);
                }
                catch (Exception)
                {
                    Completed?.Invoke(0, ids.Length);
                }
            }
        }

        public string GetName() => "Modularis Agent – Select in Revit";
    }
}
