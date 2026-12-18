using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Compatibility;
using Modularis.Revit.Mcp.Contracts;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

internal static class ViewToolHelpers
{
    public const double FeetToMm = 304.8;
    public const double SquareFeetToSquareMeters = 0.09290304;

    public static View? ResolveView(UIDocument uidocument, long? viewId, out BridgeResponse? failure, string toolId)
    {
        failure = null;
        var view = viewId is > 0 ? uidocument.Document.GetElement(ElementIdCompat.FromInt64(viewId.Value)) as View : uidocument.ActiveView;
        if (view == null) failure = BridgeResponse.Failure(toolId, "ELEMENT_NOT_FOUND", viewId is > 0 ? $"View {viewId} was not found." : "There is no active view.");
        else if (view.IsTemplate) { failure = BridgeResponse.Failure(toolId, "INVALID_ARGUMENT", "A view template cannot be used here."); view = null; }
        return view;
    }

    public static List<ElementId> ExistingIds(Document document, IEnumerable<long>? ids) =>
        (ids ?? Array.Empty<long>()).Distinct().Select(ElementIdCompat.FromInt64).Where(id => document.GetElement(id) != null).ToList();

    public static List<Category> FindCategories(Document document, IEnumerable<string>? names, List<string> notFound)
    {
        var result = new List<Category>();
        foreach (var name in (names ?? Array.Empty<string>()).Where(n => !string.IsNullOrWhiteSpace(n)))
        {
            Category? match = null;
            foreach (Category category in document.Settings.Categories)
                if (string.Equals(category.Name, name.Trim(), StringComparison.OrdinalIgnoreCase)) { match = category; break; }
            if (match == null) notFound.Add(name); else result.Add(match);
        }
        return result;
    }

    public static object ViewInfo(View view) => new { viewId = ElementIdCompat.ToInt64(view.Id), viewName = view.Name, viewType = view.ViewType.ToString() };

    public static BoundingBoxXYZ? UnionBounds(Document document, IEnumerable<ElementId> ids)
    {
        XYZ? min = null, max = null;
        foreach (var id in ids)
        {
            var box = document.GetElement(id)?.get_BoundingBox(null);
            if (box == null) continue;
            min = min == null ? box.Min : new XYZ(Math.Min(min.X, box.Min.X), Math.Min(min.Y, box.Min.Y), Math.Min(min.Z, box.Min.Z));
            max = max == null ? box.Max : new XYZ(Math.Max(max.X, box.Max.X), Math.Max(max.Y, box.Max.Y), Math.Max(max.Z, box.Max.Z));
        }
        return min == null || max == null ? null : new BoundingBoxXYZ { Min = min, Max = max };
    }

    public static BoundingBoxXYZ Expand(BoundingBoxXYZ box, double offsetMm)
    {
        var d = offsetMm / FeetToMm;
        return new BoundingBoxXYZ { Min = box.Min - new XYZ(d, d, d), Max = box.Max + new XYZ(d, d, d) };
    }

    public static Color? ParseColor(string? hex)
    {
        if (string.IsNullOrWhiteSpace(hex)) return null;
        var text = hex.Trim().TrimStart('#');
        if (text.Length != 6 || !int.TryParse(text, System.Globalization.NumberStyles.HexNumber, null, out var value)) return null;
        return new Color((byte)((value >> 16) & 0xFF), (byte)((value >> 8) & 0xFF), (byte)(value & 0xFF));
    }

    public static string UniqueViewName(Document document, string baseName)
    {
        var existing = new HashSet<string>(new FilteredElementCollector(document).OfClass(typeof(View)).Cast<View>().Select(v => v.Name), StringComparer.OrdinalIgnoreCase);
        var name = baseName;
        for (var i = 2; existing.Contains(name); i++) name = $"{baseName} ({i})";
        return name;
    }
}
