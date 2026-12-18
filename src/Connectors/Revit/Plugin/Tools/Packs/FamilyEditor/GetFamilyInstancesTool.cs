using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Linq;
using System.Diagnostics;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

public sealed class GetFamilyInstancesTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.GetFamilyInstancesToolId; public string Description => McpProtocol.GetFamilyInstancesDescription;
    public BridgeResponse Execute(UIApplication app, BridgeRequest request) { var doc = RevitInspectionTools.GetDocument(app, Id); if (doc == null) return RevitInspectionTools.NoDocument(Id); var a = JsonSerializer.Deserialize<GetFamilyInstancesArguments>(request.ArgumentsJson, Options) ?? new GetFamilyInstancesArguments(); var family = a.FamilyId.HasValue ? doc.GetElement(ElementIdCompat.FromInt64(a.FamilyId.Value)) as Family : null; var instances = new FilteredElementCollector(doc).OfClass(typeof(FamilyInstance)).Cast<FamilyInstance>().Where(i => family == null || i.Symbol?.Family?.Id == family.Id).Where(i => string.IsNullOrWhiteSpace(a.Category) || string.Equals(i.Category?.Name, a.Category, StringComparison.OrdinalIgnoreCase)).Take(RevitInspectionTools.Limit(a.Limit)).Select(i => RevitModelToolHelpers.DescribeElement(doc, i)).ToArray(); return RevitInspectionTools.Success(Id, $"Returned {instances.Length} family instance(s).", new { count = instances.Length, elements = instances }); }
}
