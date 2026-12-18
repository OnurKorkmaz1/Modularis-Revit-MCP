using Autodesk.Revit.DB;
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

public sealed class CheckAnnotationClashesTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.CheckAnnotationClashesToolId; public string Description => McpProtocol.CheckAnnotationClashesDescription;
    public BridgeResponse Execute(UIApplication app, BridgeRequest request) { var doc = app.ActiveUIDocument?.Document; var uidoc = app.ActiveUIDocument; if (doc == null || uidoc == null) return RevitInspectionTools.NoDocument(Id); var a = JsonSerializer.Deserialize<CheckAnnotationClashesArguments>(request.ArgumentsJson, Options) ?? new CheckAnnotationClashesArguments(); var view = a.ViewId.HasValue ? doc.GetElement(ElementIdCompat.FromInt64(a.ViewId.Value)) as View : uidoc.ActiveView; if (view == null) return BridgeResponse.Failure(Id, "VIEW_NOT_FOUND", "The requested view was not found."); var annotations = new FilteredElementCollector(doc, view.Id).WhereElementIsNotElementType().Where(e => e is Dimension or IndependentTag or TextNote).Select(e => new { e, box = e.get_BoundingBox(view) }).Where(x => x.box != null).ToArray(); var clashes = annotations.SelectMany((left, index) => annotations.Skip(index + 1).Where(right => Intersects(left.box!, right.box!)).Select(right => new { first = RevitModelToolHelpers.DescribeElement(doc, left.e), second = RevitModelToolHelpers.DescribeElement(doc, right.e) })).Take(RevitInspectionTools.Limit(a.Limit)).ToArray(); return RevitInspectionTools.Success(Id, $"Returned {clashes.Length} annotation clash(es).", new { count = clashes.Length, clashes }); }
    private static bool Intersects(BoundingBoxXYZ a, BoundingBoxXYZ b) => a.Min.X <= b.Max.X && a.Max.X >= b.Min.X && a.Min.Y <= b.Max.Y && a.Max.Y >= b.Min.Y;
}
