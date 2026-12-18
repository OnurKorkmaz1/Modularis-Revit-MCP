using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

public sealed class GetSelectedElementsTool : IMcpRevitTool
{
    public string Id => McpProtocol.GetSelectedElementsToolId;
    public string Description => McpProtocol.GetSelectedElementsDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var uidocument = application.ActiveUIDocument;
        if (uidocument == null) return BridgeResponse.Failure(Id, "NO_ACTIVE_DOCUMENT", "There is no active Revit document.");

        var elements = uidocument.Selection.GetElementIds()
            .Select(id => uidocument.Document.GetElement(id))
            .Where(element => element != null)
            .Select(element => RevitModelToolHelpers.DescribeElement(uidocument.Document, element!))
            .ToArray();

        return new BridgeResponse
        {
            Success = true,
            Tool = Id,
            Summary = $"Returned {elements.Length.ToString(CultureInfo.InvariantCulture)} selected element(s).",
            Data = new { count = elements.Length, elements }
        };
    }
}
