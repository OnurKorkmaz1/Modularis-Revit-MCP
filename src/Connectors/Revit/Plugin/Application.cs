using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Events;
using Modularis.Revit.Mcp.Agent;
using Modularis.Revit.Mcp.Bridge;
using Modularis.Revit.Mcp.Commands;
using Modularis.Revit.Mcp.Context;
using Modularis.Revit.Mcp.Tools;
using Autodesk.Revit.DB.Events;
using System;
using System.Reflection;
using System.Windows.Media.Imaging;

namespace Modularis.Revit.Mcp;

/// <summary>
/// Modularis Revit MCP — bağımsız eklentinin giriş noktası.
/// RevitAddIn'deki (Modularis Core) MCP'den ayrı kimlikle çalışır: farklı DLL, sınıf adları,
/// pipe adı ve oturum dosyası (revit-&lt;pid&gt;.json). İkisi aynı Revit'te birlikte yüklenebilir.
/// Lisans kontrolü bu sürümde yok; ileride Modularis.Licensing bağlanacak.
/// </summary>
public sealed class Application : IExternalApplication
{
    internal const string RibbonTab = "[T] Connect";
    private const string RibbonPanel = "MCP";

    public Result OnStartup(UIControlledApplication application)
    {
        try { CreateRibbon(application); }
        catch (Exception)
        {
            // Şerit kurulamazsa köprü yine de başlasın; Connect penceresi olmadan da MCP çalışır.
        }

        // Modularis Agent yan paneli: kayıt yalnızca OnStartup'ta yapılabilir. Panel kurulamazsa MCP yine çalışır.
        try { AgentPaneRegistration.Register(application); }
        catch (Exception) { }

        McpBridgeRuntime.Current.Initialize(application);
        application.ControlledApplication.DocumentClosing += OnDocumentClosing;
        application.ViewActivated += OnViewActivated;
        try { Modularis.Revit.Mcp.Agent.SelectionTracker.Attach(application); }
        catch (Exception) { }
        try { Modularis.Revit.Mcp.Agent.RevitSelection.Initialize();
        AgentUndo.Initialize();
        Modularis.Revit.Mcp.Agent.ModelCheckRunner.Initialize(); }
        catch (Exception) { }
        Modularis.Revit.Mcp.Execution.McpApprovalPrompt.PanelApprover =
            (toolId, detail, document) => Modularis.Revit.Mcp.Agent.AgentPanelViewModel.Current?.RequestApproval(toolId, detail, document);
        return Result.Succeeded;
    }

    public Result OnShutdown(UIControlledApplication application)
    {
        application.ControlledApplication.DocumentClosing -= OnDocumentClosing;
        application.ViewActivated -= OnViewActivated;
        try { Modularis.Revit.Mcp.Agent.SelectionTracker.Detach(application); }
        catch (Exception) { }
        AgentHost.Current.Shutdown();
        FamilySessionStore.ShutdownAll();
        McpBridgeRuntime.Current.Dispose();
        return Result.Succeeded;
    }

    // Panel ve Connect penceresi aktif belge adını köprüden okur; görünüm değişince güncel tutulur.
    private static void OnViewActivated(object? sender, ViewActivatedEventArgs e)
    {
        try { McpBridgeRuntime.Current.UpdateActiveDocument(e.Document?.Title); }
        catch (Exception) { }
    }

    // A project closing orphans the family sessions opened from it (EditFamily): they can no longer be loaded back.
    private static void OnDocumentClosing(object? sender, DocumentClosingEventArgs e)
    {
        try
        {
            var document = e.Document;
            if (document == null || document.IsFamilyDocument) return;
            FamilySessionStore.MarkProjectClosing(McpDocumentIdentity.Create(document));
        }
        catch
        {
            // Never block Revit from closing a document.
        }
    }

    private static void CreateRibbon(UIControlledApplication application)
    {
        try { application.CreateRibbonTab(RibbonTab); }
        catch (Autodesk.Revit.Exceptions.ArgumentException) { /* sekme zaten var */ }

        var panel = application.CreateRibbonPanel(RibbonTab, RibbonPanel);
        var assemblyPath = Assembly.GetExecutingAssembly().Location;
        var button = new PushButtonData("ModularisRevitMcpConnect", "MCP\nConnect", assemblyPath, typeof(McpConnectCommand).FullName)
        {
            ToolTip = "TEKFEN Revit MCP durumunu ve araçlarını göster.",
            Image = Icon("MCP_Connect_16x16.png"),
            LargeImage = Icon("MCP_Connect_32x32.png")
        };
        panel.AddItem(button);

        var agentButton = new PushButtonData("ModularisRevitAgentPanel", "TEKFEN\nAgent", assemblyPath, typeof(OpenAgentPanelCommand).FullName)
        {
            ToolTip = "Open the TEKFEN Agent side panel: chat with Claude or Codex through your own subscription.",
            Image = Icon("MCP_Connect_16x16.png"),
            LargeImage = Icon("MCP_Connect_32x32.png")
        };
        panel.AddItem(agentButton);
    }

    private static BitmapImage? Icon(string fileName)
    {
        try { return new BitmapImage(new Uri($"pack://application:,,,/Modularis.Revit.Mcp;component/Resources/Icons/{fileName}")); }
        catch (Exception) { return null; }
    }
}
