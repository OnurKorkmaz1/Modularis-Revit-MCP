using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

public sealed class GetLinkedModelsTool : IMcpRevitTool
{
    public string Id => McpProtocol.GetLinkedModelsToolId;
    public string Description => McpProtocol.GetLinkedModelsDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = RevitInspectionTools.GetDocument(application, Id);
        if (document == null) return RevitInspectionTools.NoDocument(Id);
        var links = new FilteredElementCollector(document).OfClass(typeof(RevitLinkInstance)).Cast<RevitLinkInstance>()
            .Select(link => new { id = ElementIdCompat.ToInt64(link.Id), name = link.Name, linkedDocument = link.GetLinkDocument()?.Title, isLoaded = link.GetLinkDocument() != null }).ToArray();
        return RevitInspectionTools.Success(Id, $"Returned {links.Length} Revit link instance(s).", new { count = links.Length, links });
    }
}
