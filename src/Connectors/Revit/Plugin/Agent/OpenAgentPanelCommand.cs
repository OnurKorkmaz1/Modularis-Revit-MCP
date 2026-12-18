using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Bridge;

namespace Modularis.Revit.Mcp.Agent;

/// <summary>Şerit düğmesi: Modularis Agent panelini açar ya da öne getirir.</summary>
[Transaction(TransactionMode.Manual)]
public sealed class OpenAgentPanelCommand : IExternalCommand
{
    public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
    {
        try
        {
            McpBridgeRuntime.Current.UpdateActiveDocument(commandData.Application.ActiveUIDocument?.Document.Title);
            // Komut geçerli bir Revit API bağlamında çalışır; köprü kapalıysa burada açmak en güvenli yoldur.
            McpBridgeRuntime.Current.EnsureStarted();
            commandData.Application.GetDockablePane(AgentPaneIds.PaneId).Show();
            return Result.Succeeded;
        }
        catch (System.Exception exception)
        {
            message = exception.Message;
            return Result.Failed;
        }
    }
}
