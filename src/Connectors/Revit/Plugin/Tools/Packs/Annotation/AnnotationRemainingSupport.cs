using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Modularis.MCP.Validation;
using Modularis.Revit.Mcp.Validation;

namespace Modularis.Revit.Mcp.Tools;

internal static class AnnotationRemainingSupport
{
    public static View? GetView(Document doc, UIDocument uidoc, long? id) => id.HasValue ? doc.GetElement(ElementIdCompat.FromInt64(id.Value)) as View : uidoc.ActiveView;
    public static XYZ Point(double x, double y, double z) => new(x / 304.8, y / 304.8, z / 304.8);
    public static string[] Categories(string[] values) => values ?? Array.Empty<string>();
    public static BoundingBoxXYZ Bounds(Element element, View view) => element.get_BoundingBox(view) ?? element.get_BoundingBox(null);
    public static Color ParseColor(string value)
    {
        var hex = (value ?? string.Empty).Trim().TrimStart('#');
        if (hex.Length != 6 || !int.TryParse(hex, System.Globalization.NumberStyles.HexNumber, null, out var rgb)) return new Color(255, 0, 0);
        return new Color((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
    }
    public static BridgeResponse NoView(string id) => BridgeResponse.Failure(id, "VIEW_NOT_FOUND", "The requested view was not found.");
    public static ValidationCheckResult Check(string code, bool passed, string message) => new() { Code = code, Status = passed ? ValidationStatuses.Passed : ValidationStatuses.Failed, Message = message };
}
