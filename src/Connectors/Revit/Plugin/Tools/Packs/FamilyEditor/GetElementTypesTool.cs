using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;
using Autodesk.Revit.DB.Mechanical;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

public sealed class GetElementTypesTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.GetElementTypesToolId;
    public string Description => McpProtocol.GetElementTypesDescription;
    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = RevitInspectionTools.GetDocument(application, Id);
        if (document == null) return RevitInspectionTools.NoDocument(Id);
        var arguments = JsonSerializer.Deserialize<GetElementTypesArguments>(request.ArgumentsJson, JsonOptions) ?? new GetElementTypesArguments();
        var types = RevitInspectionTools.ElementsByIds(document, arguments.ElementIds ?? Array.Empty<long>())
            .Select(element => document.GetElement(element.GetTypeId())).Where(type => type != null).DistinctBy(type => ElementIdCompat.ToInt64(type!.Id))
            .Select(type => new { id = ElementIdCompat.ToInt64(type!.Id), name = type.Name, category = type.Category?.Name, familyName = type is FamilySymbol symbol ? symbol.FamilyName : null }).ToArray();
        return RevitInspectionTools.Success(Id, $"Returned {types.Length} type(s).", new { count = types.Length, types });
    }
}
