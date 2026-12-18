using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Bridge;
using Modularis.Revit.Mcp.ViewModels;
using Modularis.Revit.Mcp.Views;
using System.Windows.Interop;

namespace Modularis.Revit.Mcp.Commands;

/// <summary>MCP Connect penceresini açar. Bağımsız eklentide lisans kontrolü yok (ileride eklenecek).</summary>
[Transaction(TransactionMode.Manual)]
public sealed class McpConnectCommand : IExternalCommand
{
    public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
    {
        var uiApplication = commandData.Application;
        McpBridgeRuntime.Current.UpdateActiveDocument(uiApplication.ActiveUIDocument?.Document.Title);
        var window = new McpConnectWindow(new McpConnectViewModel());
        new WindowInteropHelper(window) { Owner = uiApplication.MainWindowHandle };
        window.ShowDialog();
        return Result.Succeeded;
    }
}
