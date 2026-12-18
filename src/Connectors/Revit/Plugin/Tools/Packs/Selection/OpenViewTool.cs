using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

public sealed class OpenViewTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.OpenViewToolId;
    public string Description => McpProtocol.OpenViewDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var uidocument = application.ActiveUIDocument;
        if (uidocument == null) return RevitInspectionTools.NoDocument(Id);
        var arguments = JsonSerializer.Deserialize<OpenViewArguments>(request.ArgumentsJson, JsonOptions) ?? new OpenViewArguments();
        if (uidocument.Document.GetElement(ElementIdCompat.FromInt64(arguments.ViewId)) is not View view)
            return BridgeResponse.Failure(Id, "ELEMENT_NOT_FOUND", $"View {arguments.ViewId} was not found.");
        if (view.IsTemplate) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "A view template cannot be opened as an active view.");
        uidocument.ActiveView = view;
        return RevitInspectionTools.Success(Id, $"Activated view '{view.Name}'.", new { viewId = ElementIdCompat.ToInt64(view.Id), viewName = view.Name, viewType = view.ViewType.ToString() });
    }

}
