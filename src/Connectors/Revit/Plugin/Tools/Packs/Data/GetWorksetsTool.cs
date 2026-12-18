using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

public sealed class GetWorksetsTool : IMcpRevitTool
{
    public string Id => McpProtocol.GetWorksetsToolId;
    public string Description => McpProtocol.GetWorksetsDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = RevitInspectionTools.GetDocument(application, Id);
        if (document == null) return RevitInspectionTools.NoDocument(Id);
        if (!document.IsWorkshared) return RevitInspectionTools.Success(Id, "The active document is not workshared.", new { count = 0, isWorkshared = false, worksets = Array.Empty<object>() });
        var worksets = new FilteredWorksetCollector(document).OfKind(WorksetKind.UserWorkset)
            .OrderBy(workset => workset.Name)
            .Select(workset => new { id = workset.Id.IntegerValue, name = workset.Name, isOpen = workset.IsOpen, isEditable = workset.IsEditable }).ToArray();
        return RevitInspectionTools.Success(Id, $"Returned {worksets.Length} worksets.", new { count = worksets.Length, isWorkshared = true, worksets });
    }
}
