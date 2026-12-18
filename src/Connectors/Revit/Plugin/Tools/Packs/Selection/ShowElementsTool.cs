using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

public sealed class ShowElementsTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.ShowElementsToolId;
    public string Description => McpProtocol.ShowElementsDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var uidocument = application.ActiveUIDocument;
        if (uidocument == null) return RevitInspectionTools.NoDocument(Id);
        var arguments = JsonSerializer.Deserialize<ShowElementsArguments>(request.ArgumentsJson, JsonOptions) ?? new ShowElementsArguments();
        var ids = arguments.ElementIds?.Distinct().Select(ElementIdCompat.FromInt64).Where(id => uidocument.Document.GetElement(id) != null).ToList() ?? new List<ElementId>();
        if (ids.Count == 0) return BridgeResponse.Failure(Id, "ELEMENT_NOT_FOUND", "No valid element IDs were provided.");
        uidocument.ShowElements(ids);
        return RevitInspectionTools.Success(Id, $"Showing {ids.Count} element(s) in Revit.", new { count = ids.Count, elementIds = ids.Select(ElementIdCompat.ToInt64).ToArray() });
    }

}
