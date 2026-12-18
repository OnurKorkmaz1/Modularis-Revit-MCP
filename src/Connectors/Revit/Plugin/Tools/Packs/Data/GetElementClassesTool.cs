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

public sealed class GetElementClassesTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.GetElementClassesToolId;
    public string Description => McpProtocol.GetElementClassesDescription;
    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = RevitInspectionTools.GetDocument(application, Id);
        if (document == null) return RevitInspectionTools.NoDocument(Id);
        var arguments = JsonSerializer.Deserialize<GetElementClassesArguments>(request.ArgumentsJson, JsonOptions) ?? new GetElementClassesArguments();
        var classes = RevitInspectionTools.ElementsByIds(document, arguments.ElementIds ?? Array.Empty<long>()).Select(element => new { id = ElementIdCompat.ToInt64(element.Id), apiClass = element.GetType().FullName, category = element.Category?.Name }).ToArray();
        return RevitInspectionTools.Success(Id, $"Returned {classes.Length} element class(es).", new { count = classes.Length, classes });
    }
}
