using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

public sealed class SelectElementsTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.SelectElementsToolId;
    public string Description => McpProtocol.SelectElementsDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var uidocument = application.ActiveUIDocument;
        if (uidocument == null) return RevitInspectionTools.NoDocument(Id);
        var arguments = JsonSerializer.Deserialize<SelectElementsArguments>(request.ArgumentsJson, JsonOptions) ?? new SelectElementsArguments();
        var ids = arguments.ElementIds?.Distinct().Select(ElementIdCompat.FromInt64).ToList() ?? new List<ElementId>();
        var validIds = ids.Where(id => uidocument.Document.GetElement(id) != null).ToList();
        uidocument.Selection.SetElementIds(validIds);
        return RevitInspectionTools.Success(Id, $"Selected {validIds.Count} element(s) in Revit.", new { count = validIds.Count, elementIds = validIds.Select(ElementIdCompat.ToInt64).ToArray() });
    }

}
