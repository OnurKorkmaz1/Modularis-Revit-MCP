using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Linq;
using System.Diagnostics;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

public sealed class GetFamilyTypesTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.GetFamilyTypesToolId; public string Description => McpProtocol.GetFamilyTypesDescription;
    public BridgeResponse Execute(UIApplication app, BridgeRequest request) { var doc = RevitInspectionTools.GetDocument(app, Id); if (doc == null) return RevitInspectionTools.NoDocument(Id); var a = JsonSerializer.Deserialize<GetFamilyTypesArguments>(request.ArgumentsJson, Options) ?? new GetFamilyTypesArguments(); var family = a.FamilyId.HasValue ? doc.GetElement(ElementIdCompat.FromInt64(a.FamilyId.Value)) as Family : null; if (family == null) return BridgeResponse.Failure(Id, "FAMILY_NOT_FOUND", "familyId is required and must identify a family."); var types = family.GetFamilySymbolIds().Select(id => doc.GetElement(id)).OfType<FamilySymbol>().OrderBy(s => s.Name).Select(s => new { id = ElementIdCompat.ToInt64(s.Id), name = s.Name, parameters = s.Parameters.Cast<Parameter>().Where(p => p.Definition != null).Select(RevitModelToolHelpers.DescribeParameter).ToArray() }).ToArray(); return RevitInspectionTools.Success(Id, $"Returned {types.Length} family type(s).", new { familyId = a.FamilyId, familyName = family.Name, count = types.Length, types }); }
}
