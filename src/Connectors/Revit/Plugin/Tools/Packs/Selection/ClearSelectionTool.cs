using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using Modularis.Revit.Mcp.Bridge;
using System.Globalization;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

public sealed class ClearSelectionTool : IMcpRevitTool
{
    public string Id => McpProtocol.ClearSelectionToolId;
    public string Description => McpProtocol.ClearSelectionDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var uidocument = application.ActiveUIDocument;
        if (uidocument == null) return RevitInspectionTools.NoDocument(Id);
        var count = uidocument.Selection.GetElementIds().Count;
        uidocument.Selection.SetElementIds(Array.Empty<ElementId>());
        return McpToolResponse.Success(Id, $"Cleared {count.ToString(CultureInfo.InvariantCulture)} selected element(s).", new { clearedCount = count });
    }
}
