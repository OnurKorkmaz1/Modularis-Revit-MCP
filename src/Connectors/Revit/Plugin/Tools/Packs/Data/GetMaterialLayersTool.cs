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

public sealed class GetMaterialLayersTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.GetMaterialLayersToolId;
    public string Description => McpProtocol.GetMaterialLayersDescription;
    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = RevitInspectionTools.GetDocument(application, Id);
        if (document == null) return RevitInspectionTools.NoDocument(Id);
        var arguments = JsonSerializer.Deserialize<GetMaterialLayersArguments>(request.ArgumentsJson, JsonOptions) ?? new GetMaterialLayersArguments();
        var results = new List<object>();
        foreach (var type in RevitInspectionTools.ElementsByIds(document, arguments.ElementIds ?? Array.Empty<long>()).OfType<HostObjAttributes>())
        {
            var compound = type.GetCompoundStructure();
            var layers = compound?.GetLayers().Select((layer, index) =>
            {
                var material = layer.MaterialId == ElementId.InvalidElementId ? null : document.GetElement(layer.MaterialId) as Material;
                return new { index, function = layer.Function.ToString(), widthInternalFeet = layer.Width, widthMillimeters = layer.Width * 304.8, materialId = ElementIdCompat.ToInt64(layer.MaterialId), materialName = material?.Name };
            }).ToArray() ?? Array.Empty<object>();
            results.Add(new { typeId = ElementIdCompat.ToInt64(type.Id), typeName = type.Name, category = type.Category?.Name, layers });
        }
        return RevitInspectionTools.Success(Id, $"Returned material layers for {results.Count} type(s).", new { count = results.Count, types = results });
    }
}
