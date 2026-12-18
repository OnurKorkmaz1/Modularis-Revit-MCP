using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using Modularis.Revit.Mcp.Bridge;
using System.Globalization;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

public sealed class GetSessionInfoTool : IMcpRevitTool
{
    public string Id => McpProtocol.GetSessionInfoToolId;
    public string Description => McpProtocol.GetSessionInfoDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = application.ActiveUIDocument?.Document;
        var runtime = McpBridgeRuntime.Current;
        return McpToolResponse.Success(Id, "Revit session information returned.", new
        {
            processId = runtime.RevitProcessId,
            revitVersion = application.Application.VersionNumber,
            revitBuild = application.Application.VersionBuild,
            username = application.Application.Username,
            bridgeState = runtime.State.ToString(),
            connectedClient = runtime.ConnectedClient,
            document = document == null ? null : new { title = document.Title, path = document.PathName, isModified = document.IsModified }
        });
    }
}
