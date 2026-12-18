using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Linq;
using System.Diagnostics;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

public sealed class GetDimensionTypesTool : IMcpRevitTool
{
    public string Id => McpProtocol.GetDimensionTypesToolId; public string Description => McpProtocol.GetDimensionTypesDescription;
    public BridgeResponse Execute(UIApplication app, BridgeRequest request)
    {
        var doc = RevitInspectionTools.GetDocument(app, Id); if (doc == null) return RevitInspectionTools.NoDocument(Id);
        var types = new FilteredElementCollector(doc).OfClass(typeof(DimensionType)).Cast<DimensionType>().OrderBy(type => type.Name).Select(type => new { id = ElementIdCompat.ToInt64(type.Id), name = type.Name, styleType = type.StyleType.ToString() }).ToArray();
        return RevitInspectionTools.Success(Id, $"Returned {types.Length} dimension type(s).", new { count = types.Length, types });
    }
}
