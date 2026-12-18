using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using Modularis.Revit.Mcp.Bridge;
using System.Globalization;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

public sealed class GetParameterDefinitionsTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.GetParameterDefinitionsToolId;
    public string Description => McpProtocol.GetParameterDefinitionsDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var uidocument = application.ActiveUIDocument;
        var document = uidocument?.Document;
        if (document == null || uidocument == null) return RevitInspectionTools.NoDocument(Id);
        var arguments = JsonSerializer.Deserialize<GetParameterDefinitionsArguments>(request.ArgumentsJson, JsonOptions) ?? new GetParameterDefinitionsArguments();
        if (arguments.ElementIds.Length == 0) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "elementIds must contain at least one Revit element ID.");
        var elements = RevitInspectionTools.ElementsByIds(document, arguments.ElementIds).Select(element => new
        {
            element = RevitModelToolHelpers.DescribeElement(document, element),
            parameters = element.Parameters.Cast<Parameter>().Where(parameter => parameter.Definition != null).Select(parameter => new
            {
                name = parameter.Definition.Name,
                id = ElementIdCompat.ToInt64(parameter.Id),
                storageType = parameter.StorageType.ToString(),
                isReadOnly = parameter.IsReadOnly,
                hasValue = parameter.HasValue,
                value = parameter.AsValueString() ?? parameter.AsString()
            }).ToArray()
        }).ToArray();
        return McpToolResponse.Success(Id, $"Returned parameters for {elements.Length} element(s).", new { count = elements.Length, elements });
    }

}
