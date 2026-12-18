using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

public sealed class GetFamilyDetailsTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.GetFamilyDetailsToolId;
    public string Description => McpProtocol.GetFamilyDetailsDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = RevitInspectionTools.GetDocument(application, Id);
        if (document == null) return RevitInspectionTools.NoDocument(Id);
        var arguments = JsonSerializer.Deserialize<GetFamilyDetailsArguments>(request.ArgumentsJson, JsonOptions) ?? new GetFamilyDetailsArguments();
        if (!arguments.FamilyId.HasValue) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "familyId is required.");
        var family = document.GetElement(ElementIdCompat.FromInt64(arguments.FamilyId.Value)) as Family;
        if (family == null) return BridgeResponse.Failure(Id, "FAMILY_NOT_FOUND", "The requested family was not found.");
        var symbols = family.GetFamilySymbolIds().Select(id => document.GetElement(id)).OfType<FamilySymbol>()
            .OrderBy(symbol => symbol.Name)
            .Select(symbol => new { id = ElementIdCompat.ToInt64(symbol.Id), name = symbol.Name, isActive = symbol.IsActive, parameters = symbol.Parameters.Cast<Parameter>().Where(parameter => parameter.Definition != null).Select(RevitModelToolHelpers.DescribeParameter).ToArray() })
            .ToArray();
        return RevitInspectionTools.Success(Id, $"Returned details for family '{family.Name}'.", new { id = ElementIdCompat.ToInt64(family.Id), uniqueId = family.UniqueId, name = family.Name, category = family.FamilyCategory?.Name, isEditable = family.IsEditable, symbols });
    }

}
