using Autodesk.Revit.UI;

namespace Modularis.Revit.Mcp.Agent;

/// <summary>Revit'in sağ tarafına yerleşen Modularis Agent paneli.</summary>
public sealed class AgentPaneProvider : IDockablePaneProvider
{
    public void SetupDockablePane(DockablePaneProviderData data)
    {
        SavedToolRunner.Initialize();
        data.FrameworkElement = AgentPanelErrors.Guard(() => new AgentPanelView(AgentHost.Current.CreateViewModel()));
        data.InitialState = new DockablePaneState { DockPosition = DockPosition.Right };
    }
}

/// <summary>
/// Panelde çıkan bir hata Revit'i kapatmasın: hata yakalanır, dosyaya yazılır ve panelde metin olarak gösterilir.
/// </summary>
internal static class AgentPanelErrors
{
    public static string LogPath => System.IO.Path.Combine(
        System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData), "Modularis", "agent-panel-error.txt");

    public static System.Windows.FrameworkElement Guard(System.Func<System.Windows.FrameworkElement> create)
    {
        try { return create(); }
        catch (System.Exception exception) { return ErrorView(exception); }
    }

    public static void Write(System.Exception exception)
    {
        try
        {
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(LogPath)!);
            System.IO.File.AppendAllText(LogPath, System.DateTime.Now + "\n" + exception + "\n\n");
        }
        catch (System.Exception) { }
    }

    public static System.Windows.FrameworkElement ErrorView(System.Exception exception)
    {
        Write(exception);
        return new System.Windows.Controls.TextBox
        {
            Text = "Modularis Agent could not start. Send this text to the developer.\n" + LogPath + "\n\n" + exception,
            IsReadOnly = true,
            TextWrapping = System.Windows.TextWrapping.Wrap,
            VerticalScrollBarVisibility = System.Windows.Controls.ScrollBarVisibility.Auto,
            BorderThickness = new System.Windows.Thickness(0),
            Padding = new System.Windows.Thickness(12),
            FontSize = 12
        };
    }
}

internal static class AgentPaneRegistration
{
    private static bool _registered;

    /// <summary>Yalnızca Revit başlatılırken (OnStartup) çağrılabilir.</summary>
    public static void Register(UIControlledApplication application)
    {
        if (_registered) return;
        application.RegisterDockablePane(AgentPaneIds.PaneId, AgentPaneIds.Title, new AgentPaneProvider());
        _registered = true;
    }
}
