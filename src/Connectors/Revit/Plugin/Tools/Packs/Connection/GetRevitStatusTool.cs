using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;

namespace Modularis.Revit.Mcp.Tools;

public sealed class GetRevitStatusTool : IMcpRevitTool
{
    public string Id => McpProtocol.GetRevitStatusToolId;
    public string Description => McpProtocol.GetRevitStatusDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = application.ActiveUIDocument?.Document;
        var data = new
        {
            revitVersion = application.Application.VersionNumber,
            revitVersionName = application.Application.VersionName,
            connectionStatus = "Connected",
            hasActiveDocument = document != null,
            activeDocument = document?.Title,
            documentPath = document?.IsWorkshared == true ? document.GetWorksharingCentralModelPath()?.ToString() : document?.PathName,
            processId = System.Diagnostics.Process.GetCurrentProcess().Id
        };

        return new BridgeResponse
        {
            Success = true,
            Tool = Id,
            Summary = document == null
                ? $"Revit {application.Application.VersionNumber} is running without an active document."
                : $"Revit {application.Application.VersionNumber} is running with {document.Title} active.",
            Data = data
        };
    }
}
