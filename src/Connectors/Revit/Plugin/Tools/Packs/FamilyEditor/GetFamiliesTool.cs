using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

public sealed class GetFamiliesTool : IMcpRevitTool
{
    public string Id => McpProtocol.GetFamiliesToolId;
    public string Description => McpProtocol.GetFamiliesDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = RevitInspectionTools.GetDocument(application, Id);
        if (document == null) return RevitInspectionTools.NoDocument(Id);
        var families = new FilteredElementCollector(document).OfClass(typeof(Family)).Cast<Family>()
            .OrderBy(family => family.Name)
            .Select(family => new
            {
                id = ElementIdCompat.ToInt64(family.Id),
                name = family.Name,
                category = family.FamilyCategory?.Name,
                symbolCount = family.GetFamilySymbolIds().Count
            }).ToArray();
        return RevitInspectionTools.Success(Id, $"Returned {families.Length} families.", new { count = families.Length, families });
    }
}
