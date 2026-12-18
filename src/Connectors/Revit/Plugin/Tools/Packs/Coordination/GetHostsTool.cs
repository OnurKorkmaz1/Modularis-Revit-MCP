using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;
using Autodesk.Revit.DB.Mechanical;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

public sealed class GetHostsTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.GetHostsToolId;
    public string Description => McpProtocol.GetHostsDescription;
    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = RevitInspectionTools.GetDocument(application, Id);
        if (document == null) return RevitInspectionTools.NoDocument(Id);
        var arguments = JsonSerializer.Deserialize<GetHostElementsArguments>(request.ArgumentsJson, JsonOptions) ?? new GetHostElementsArguments();
        var hosts = RevitInspectionTools.ElementsByIds(document, arguments.ElementIds ?? Array.Empty<long>()).Select(element =>
        {
            var host = (element as FamilyInstance)?.Host;
            return new { elementId = ElementIdCompat.ToInt64(element.Id), hostId = host == null ? (long?)null : ElementIdCompat.ToInt64(host.Id), hostCategory = host?.Category?.Name, hostName = host?.Name };
        }).ToArray();
        return RevitInspectionTools.Success(Id, $"Returned host information for {hosts.Length} element(s).", new { count = hosts.Length, hosts });
    }
}
