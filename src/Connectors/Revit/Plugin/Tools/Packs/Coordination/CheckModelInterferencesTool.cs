using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Linq;
using System.Diagnostics;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

public sealed class CheckModelInterferencesTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.CheckModelInterferencesToolId; public string Description => McpProtocol.CheckModelInterferencesDescription;
    public BridgeResponse Execute(UIApplication app, BridgeRequest request)
    {
        var doc = RevitInspectionTools.GetDocument(app, Id); if (doc == null) return RevitInspectionTools.NoDocument(Id);
        var args = JsonSerializer.Deserialize<CheckModelInterferencesArguments>(request.ArgumentsJson, Options) ?? new CheckModelInterferencesArguments(); var limit = RevitInspectionTools.Limit(args.Limit);
        var first = Collect(doc, args.FirstCategory); var second = Collect(doc, args.SecondCategory);
        var clashes = first.SelectMany(a => second.Where(b => a.element.Id != b.element.Id && Intersects(a.box, b.box)).Select(b => new { first = RevitModelToolHelpers.DescribeElement(doc, a.element), second = RevitModelToolHelpers.DescribeElement(doc, b.element) })).Take(limit).ToArray();
        return RevitInspectionTools.Success(Id, $"Returned {clashes.Length} interference(s).", new { count = clashes.Length, limit, clashes });
    }
    private static (Element element, BoundingBoxXYZ box)[] Collect(Document doc, string category) => new FilteredElementCollector(doc).WhereElementIsNotElementType().Where(e => string.IsNullOrWhiteSpace(category) || string.Equals(e.Category?.Name, category, StringComparison.OrdinalIgnoreCase)).Select(e => new { e, box = e.get_BoundingBox(null) }).Where(x => x.box != null).Take(500).Select(x => (x.e, x.box!)).ToArray();
    private static bool Intersects(BoundingBoxXYZ a, BoundingBoxXYZ b) => a.Min.X <= b.Max.X && a.Max.X >= b.Min.X && a.Min.Y <= b.Max.Y && a.Max.Y >= b.Min.Y && a.Min.Z <= b.Max.Z && a.Max.Z >= b.Min.Z;
}
