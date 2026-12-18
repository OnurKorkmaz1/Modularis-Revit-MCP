using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Linq;
using System.Diagnostics;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

public sealed class GetElementsByProximityTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.GetElementsByProximityToolId; public string Description => McpProtocol.GetElementsByProximityDescription;
    public BridgeResponse Execute(UIApplication app, BridgeRequest request)
    {
        var doc = RevitInspectionTools.GetDocument(app, Id); if (doc == null) return RevitInspectionTools.NoDocument(Id);
        var args = JsonSerializer.Deserialize<GetElementsByProximityArguments>(request.ArgumentsJson, Options) ?? new GetElementsByProximityArguments(); XYZ? origin = null;
        if (args.ElementId.HasValue) origin = doc.GetElement(ElementIdCompat.FromInt64(args.ElementId.Value))?.get_BoundingBox(null) is { } box ? (box.Min + box.Max) / 2 : null;
        if (origin == null && args.XMm.HasValue && args.YMm.HasValue && args.ZMm.HasValue) origin = new XYZ(args.XMm.Value / 304.8, args.YMm.Value / 304.8, args.ZMm.Value / 304.8);
        if (origin == null) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "Provide elementId or XMm, YMm and ZMm.");
        var radius = args.RadiusMm / 304.8; var results = new FilteredElementCollector(doc).WhereElementIsNotElementType().Where(e => e.Category != null && (string.IsNullOrWhiteSpace(args.Category) || string.Equals(e.Category.Name, args.Category, StringComparison.OrdinalIgnoreCase))).Select(e => new { e, box = e.get_BoundingBox(null) }).Where(x => x.box != null).Select(x => new { x.e, distance = Distance(origin, x.box!) }).Where(x => x.distance <= radius).OrderBy(x => x.distance).Take(RevitInspectionTools.Limit(args.Limit)).Select(x => new { element = RevitModelToolHelpers.DescribeElement(doc, x.e), distanceMillimeters = x.distance * 304.8 }).ToArray();
        return RevitInspectionTools.Success(Id, $"Returned {results.Length} nearby element(s).", new { count = results.Length, radiusMillimeters = args.RadiusMm, elements = results });
    }
    private static double Distance(XYZ point, BoundingBoxXYZ box) { var dx = Math.Max(Math.Max(box.Min.X - point.X, 0), point.X - box.Max.X); var dy = Math.Max(Math.Max(box.Min.Y - point.Y, 0), point.Y - box.Max.Y); var dz = Math.Max(Math.Max(box.Min.Z - point.Z, 0), point.Z - box.Max.Z); return Math.Sqrt(dx * dx + dy * dy + dz * dz); }
}
