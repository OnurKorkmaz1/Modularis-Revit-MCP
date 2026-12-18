using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Events;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Modularis.Revit.Mcp.Agent;

/// <summary>Revit'te seçili elemanların bir özeti. Panel bunu çip olarak gösterir ve isteğe bağlam olarak ekler.</summary>
internal sealed record SelectionSnapshot(int Count, string Summary, IReadOnlyList<long> Ids, string Key, string? OnlyCategory = null)
{
    public static readonly SelectionSnapshot Empty = new(0, string.Empty, Array.Empty<long>(), string.Empty);
}

/// <summary>
/// Revit'in boşta olma olayından (Idling) seçimi okur. Revit API'sine yalnızca Revit iş parçacığından erişilebildiği için
/// okuma burada yapılır; değişiklik olunca <see cref="Changed"/> tetiklenir (panel kendi iş parçacığına geçer).
/// Sürümden bağımsızdır (2025, 2026, 2027): seçim değişikliği olayına güvenmez.
/// </summary>
internal static class SelectionTracker
{
    private const int MaxIds = 200;
    private const int MaxCategoryLookups = 300;
    private static DateTime _lastCheck = DateTime.MinValue;

    public static SelectionSnapshot Current { get; private set; } = SelectionSnapshot.Empty;
    public static event Action<SelectionSnapshot>? Changed;

    /// <summary>Etkin görünüm, örn. "L2 · Floor plan".</summary>
    public static string ViewText { get; private set; } = string.Empty;
    public static event Action<string>? ViewChanged;

    public static void Attach(UIControlledApplication application) => application.Idling += OnIdling;

    public static void Detach(UIControlledApplication application) => application.Idling -= OnIdling;

    private static void OnIdling(object? sender, IdlingEventArgs e)
    {
        try
        {
            var now = DateTime.UtcNow;
            if ((now - _lastCheck).TotalMilliseconds < 300) return;
            _lastCheck = now;

            if (sender is not UIApplication application) return;

            var viewText = DescribeView(application.ActiveUIDocument?.ActiveView);
            if (viewText != ViewText)
            {
                ViewText = viewText;
                ViewChanged?.Invoke(viewText);
            }

            var snapshot = Read(application.ActiveUIDocument);
            if (snapshot.Key == Current.Key) return;

            Current = snapshot;
            Changed?.Invoke(snapshot);
        }
        catch (Exception)
        {
            // Seçim okunamazsa Revit'in boşta olma döngüsünü bozmamak için sessizce geç.
        }
    }

    private static SelectionSnapshot Read(UIDocument? uidocument)
    {
        if (uidocument == null) return SelectionSnapshot.Empty;

        var ids = uidocument.Selection.GetElementIds();
        if (ids.Count == 0) return SelectionSnapshot.Empty;

        var values = ids.Select(ElementIdCompat.ToInt64).OrderBy(value => value).ToList();
        var key = uidocument.Document.Title + "|" + values.Count + "|" + string.Join(",", values.Take(MaxIds));

        var categories = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var id in ids.Take(MaxCategoryLookups))
        {
            var name = uidocument.Document.GetElement(id)?.Category?.Name;
            if (string.IsNullOrEmpty(name)) name = "Other";
            categories[name!] = categories.TryGetValue(name!, out var count) ? count + 1 : 1;
        }

        var ordered = categories.OrderByDescending(pair => pair.Value).ToList();
        var parts = ordered.Take(2).Select(pair => ids.Count == 1 ? pair.Key : $"{pair.Key} ×{pair.Value}").ToList();
        if (ordered.Count > 2) parts.Add("…");

        var only = ordered.Count == 1 ? ordered[0].Key : null;
        return new SelectionSnapshot(ids.Count, string.Join(", ", parts), values.Take(MaxIds).ToArray(), key, only);
    }

    private static string DescribeView(Autodesk.Revit.DB.View? view)
    {
        if (view == null) return string.Empty;
        var kind = view.ViewType switch
        {
            ViewType.FloorPlan => "Floor plan",
            ViewType.CeilingPlan => "Ceiling plan",
            ViewType.EngineeringPlan => "Structural plan",
            ViewType.AreaPlan => "Area plan",
            ViewType.ThreeD => "3D view",
            ViewType.Section => "Section",
            ViewType.Elevation => "Elevation",
            ViewType.DrawingSheet => "Sheet",
            ViewType.Schedule => "Schedule",
            ViewType.Legend => "Legend",
            ViewType.DraftingView => "Drafting view",
            ViewType.Detail => "Detail",
            _ => view.ViewType.ToString()
        };
        return view.Name + " · " + kind;
    }
}
