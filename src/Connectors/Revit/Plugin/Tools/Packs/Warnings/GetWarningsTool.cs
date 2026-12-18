using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

public sealed class GetWarningsTool : IMcpRevitTool
{
    public string Id => McpProtocol.GetWarningsToolId;
    public string Description => McpProtocol.GetWarningsDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = RevitInspectionTools.GetDocument(application, Id);
        if (document == null) return RevitInspectionTools.NoDocument(Id);
        var warnings = document.GetWarnings().Select(warning => new
        {
            description = warning.GetDescriptionText(),
            severity = warning.GetSeverity().ToString(),
            failingElementIds = warning.GetFailingElements().Select(id => ElementIdCompat.ToInt64(id)).ToArray(),
            additionalElementIds = warning.GetAdditionalElements().Select(id => ElementIdCompat.ToInt64(id)).ToArray()
        }).ToArray();
        return RevitInspectionTools.Success(Id, $"Returned {warnings.Length} document warnings.", new { count = warnings.Length, warnings });
    }
}
