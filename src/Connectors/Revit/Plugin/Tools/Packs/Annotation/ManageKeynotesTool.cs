using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Modularis.MCP.Validation;
using Modularis.Revit.Mcp.Validation;

namespace Modularis.Revit.Mcp.Tools;

public sealed class ManageKeynotesTool : IMcpRevitTool
{
    public string Id => McpProtocol.ManageKeynotesToolId; public string Description => McpProtocol.ManageKeynotesDescription;
    public BridgeResponse Execute(UIApplication app, BridgeRequest request)
    {
        var doc = app.ActiveUIDocument?.Document; if (doc == null) return RevitInspectionTools.NoDocument(Id); var tags = new FilteredElementCollector(doc).WhereElementIsNotElementType().OfCategory(BuiltInCategory.OST_KeynoteTags).OfType<IndependentTag>().Select(tag => new { id = ElementIdCompat.ToInt64(tag.Id), text = tag.TagText, viewId = ElementIdCompat.ToInt64(tag.OwnerViewId), missing = string.IsNullOrWhiteSpace(tag.TagText) }).ToArray(); return RevitInspectionTools.Success(Id, $"Returned {tags.Length} keynote tag(s).", new { count = tags.Length, tags });
    }
}
