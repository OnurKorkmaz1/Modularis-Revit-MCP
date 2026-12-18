using Modularis.Revit.Agent;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Modularis.Revit.Mcp.Agent;

public partial class AgentPanelView : UserControl
{
    private readonly AgentPanelViewModel _viewModel;
    private bool _stickToBottom = true;

    public AgentPanelView(AgentPanelViewModel viewModel)
    {
        Dispatcher.UnhandledException += OnUnhandledException;
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        Loaded += async (_, _) => await _viewModel.InitializeAsync();
    }

    // Panelden çıkan bir hata Revit'i kapatmasın: yakalanır, kaydedilir ve hata metni panelde gösterilir.
    private void OnUnhandledException(object sender, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
    {
        var text = e.Exception.ToString();
        var ours = text.IndexOf("Modularis", StringComparison.OrdinalIgnoreCase) >= 0
                   || text.IndexOf("agentpanelview", StringComparison.OrdinalIgnoreCase) >= 0
                   || text.IndexOf("ControlTemplate", StringComparison.Ordinal) >= 0
                   || text.IndexOf("Storyboard", StringComparison.Ordinal) >= 0;
        if (!ours) return;
        e.Handled = true;
        try { Content = AgentPanelErrors.ErrorView(e.Exception); }
        catch (Exception) { AgentPanelErrors.Write(e.Exception); }
    }

    // Enter gönderir, Shift+Enter yeni satır ekler.
    private void InputBox_OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && _viewModel.IsSlashOpen) { _viewModel.CloseSlash(); e.Handled = true; return; }
        if (e.Key != Key.Enter || (Keyboard.Modifiers & ModifierKeys.Shift) != 0) return;
        e.Handled = true;
        if (_viewModel.UseFirstSlashCommand()) { InputBox.CaretIndex = InputBox.Text.Length; return; }
        if (_viewModel.IsRunning) _viewModel.QueueInput();
        else if (_viewModel.SendCommand.CanExecute(null)) _viewModel.SendCommand.Execute(null);
    }

    // Kullanıcı sona yakınsa yeni içerikle birlikte aşağı kay; yukarı kaydırdıysa yerinde kal.
    private void ChatScroll_OnScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        if (e.ExtentHeightChange == 0 && e.ViewportHeightChange == 0)
            _stickToBottom = ChatScroll.VerticalOffset >= ChatScroll.ScrollableHeight - 8;
        else if (_stickToBottom)
            ChatScroll.ScrollToEnd();

        ScrollDownButton.Visibility = !_stickToBottom && ChatScroll.ScrollableHeight > 0 ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
    }

    private void ScrollDown_OnClick(object sender, RoutedEventArgs e)
    {
        _stickToBottom = true;
        ChatScroll.ScrollToEnd();
        ScrollDownButton.Visibility = System.Windows.Visibility.Collapsed;
    }

    private void EditPrompt_OnClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: ChatUserItem item }) return;
        _viewModel.EditPrompt(item.Text);
        InputBox.Focus();
        InputBox.CaretIndex = InputBox.Text.Length;
    }

    private void Slash_OnClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: SlashCommandItem command }) return;
        _viewModel.UseSlashCommand(command);
        InputBox.Focus();
        InputBox.CaretIndex = InputBox.Text.Length;
    }

    private void ExportChat_OnClick(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Export conversation",
            Filter = "Report for PDF (*.html)|*.html|Markdown (*.md)|*.md",
            FileName = "Revit Agent conversation"
        };
        if (dialog.ShowDialog() != true) return;
        var asHtml = dialog.FileName.EndsWith(".html", StringComparison.OrdinalIgnoreCase);
        var content = asHtml ? _viewModel.BuildChatHtml(true) : _viewModel.BuildChatMarkdown();
        if (content == null) return;
        try
        {
            System.IO.File.WriteAllText(dialog.FileName, content, new System.Text.UTF8Encoding(true));
            // Rapor tarayıcıda açılır ve yazdırma penceresi gelir: "PDF olarak kaydet" seçilir.
            if (asHtml) System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(dialog.FileName) { UseShellExecute = true });
        }
        catch (System.IO.IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private void Attach_OnClick(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Attach text files",
            Multiselect = true,
            Filter = "Text files|*.txt;*.csv;*.tsv;*.md;*.json;*.xml;*.log"
        };
        if (dialog.ShowDialog() != true) return;
        foreach (var file in dialog.FileNames) _viewModel.AddAttachment(file);
        InputBox.Focus();
    }

    private void AttachmentRemove_OnClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: AttachmentItem item }) _viewModel.RemoveAttachment(item);
    }

    private void MyCommandDelete_OnClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: SlashCommandItem item }) _viewModel.DeleteSavedCommand(item);
    }

    private void Tool_OnClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: SlashCommandItem tool }) _viewModel.UseTool(tool);
    }

    private void Category_OnClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: CheckCategory category }) _viewModel.ShowCategory(category);
    }

    private void Issue_OnClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: CheckIssue issue }) _viewModel.SelectIssue(issue);
    }

    private void SelectAllIssues_OnClick(object sender, RoutedEventArgs e) => _viewModel.SelectAllInCategory();

    private void FixWithAgent_OnClick(object sender, RoutedEventArgs e) => _viewModel.AskAgentToFix();

    private void Filter_OnClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string key }) _viewModel.SetFilter(key);
    }

    private void Fix_OnClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: FixSuggestion fix }) _viewModel.AskAgentToFix(fix.Category);
    }

    private void FixSuggestions_OnClick(object sender, RoutedEventArgs e) => _viewModel.AskAgentToFixSuggestions();

    private void FixEverything_OnClick(object sender, RoutedEventArgs e) => _viewModel.AskAgentToFixAll();

    private void CopyReport_OnClick(object sender, RoutedEventArgs e)
    {
        try { System.Windows.Clipboard.SetText(_viewModel.BuildReportText()); }
        catch (System.Runtime.InteropServices.COMException) { }
    }

    private void Chat_OnClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: ChatSummary summary }) _viewModel.OpenChat(summary);
    }

    private void ChatDelete_OnClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: ChatSummary summary }) _viewModel.DeleteChat(summary);
    }

    private void Suggestion_OnClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: SuggestionItem suggestion })
        {
            _viewModel.UseSuggestion(suggestion.Text);
            InputBox.Focus();
            InputBox.CaretIndex = InputBox.Text.Length;
        }
    }

    private void ModeItem_OnClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: AgentModeOption option })
            _viewModel.SelectMode(option);
        _viewModel.IsModeMenuOpen = false;
        RefreshChecked(sender);
    }

    // Bölümlü seçicide seçili öğeye yeniden tıklanınca işareti kaybolmasın.
    private void Seg_OnClick(object sender, RoutedEventArgs e) => RefreshChecked(sender);

    private static void RefreshChecked(object sender)
    {
        if (sender is not System.Windows.Controls.Primitives.ToggleButton toggle) return;
        toggle.Dispatcher.BeginInvoke(new Action(() =>
        {
            System.Windows.Data.BindingOperations.GetBindingExpressionBase(toggle, System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty)?.UpdateTarget();
        }), System.Windows.Threading.DispatcherPriority.Background);
    }

    private void ProviderItem_OnClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: AgentProviderTab tab })
            _viewModel.SelectedProvider = tab;
        _viewModel.IsProviderMenuOpen = false;
    }

    private void UseSelection_OnClick(object sender, RoutedEventArgs e)
    {
        _viewModel.IncludeSelection();
        InputBox.Focus();
    }

    private void CaptureView_OnClick(object sender, RoutedEventArgs e)
    {
        _viewModel.AppendToInput("Look at the active view first.");
        InputBox.Focus();
        InputBox.CaretIndex = InputBox.Text.Length;
    }

    private void Copy_OnClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: ChatAssistantItem item } || string.IsNullOrEmpty(item.Text)) return;
        try
        {
            Clipboard.SetText(item.Text);
            if (sender is Button { Content: StackPanel panel } && panel.Children.Count > 1 && panel.Children[1] is TextBlock label)
            {
                label.Text = "Copied";
                var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
                timer.Tick += (_, _) => { label.Text = "Copy"; timer.Stop(); };
                timer.Start();
            }
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            // Pano başka bir uygulama tarafından kilitli olabilir; sessizce geç.
        }
    }

    private void Image_OnClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: ChatImageItem item }) return;
        var window = new Window
        {
            Title = "Image",
            Width = 900,
            Height = 650,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
            Background = Brushes.White,
            Content = new ScrollViewer
            {
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Content = new Image { Source = item.Image, Stretch = Stretch.None }
            }
        };
        window.Show();
    }

    private void SaveTool_OnClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: ChatToolItem item }) return;
        e.Handled = true;
        var suggested = string.IsNullOrWhiteSpace(item.SavedPurpose) ? "Custom Revit Tool" : item.SavedPurpose;
        if (suggested.Length > 60) suggested = suggested.Substring(0, 60).Trim();

        var input = new TextBox { Text = suggested, Margin = new Thickness(0, 8, 0, 12), Padding = new Thickness(6, 4, 6, 4) };
        var ok = new Button { Content = "Save", IsDefault = true, Padding = new Thickness(14, 5, 14, 5), Margin = new Thickness(0, 0, 6, 0) };
        var cancel = new Button { Content = "Cancel", IsCancel = true, Padding = new Thickness(12, 5, 12, 5) };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(ok);
        buttons.Children.Add(cancel);

        var body = new StackPanel { Margin = new Thickness(14) };
        body.Children.Add(new TextBlock { Text = "Save working script as a reusable tool:", FontWeight = FontWeights.SemiBold });
        body.Children.Add(input);
        body.Children.Add(buttons);

        var dialog = new Window
        {
            Title = "Save as tool",
            Width = 380,
            SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
            ResizeMode = ResizeMode.NoResize,
            Content = body
        };
        ok.Click += (_, _) => { dialog.DialogResult = true; dialog.Close(); };
        input.SelectAll();
        input.Focus();
        if (dialog.ShowDialog() == true && !string.IsNullOrWhiteSpace(input.Text))
            _viewModel.SaveToolFromChat(item, input.Text);
    }

    private void RunSavedTool_OnClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: Scripting.SavedToolRecord tool }) return;
        _viewModel.RunSavedToolDirect(tool);
    }

    private void DeleteSavedTool_OnClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: Scripting.SavedToolRecord tool }) return;
        _viewModel.DeleteSavedTool(tool);
    }
}
