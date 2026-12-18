using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

internal static class RevitInspectionTools
{
    public static Document? GetDocument(UIApplication application, string toolId)
    {
        var document = application.ActiveUIDocument?.Document;
        return document;
    }

    public static BridgeResponse NoDocument(string toolId) =>
        BridgeResponse.Failure(toolId, "NO_ACTIVE_DOCUMENT", "There is no active Revit document.");

    public static BridgeResponse Success(string toolId, string summary, object data, List<string>? warnings = null) => new()
    {
        Success = true,
        Tool = toolId,
        Summary = summary,
        Data = data,
        Warnings = warnings ?? new List<string>()
    };

    public static int Limit(int? value) => Math.Clamp(value ?? 200, 1, 1000);

    public static IEnumerable<Element> ElementsByIds(Document document, long[] ids)
    {
        foreach (var id in ids.Distinct())
        {
            var element = document.GetElement(ElementIdCompat.FromInt64(id));
            if (element != null) yield return element;
        }
    }

    public static object Point(XYZ point) => new { x = point.X, y = point.Y, z = point.Z };

    public static object? BoundingBox(BoundingBoxXYZ? box)
    {
        return box == null ? null : new { min = Point(box.Min), max = Point(box.Max) };
    }
}
