using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Modularis.Revit.Agent;
using Modularis.Revit.Mcp.Bridge;
using Modularis.Revit.Mcp.Models;
using Modularis.Revit.Mcp.Scripting;
using Modularis.Revit.Mcp.Services;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace Modularis.Revit.Mcp.Agent;

public sealed class AgentProviderTab
{
    internal AgentProviderTab(IAgentProvider provider) => Provider = provider;
    internal IAgentProvider Provider { get; }
    public string Id => Provider.Id;
    public string Title => Provider.DisplayName;
}

public sealed record AgentModeOption(AgentMode Mode, string Title, string ShortTitle, string Description);

public sealed partial class AgentPanelViewModel : ObservableObject
{
    private const string ToolPrefix = "mcp__modularis_revit__";

    private readonly AgentHost _host;
    private readonly Dispatcher _dispatcher;
    private readonly AgentPanelSettings _settings;
    private CancellationTokenSource? _runSource;
    private ChatAssistantItem? _currentAssistant;
    private Stopwatch _stopwatch = new();
    private int _actionCount;
    private bool _initialized;
    private readonly DispatcherTimer _timer;

    /// <summary>Panel onayı için: Revit'te açık olan tek panel.</summary>
    internal static AgentPanelViewModel? Current { get; private set; }

    private ChatApprovalItem? _pendingApproval;

    private string? _chatId;
    private string? _chatSessionId;
    private string? _chatProviderId;

    [ObservableProperty]
    private bool isHistoryOpen;

    public ObservableCollection<ChatSummary> RecentChats { get; } = new();
    public bool HasRecentChats => RecentChats.Count > 0;

    [RelayCommand]
    private void ToggleHistory()
    {
        if (!IsHistoryOpen) RefreshRecent();
        IsHistoryOpen = !IsHistoryOpen;
    }

    private void RefreshRecent()
    {
        RecentChats.Clear();
        foreach (var item in _host.History.List(CurrentDocumentKey())) RecentChats.Add(item);
        OnPropertyChanged(nameof(HasRecentChats));
    }

    private void SaveChat()
    {
        var messages = new List<ChatMessageRecord>();
        foreach (var item in Items)
        {
            if (item is ChatUserItem user) messages.Add(new ChatMessageRecord { Role = "user", Text = user.Text });
            else if (item is ChatAssistantItem assistant && !string.IsNullOrWhiteSpace(assistant.Text))
                messages.Add(new ChatMessageRecord { Role = "assistant", Text = assistant.Text });
        }

        if (messages.Count == 0) return;
        _chatId ??= Guid.NewGuid().ToString("N");
        _host.History.Save(new ChatRecord
        {
            Id = _chatId,
            Title = ConversationTitle,
            ProviderId = _chatProviderId ?? SelectedProvider.Id,
            SessionId = _chatSessionId,
            DocumentKey = CurrentDocumentKey(),
            Messages = messages
        });
    }

    internal void OpenChat(ChatSummary summary)
    {
        if (IsRunning) return;
        var record = _host.History.Load(summary.Id);
        if (record == null) { RefreshRecent(); return; }

        var documentKey = CurrentDocumentKey();
        foreach (var provider in Providers) _host.Sessions.Remove(AgentSessionStore.Key(provider.Id, documentKey));
        if (!string.IsNullOrWhiteSpace(record.SessionId))
            _host.Sessions.Set(AgentSessionStore.Key(record.ProviderId, documentKey), record.SessionId!);
        if (Providers.FirstOrDefault(tab => tab.Id == record.ProviderId) is { } tab) SelectedProvider = tab;

        Items.Clear();
        _currentPlan = null;
        RunFooter = string.Empty;
        foreach (var message in record.Messages)
        {
            if (message.Role == "user") Items.Add(new ChatUserItem(message.Text));
            else Items.Add(new ChatAssistantItem { ProviderName = ProviderLabel(record.ProviderId), Text = message.Text, IsStreaming = false });
        }

        _lastPrompt = record.Messages.LastOrDefault(m => m.Role == "user")?.Text ?? string.Empty;
        if (Items.OfType<ChatAssistantItem>().LastOrDefault() is { } restoredAnswer && _lastPrompt.Length > 0) restoredAnswer.CanRegenerate = true;
        _chatId = record.Id;
        _chatSessionId = record.SessionId;
        _chatProviderId = record.ProviderId;
        ConversationTitle = record.Title;
        IsHistoryOpen = false;
    }

    /// <summary>Açık sohbeti Markdown metni olarak verir; sohbet boşsa null.</summary>
    internal string? BuildChatMarkdown()
    {
        var builder = new System.Text.StringBuilder();
        builder.AppendLine("# " + ConversationTitle).AppendLine();
        builder.AppendLine(DocumentTitle + " · " + DateTime.Now.ToString("yyyy-MM-dd HH:mm")).AppendLine();
        var any = false;
        foreach (var item in Items)
        {
            if (item is ChatUserItem user)
            {
                builder.AppendLine("## You").AppendLine().AppendLine(user.Text).AppendLine();
                any = true;
            }
            else if (item is ChatAssistantItem assistant && !string.IsNullOrWhiteSpace(assistant.Text))
            {
                builder.AppendLine("## " + assistant.ProviderName).AppendLine().AppendLine(assistant.Text).AppendLine();
                any = true;
            }
        }

        return any ? builder.ToString() : null;
    }

    /// <summary>Açık sohbeti yazdırılabilir HTML raporu olarak verir (tarayıcıda PDF olarak kaydedilir); boşsa null.</summary>
    internal string? BuildChatHtml(bool printOnOpen)
    {
        var messages = new List<(string, string)>();
        foreach (var item in Items)
        {
            if (item is ChatUserItem user) messages.Add(("user", user.Text));
            else if (item is ChatAssistantItem assistant && !string.IsNullOrWhiteSpace(assistant.Text)) messages.Add((assistant.ProviderName, assistant.Text));
        }

        return messages.Count == 0
            ? null
            : ReportHtml.Build(ConversationTitle, DocumentTitle + " · " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"), messages, printOnOpen);
    }

    internal void DeleteChat(ChatSummary summary)
    {
        _host.History.Delete(summary.Id);
        if (_chatId == summary.Id) _chatId = null;
        RefreshRecent();
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanUndo))]
    [NotifyPropertyChangedFor(nameof(UndoText))]
    private int changeCount;

    public bool CanUndo => ChangeCount > 0 && !IsRunning;
    public string UndoText => ChangeCount > 1 ? $"Undo last change ({ChangeCount})" : "Undo last change";

    private void OnChangeCommitted(string toolId) => _dispatcher.BeginInvoke(new Action(() =>
    {
        if (IsRunning) ChangeCount++;
    }));

    [RelayCommand(CanExecute = nameof(CanUndo))]
    private void UndoChange()
    {
        if (ChangeCount <= 0) return;
        AgentUndo.Request();
        ChangeCount--;
    }

    internal AgentPanelViewModel(AgentHost host)
    {
        Current = this;
        _host = host;
        _dispatcher = Dispatcher.CurrentDispatcher;
        _settings = host.LoadSettings();

        Providers = host.Providers.Select(provider => new AgentProviderTab(provider)).ToArray();
        Modes = new[]
        {
            new AgentModeOption(AgentMode.Ask, "Ask", "Ask", "Reads, measures and checks. Nothing in the model changes."),
            new AgentModeOption(AgentMode.Edit, "Edit", "Edit", "Shows the change first, then applies it after you approve."),
            new AgentModeOption(AgentMode.Full, "Auto", "Auto", "Applies changes without a preview step. Revit still asks you to approve.")
        };

        selectedProvider = Providers.FirstOrDefault(tab => tab.Id == _settings.ProviderId) ?? Providers[0];
        selectedMode = Modes.First(option => option.Mode == _settings.Mode);
        clarifyFirst = _settings.ClarifyFirst;
        foreach (var saved in _settings.SavedCommands) MyCommands.Add(ToSlashItem(saved));
        Attachments.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HasAttachments));
        SavedTools.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HasSavedTools));
        RefreshSavedTools();
        documentTitle = McpBridgeRuntime.Current.ActiveDocumentTitle;
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => ElapsedText = FormatDuration(_stopwatch.Elapsed);
        Items.CollectionChanged += (_, _) => OnPropertyChanged(nameof(IsEmpty));
        McpBridgeRuntime.Current.StateChanged += OnBridgeStateChanged;
        AgentUndo.Committed += OnChangeCommitted;
        host.ShutdownRequested += OnShutdownRequested;
        SelectionTracker.Changed += OnSelectionChanged;
        SelectionTracker.ViewChanged += OnViewChanged;
        ApplySelection(SelectionTracker.Current);
        if (!string.IsNullOrEmpty(SelectionTracker.ViewText)) activeViewText = SelectionTracker.ViewText;
        RefreshBridgeFlags();
    }

    public ObservableCollection<ChatItem> Items { get; } = new();
    public ObservableCollection<SavedToolRecord> SavedTools { get; } = new();
    public bool HasSavedTools => SavedTools.Count > 0;
    public IReadOnlyList<AgentProviderTab> Providers { get; }
    public IReadOnlyList<AgentModeOption> Modes { get; }

    public IReadOnlyList<SuggestionItem> ModelSuggestions { get; } = new[]
    {
        new SuggestionItem(AgentIcons.Warning, "Summarize the warnings in this model"),
        new SuggestionItem(AgentIcons.Door, "Rooms and doors without a number"),
        new SuggestionItem(AgentIcons.Files, "Sheets missing the latest revision")
    };

    public IReadOnlyList<SuggestionItem> SelectionSuggestions { get; } = new[]
    {
        new SuggestionItem(AgentIcons.ListChecks, "Check the selected elements for missing parameters"),
        new SuggestionItem(AgentIcons.Ruler, "List the types, sizes and levels of the selected elements"),
        new SuggestionItem(AgentIcons.Tag, "Tag the selected elements in this view")
    };

    public bool IsEmpty => Items.Count == 0;

    [ObservableProperty] private AgentProviderTab selectedProvider;
    [ObservableProperty] private AgentModeOption selectedMode;
    [ObservableProperty] private bool clarifyFirst;
    [ObservableProperty] private string documentTitle;
    [ObservableProperty] private string authText = string.Empty;
    [ObservableProperty] private bool needsSignIn;
    [ObservableProperty] private bool usesApiKey;
    [ObservableProperty] private bool bridgeReadOnly;
    [ObservableProperty] private string runFooter = string.Empty;
    [ObservableProperty] private string statusLine = string.Empty;
    [ObservableProperty] private string elapsedText = "0:00";
    [ObservableProperty] private bool isSignedIn;
    [ObservableProperty] private string authChipText = "Checking…";
    [ObservableProperty] private string modelName = string.Empty;
    [ObservableProperty] private bool isModeMenuOpen;
    [ObservableProperty] private bool isProviderMenuOpen;
    [ObservableProperty] private bool isSettingsOpen;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsScaleSmall))]
    [NotifyPropertyChangedFor(nameof(IsScaleMedium))]
    [NotifyPropertyChangedFor(nameof(IsScaleLarge))]
    private double uiScale = 1.0;

    public bool IsScaleSmall => UiScale < 0.95;
    public bool IsScaleMedium => UiScale >= 0.95 && UiScale <= 1.05;
    public bool IsScaleLarge => UiScale > 1.05;

    [ObservableProperty] private bool sendSelection = true;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ActiveViewName))]
    private string activeViewText = "—";

    /// <summary>Hap için kısa ad: "L1 - Architectural · Floor plan" → "L1 - Architectural". Tam metin ipucunda.</summary>
    public string ActiveViewName => ActiveViewText.Split('·')[0].Trim();
    [ObservableProperty] private string conversationTitle = "New conversation";

    [RelayCommand]
    private void SetScale(string value) =>
        UiScale = double.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var scale) ? scale : 1.0;

    [ObservableProperty] private bool hasSelection;
    [ObservableProperty] private string selectionText = string.Empty;
    [ObservableProperty] private bool hasAnySelection;
    [ObservableProperty] private string selectionChipText = string.Empty;
    [ObservableProperty] private string selectionStripText = "None";
    [ObservableProperty] private string selectionGroupTitle = string.Empty;

    public string StartHeading => CurrentDocumentKey() == "no-document"
        ? "What should we do in Revit?"
        : $"What should we do with {DocumentTitle}?";

    partial void OnDocumentTitleChanged(string value) => OnPropertyChanged(nameof(StartHeading));

    partial void OnSendSelectionChanged(bool value) => ApplySelection(_selection);

    private SelectionSnapshot _selection = SelectionSnapshot.Empty;
    private string _dismissedSelectionKey = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AccessText))]
    private bool canEditModel;

    public string AccessText => CanEditModel ? "Can edit" : "Read only";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SendCommand))]
    private string inputText = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SendCommand))]
    [NotifyCanExecuteChangedFor(nameof(StopCommand))]
    [NotifyPropertyChangedFor(nameof(IsNotRunning))]
    [NotifyPropertyChangedFor(nameof(CanUndo))]
    private bool isRunning;

    public bool IsNotRunning => !IsRunning;

    public async Task InitializeAsync()
    {
        if (_initialized) return;
        _initialized = true;
        await RefreshAuthAsync();
    }

    partial void OnSelectedProviderChanged(AgentProviderTab value)
    {
        OnPropertyChanged(nameof(ModelOverride));
        _settings.ProviderId = value.Id;
        _host.SaveSettings(_settings);
        _ = RefreshAuthAsync();
    }

    partial void OnSelectedModeChanged(AgentModeOption value)
    {
        _settings.Mode = value.Mode;
        _host.SaveSettings(_settings);
        RefreshBridgeFlags();
    }

    partial void OnClarifyFirstChanged(bool value)
    {
        _settings.ClarifyFirst = value;
        _host.SaveSettings(_settings);
    }

    private ChatPlanItem? _currentPlan;

    private static readonly SlashCommandItem[] AllSlashCommands =
    {
        new("/selection", "Summarize the selected elements", "Summarize the selected elements: category, type, level and the key parameters. Use a table with an Element Id column."),
        new("/parameters", "Find elements with empty parameters", "Check the selected elements, or the active view if nothing is selected, for empty or missing key parameters. List them in a table with an Element Id column."),
        new("/rooms", "Room schedule with areas", "Make a table of all rooms with number, name, level and area. Add an Element Id column and a total area line."),
        new("/warnings", "Summarize model warnings", "Summarize the model warnings by type with counts, and list the elements involved in the most frequent ones in a table with an Element Id column."),
        new("/sheets", "Check sheets and views", "List the sheets with missing numbers or titles, and the views that are not placed on any sheet."),
        new("/levels", "Check levels and elevations", "List all levels with their elevations and flag duplicates, odd spacing or unnamed levels.")
    };

    public ObservableCollection<SlashCommandItem> SlashCommands { get; } = new();

    [ObservableProperty]
    private bool isSlashOpen;

    partial void OnInputTextChanged(string value)
    {
        SlashCommands.Clear();
        if (!IsRunning && value.StartsWith("/") && !value.Contains(' ') && !value.Contains('\n'))
        {
            foreach (var command in MyCommands.Concat(AllSlashCommands).Where(c => c.Name.StartsWith(value, StringComparison.OrdinalIgnoreCase)))
                SlashCommands.Add(command);
        }

        IsSlashOpen = SlashCommands.Count > 0;
    }

    internal void UseSlashCommand(SlashCommandItem command)
    {
        IsSlashOpen = false;
        InputText = command.Prompt;
    }

    internal bool UseFirstSlashCommand()
    {
        if (!IsSlashOpen || SlashCommands.Count == 0) return false;
        UseSlashCommand(SlashCommands[0]);
        return true;
    }

    internal void CloseSlash() => IsSlashOpen = false;

    // ---- Model seçimi ----
    /// <summary>Seçili sağlayıcı için model adı; boş bırakılırsa sağlayıcının varsayılanı kullanılır.</summary>
    public string ModelOverride
    {
        get => (SelectedProvider.Id == "claude" ? _settings.ClaudeModel : _settings.CodexModel) ?? string.Empty;
        set
        {
            var model = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
            if (SelectedProvider.Id == "claude") _settings.ClaudeModel = model;
            else _settings.CodexModel = model;
            _host.SaveSettings(_settings);
            OnPropertyChanged();
        }
    }

    // ---- Kayıtlı komutlar ----
    public ObservableCollection<SlashCommandItem> MyCommands { get; } = new();

    [ObservableProperty] private string newCommandName = string.Empty;
    [ObservableProperty] private string newCommandPrompt = string.Empty;

    private static SlashCommandItem ToSlashItem(SavedCommand saved)
    {
        var text = saved.Prompt.Replace('\n', ' ').Trim();
        return new SlashCommandItem(saved.Name, text.Length > 70 ? text.Substring(0, 69) + "…" : text, saved.Prompt);
    }

    private static string NormalizeCommandName(string raw)
    {
        var chars = raw.Trim().TrimStart('/').ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray();
        var name = new string(chars).Trim('-');
        return name.Length == 0 ? string.Empty : "/" + name;
    }

    [RelayCommand]
    private void AddCommand()
    {
        var name = NormalizeCommandName(NewCommandName);
        var prompt = NewCommandPrompt.Trim();
        if (name.Length == 0 || prompt.Length == 0) return;

        _settings.SavedCommands.RemoveAll(c => c.Name == name);
        _settings.SavedCommands.Add(new SavedCommand { Name = name, Prompt = prompt });
        _host.SaveSettings(_settings);
        foreach (var old in MyCommands.Where(c => c.Name == name).ToList()) MyCommands.Remove(old);
        MyCommands.Add(ToSlashItem(new SavedCommand { Name = name, Prompt = prompt }));
        NewCommandName = string.Empty;
        NewCommandPrompt = string.Empty;
    }

    internal void DeleteSavedCommand(SlashCommandItem command)
    {
        _settings.SavedCommands.RemoveAll(c => c.Name == command.Name);
        _host.SaveSettings(_settings);
        MyCommands.Remove(command);
    }

    // ---- Dosya ekleme ----
    private const int MaxAttachmentBytes = 200 * 1024;
    private static readonly string[] AttachmentExtensions = { ".txt", ".csv", ".tsv", ".md", ".json", ".xml", ".log" };

    public ObservableCollection<AttachmentItem> Attachments { get; } = new();
    public bool HasAttachments => Attachments.Count > 0;

    internal void AddAttachment(string path)
    {
        try
        {
            var info = new System.IO.FileInfo(path);
            if (!AttachmentExtensions.Contains(info.Extension.ToLowerInvariant()))
            {
                Items.Add(new ChatNoteItem($"“{info.Name}” can't be attached. Text files only: {string.Join(", ", AttachmentExtensions)}.", true));
                return;
            }

            if (info.Length > MaxAttachmentBytes)
            {
                Items.Add(new ChatNoteItem($"“{info.Name}” is larger than {MaxAttachmentBytes / 1024} KB. Attach a smaller file or a selection of it.", true));
                return;
            }

            if (Attachments.Any(a => a.Name == info.Name)) return;
            var size = info.Length < 1024 ? info.Length + " B" : (info.Length / 1024) + " KB";
            Attachments.Add(new AttachmentItem(info.Name, System.IO.File.ReadAllText(path), size));
        }
        catch (Exception exception) when (exception is System.IO.IOException or UnauthorizedAccessException)
        {
            Items.Add(new ChatNoteItem("The file could not be read: " + exception.Message, true));
        }
    }

    internal void RemoveAttachment(AttachmentItem item) => Attachments.Remove(item);

    private string? BuildAttachmentContext()
    {
        if (Attachments.Count == 0) return null;
        var builder = new System.Text.StringBuilder();
        foreach (var file in Attachments)
            builder.Append("[Attached file: ").Append(file.Name).AppendLine("]").AppendLine("```").AppendLine(file.Text).AppendLine("```").AppendLine();
        return builder.ToString();
    }
    private readonly List<string> _queue = new();

    /// <summary>Ajan çalışırken yazılan mesajı sıraya koyar; çalışma bitince kendiliğinden gönderilir.</summary>
    internal void QueueInput()
    {
        var text = InputText.Trim();
        if (!IsRunning || text.Length == 0) return;
        _queue.Add(text);
        InputText = string.Empty;
        Items.Add(new ChatNoteItem("Queued: “" + (text.Length > 60 ? text.Substring(0, 59) + "…" : text) + "”. It is sent when this run ends.", false));
    }

    /// <summary>Gönderilmiş bir mesajı düzenlemek için yazma alanına geri koyar; yeni mesaj olarak gider.</summary>
    internal void EditPrompt(string text)
    {
        if (IsRunning) return;
        InputText = text;
    }
    private string _lastPrompt = string.Empty;

    [RelayCommand]
    private async Task RetryAsync()
    {
        if (IsRunning || string.IsNullOrWhiteSpace(_lastPrompt)) return;
        InputText = _lastPrompt;
        await SendAsync();
    }

    private bool CanSend() => !IsRunning && !string.IsNullOrWhiteSpace(InputText);
    private bool CanStop() => IsRunning;

    [RelayCommand(CanExecute = nameof(CanSend))]
    private async Task SendAsync()
    {
        var prompt = InputText.Trim();
        if (prompt.Length == 0) return;

        if (!_host.EnsureBridge(out var bridgeError))
        {
            Items.Add(new ChatNoteItem(bridgeError, true));
            return;
        }

        var provider = SelectedProvider.Provider;
        if (NeedsSignIn) await RefreshAuthAsync();
        if (NeedsSignIn)
        {
            Items.Add(new ChatNoteItem($"{provider.DisplayName} is not ready. Sign in with the button above, then send again.", true));
            return;
        }

        if (provider.Id == "codex" && !TryRegisterCodex(out var codexError))
        {
            Items.Add(new ChatNoteItem(codexError, true));
            return;
        }

        InputText = string.Empty;
        _lastPrompt = prompt;
        _currentPlan = null;
        var selectionContext = BuildSelectionContext();
        var attachmentContext = BuildAttachmentContext();
        var attachmentLabel = Attachments.Count == 0 ? null : Attachments.Count == 1 ? Attachments[0].Name : Attachments.Count + " files";
        if (!Items.OfType<ChatUserItem>().Any()) ConversationTitle = prompt.Length > 48 ? prompt.Substring(0, 47).TrimEnd() + "…" : prompt;
        var selectionLabel = selectionContext == null ? null : SelectionChipText + (ActiveViewText != "—" ? " · " + ActiveViewText.Split('·')[0].Trim() : string.Empty);
        Items.Add(new ChatUserItem(prompt) { ContextLabel = selectionLabel != null && attachmentLabel != null ? selectionLabel + " · " + attachmentLabel : selectionLabel ?? attachmentLabel });
        Attachments.Clear();

        var documentKey = CurrentDocumentKey();
        var sessionKey = AgentSessionStore.Key(provider.Id, documentKey);
        var request = new AgentRunRequest
        {
            Prompt = (selectionContext ?? string.Empty) + (attachmentContext ?? string.Empty) + prompt,
            WorkingDirectory = _host.WorkingDirectoryFor(documentKey),
            ResumeSessionId = _host.Sessions.Get(sessionKey),
            GatewayPath = _host.GatewayPath,
            RevitProcessId = _host.RevitProcessId,
            Mode = SelectedMode.Mode,
            ClarifyFirst = ClarifyFirst,
            Model = provider.Id == "claude" ? _settings.ClaudeModel : _settings.CodexModel,
            ExecutableOverride = provider.Id == "claude" ? _settings.ClaudePath : _settings.CodexPath
        };

        _runSource = new CancellationTokenSource();
        var token = _runSource.Token;
        _currentAssistant = null;
        _actionCount = 0;
        foreach (var answer in Items.OfType<ChatAssistantItem>()) answer.CanRegenerate = false;
        ChangeCount = 0;
        RunFooter = string.Empty;
        StatusLine = "Working…";
        IsRunning = true;
        ElapsedText = "0:00";
        _stopwatch = Stopwatch.StartNew();
        _timer.Start();

        try
        {
            await Task.Run(() => provider.RunAsync(request, agentEvent => _dispatcher.BeginInvoke(new Action(() => Handle(provider.Id, sessionKey, agentEvent))), token));
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            Items.Add(new ChatNoteItem(exception.Message, true));
        }
        finally
        {
            _stopwatch.Stop();
            _timer.Stop();
            FinishAssistantBubble();
            IsRunning = false;
            SaveChat();
            if (Items.OfType<ChatAssistantItem>().LastOrDefault() is { } lastAnswer && _lastPrompt.Length > 0) lastAnswer.CanRegenerate = true;
            if (_queue.Count > 0)
            {
                var next = string.Join("\n\n", _queue);
                _queue.Clear();
                _ = _dispatcher.BeginInvoke(new Action(async () =>
                {
                    InputText = next;
                    if (SendCommand.CanExecute(null)) await SendAsync();
                }));
            }
            StatusLine = string.Empty;
            RunFooter = $"Run ended after {FormatDuration(_stopwatch.Elapsed)} · {_actionCount} action{(_actionCount == 1 ? string.Empty : "s")}";
            _runSource?.Dispose();
            _runSource = null;
        }
    }

    [RelayCommand(CanExecute = nameof(CanStop))]
    private void Stop()
    {
        _queue.Clear();
        _pendingApproval?.Decide(false);
        _runSource?.Cancel();
    }

    /// <summary>
    /// Revit iş parçacığında, onay gereken bir araç çalışmadan hemen önce çağrılır. Panel o anda bir ajan çalıştırmıyorsa null döner
    /// (istek başka bir MCP istemcisinden gelmiştir; Revit penceresi sorar). Aksi halde kart gösterilir ve kişi Apply ya da Skip
    /// diyene kadar arayüz döngüsü çalışmaya devam eder (Revit'in kendi onay penceresi gibi).
    /// </summary>
    internal bool? RequestApproval(string toolId, string detail, string? documentTitle)
    {
        if (!IsRunning || !_dispatcher.CheckAccess() || _pendingApproval != null) return null;

        var item = new ChatApprovalItem(toolId, detail, documentTitle);
        var frame = new DispatcherFrame();
        var result = false;
        item.Decided += apply =>
        {
            result = apply;
            frame.Continue = false;
        };

        _pendingApproval = item;
        Items.Add(item);
        StatusLine = "Waiting for your approval…";
        try
        {
            Dispatcher.PushFrame(frame);
        }
        finally
        {
            _pendingApproval = null;
        }

        StatusLine = result ? "Applying the change…" : "Change skipped";
        return result;
    }

    [RelayCommand]
    private void ApproveChange(ChatApprovalItem? item) => item?.Decide(true);

    [RelayCommand]
    private void SkipChange(ChatApprovalItem? item) => item?.Decide(false);

    [RelayCommand]
    private void NewConversation()
    {
        if (IsRunning) return;
        var documentKey = CurrentDocumentKey();
        foreach (var provider in Providers) _host.Sessions.Remove(AgentSessionStore.Key(provider.Id, documentKey));
        Items.Clear();
        _currentPlan = null;
        RunFooter = string.Empty;
        _chatId = null;
        _chatSessionId = null;
        _chatProviderId = null;
        ConversationTitle = "New conversation";
    }

    [RelayCommand]
    private void SignIn()
    {
        var provider = SelectedProvider.Provider;
        var launch = provider.GetLoginLaunch(ExecutablePath(provider));
        if (launch == null)
        {
            Items.Add(new ChatNoteItem($"{provider.DisplayName} is not installed. Install it first, then sign in.", true));
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = launch.FileName,
                Arguments = string.Join(" ", launch.Arguments),
                UseShellExecute = true
            });
            Items.Add(new ChatNoteItem("Finish signing in in the window or browser that opened, then press Refresh.", false));
        }
        catch (Exception exception)
        {
            Items.Add(new ChatNoteItem("Sign-in could not be started: " + exception.Message, true));
        }
    }

    [RelayCommand]
    private void ToggleSettings() => IsSettingsOpen = !IsSettingsOpen;

    // Yazma alanına bir ipucu cümlesi ekler (örn. seçili öğelere atıf).
    public void AppendToInput(string text)
    {
        InputText = string.IsNullOrWhiteSpace(InputText) ? text : InputText.TrimEnd() + " " + text;
    }

    [RelayCommand]
    private Task RefreshAuth() => RefreshAuthAsync();

    [RelayCommand]
    private void AllowEdits()
    {
        var runtime = McpBridgeRuntime.Current;
        runtime.UpdateSettings(new McpSettings
        {
            EnableOnStartup = runtime.Settings.EnableOnStartup,
            AllowModelModifications = true,
            RequireRevitApproval = true,
            DiagnosticLogging = runtime.Settings.DiagnosticLogging
        });
        RefreshBridgeFlags();
    }

    private async Task RefreshAuthAsync()
    {
        var provider = SelectedProvider.Provider;
        AuthText = "Checking sign-in…";
        AuthChipText = "Checking…";
        IsSignedIn = false;
        var status = await Task.Run(() => provider.GetAuthStatusAsync(ExecutablePath(provider), CancellationToken.None));
        if (!ReferenceEquals(provider, SelectedProvider.Provider)) return;

        NeedsSignIn = status.State is AgentAuthState.SignedOut or AgentAuthState.NotInstalled;
        UsesApiKey = status.State == AgentAuthState.SignedInApiKey;
        IsSignedIn = status.State is AgentAuthState.SignedInSubscription or AgentAuthState.SignedInApiKey;
        AuthChipText = status.State switch
        {
            AgentAuthState.SignedInSubscription => "Signed in",
            AgentAuthState.SignedInApiKey => "API key",
            AgentAuthState.NotInstalled => "Not installed",
            AgentAuthState.SignedOut => "Signed out",
            _ => "Unknown"
        };
        AuthText = string.IsNullOrWhiteSpace(status.Account) ? status.Detail : $"{status.Detail} ({status.Account})";
    }

    /// <summary>Boş ekrandaki önerilen istemlerden birini gönderir.</summary>
    public void UseSuggestion(string text)
    {
        if (IsRunning || string.IsNullOrWhiteSpace(text)) return;
        InputText = text;
        if (SendCommand.CanExecute(null)) SendCommand.Execute(null);
    }

    public void SelectMode(AgentModeOption option)
    {
        SelectedMode = option;
        IsModeMenuOpen = false;
    }

    // Köprü henüz bir belge adı bilmiyorsa ortak "no-document" anahtarı kullanılır.
    private string CurrentDocumentKey() =>
        string.IsNullOrWhiteSpace(DocumentTitle)
        || DocumentTitle.StartsWith("Read when", StringComparison.Ordinal)
        || DocumentTitle.StartsWith("No active", StringComparison.Ordinal)
            ? "no-document"
            : DocumentTitle;

    private string? ExecutablePath(IAgentProvider provider) => provider.Id == "claude" ? _settings.ClaudePath : _settings.CodexPath;

    private static bool TryRegisterCodex(out string error)
    {
        error = string.Empty;
        try
        {
            new McpClientConfigurationService().ConfigureCodexCli();
            return true;
        }
        catch (Exception exception)
        {
            error = "Codex could not be connected to Modularis: " + exception.Message;
            return false;
        }
    }

    private void OnSelectionChanged(SelectionSnapshot snapshot) =>
        _dispatcher.BeginInvoke(new Action(() => ApplySelection(snapshot)));

    private void OnViewChanged(string viewText) =>
        _dispatcher.BeginInvoke(new Action(() => ActiveViewText = string.IsNullOrEmpty(viewText) ? "—" : viewText));

    private void ApplySelection(SelectionSnapshot snapshot)
    {
        _selection = snapshot;
        HasAnySelection = snapshot.Count > 0;
        HasSelection = SendSelection && snapshot.Count > 0 && snapshot.Key != _dismissedSelectionKey;
        SelectionText = snapshot.Count == 0
            ? string.Empty
            : (snapshot.Count == 1 ? "1 element" : $"{snapshot.Count} elements") + (snapshot.Summary.Length > 0 ? " · " + snapshot.Summary : string.Empty);
        SelectionChipText = snapshot.Count == 0 ? string.Empty : CountLabel(snapshot);
        SelectionStripText = snapshot.Count == 0 ? "None" : SelectionChipText;
        SelectionGroupTitle = snapshot.Count == 0 ? string.Empty : $"For the {CountLabel(snapshot)} you selected";
    }

    // "12 walls", "1 door", "5 elements"
    private static string CountLabel(SelectionSnapshot snapshot)
    {
        var category = snapshot.OnlyCategory;
        if (string.IsNullOrEmpty(category) || category == "Other")
            return snapshot.Count == 1 ? "1 element" : $"{snapshot.Count} elements";
        var lower = category!.ToLowerInvariant();
        if (snapshot.Count == 1 && lower.EndsWith("s", StringComparison.Ordinal) && lower.Length > 2) lower = lower.Substring(0, lower.Length - 1);
        return $"{snapshot.Count} {lower}";
    }

    // Bağlam şeridindeki Selection hücresi: seçimi gönder / gönderme.
    [RelayCommand]
    private void ToggleSelection()
    {
        if (HasSelection) DismissSelection();
        else
        {
            SendSelection = true;
            IncludeSelection();
        }
    }

    // Çipi kapatır; seçim değişince yeniden çıkar.
    [RelayCommand]
    private void DismissSelection()
    {
        _dismissedSelectionKey = _selection.Key;
        HasSelection = false;
    }

    // @ düğmesi: kapatılmış çipi geri getirir; seçim yoksa nasıl çalıştığını söyler.
    public void IncludeSelection()
    {
        _dismissedSelectionKey = string.Empty;
        ApplySelection(_selection);
        if (_selection.Count == 0)
            Items.Add(new ChatNoteItem("Select elements in Revit and they show up above the message box. They are sent with your next message.", false));
    }

    private string? BuildSelectionContext()
    {
        if (!SendSelection || !HasSelection || _selection.Count == 0) return null;
        var ids = string.Join(", ", _selection.Ids);
        var more = _selection.Count > _selection.Ids.Count ? $" (first {_selection.Ids.Count} of {_selection.Count})" : string.Empty;
        return $"[Revit context] The user currently has {_selection.Count} element(s) selected in Revit ({_selection.Summary}). " +
               $"Element ids{more}: {ids}. When the request says \"selected\", \"these\", \"this\" or \"them\", it means these elements. " +
               "Call get_selected_elements for details if you need them.\n\n[Request]\n";
    }

    private void OnBridgeStateChanged(object? sender, EventArgs e)
    {
        _dispatcher.BeginInvoke(new Action(() =>
        {
            DocumentTitle = McpBridgeRuntime.Current.ActiveDocumentTitle;
            RefreshBridgeFlags();
        }));
    }

    private void RefreshBridgeFlags()
    {
        var allowed = McpBridgeRuntime.Current.Settings.AllowModelModifications;
        BridgeReadOnly = SelectedMode.Mode != AgentMode.Ask && !allowed;
        CanEditModel = SelectedMode.Mode != AgentMode.Ask && allowed;
    }

    private void OnShutdownRequested()
    {
        McpBridgeRuntime.Current.StateChanged -= OnBridgeStateChanged;
        AgentUndo.Committed -= OnChangeCommitted;
        SelectionTracker.Changed -= OnSelectionChanged;
        _pendingApproval?.Decide(false);
        if (ReferenceEquals(Current, this)) Current = null;
        SelectionTracker.ViewChanged -= OnViewChanged;
        _runSource?.Cancel();
    }

    // Olaylar arka plan thread'inden gelir; bu metot arayüz thread'inde çalışır.
    private void Handle(string providerId, string sessionKey, AgentEvent agentEvent)
    {
        switch (agentEvent.Kind)
        {
            case AgentEventKind.SessionStarted:
                if (!string.IsNullOrWhiteSpace(agentEvent.SessionId))
                {
                    _host.Sessions.Set(sessionKey, agentEvent.SessionId!);
                    _chatSessionId = agentEvent.SessionId;
                    _chatProviderId = providerId;
                }
                if (!string.IsNullOrWhiteSpace(agentEvent.Model)) ModelName = FriendlyModel(agentEvent.Model!);
                break;

            case AgentEventKind.Thinking:
                StatusLine = "Thinking…";
                break;

            case AgentEventKind.Plan:
                FinishAssistantBubble();
                if (_currentPlan == null)
                {
                    _currentPlan = new ChatPlanItem();
                    Items.Add(_currentPlan);
                }

                _currentPlan.Update(agentEvent.PlanSteps);
                if (_currentPlan.CurrentStepText is { } step) StatusLine = step;
                break;

            case AgentEventKind.TextDelta:
                StatusLine = "Writing…";
                if (_currentAssistant == null || (agentEvent.MessageId != null && _currentAssistant.MessageId != agentEvent.MessageId))
                {
                    FinishAssistantBubble();
                    _currentAssistant = new ChatAssistantItem { MessageId = agentEvent.MessageId, ProviderName = ProviderLabel(providerId) };
                    Items.Add(_currentAssistant);
                }

                _currentAssistant.Text += agentEvent.Text;
                break;

            case AgentEventKind.MessageCompleted:
                if (_currentAssistant == null || (agentEvent.MessageId != null && _currentAssistant.MessageId != agentEvent.MessageId))
                {
                    FinishAssistantBubble();
                    _currentAssistant = new ChatAssistantItem { MessageId = agentEvent.MessageId, ProviderName = ProviderLabel(providerId) };
                    Items.Add(_currentAssistant);
                }

                _currentAssistant.Text = agentEvent.Text ?? string.Empty;
                FinishAssistantBubble();
                break;

            case AgentEventKind.ToolStarted:
                FinishAssistantBubble();
                var tool = FindOrAddTool(agentEvent.ToolCallId ?? Guid.NewGuid().ToString("N"), agentEvent.ToolName ?? "tool");
                if (!string.IsNullOrEmpty(agentEvent.ToolInput))
                {
                    tool.Input = agentEvent.ToolInput!;
                    tool.Title = ToolTitle(agentEvent.ToolName ?? "tool", agentEvent.ToolInput);
                }

                StatusLine = "Running " + tool.Title + "…";
                break;

            case AgentEventKind.ToolFinished:
                var finished = agentEvent.ToolCallId == null ? null : FindTool(agentEvent.ToolCallId);
                if (finished != null)
                {
                    finished.Output = agentEvent.Text ?? string.Empty;
                    finished.Status = agentEvent.IsError ? ChatToolStatus.Failed : ChatToolStatus.Done;
                    if (!agentEvent.IsError && finished.Title == "execute_revit_code"
                        && SavedToolStore.TryExtractExecuteCode(finished.Input, out var code, out var purpose))
                    {
                        finished.SavedCode = code;
                        finished.SavedPurpose = purpose;
                        finished.CanSaveAsTool = true;
                    }
                    var owner = Items.OfType<ChatToolGroupItem>().LastOrDefault(group => group.Tools.Contains(finished));
                    var insertAt = (owner == null ? Items.IndexOf(finished) : Items.IndexOf(owner)) + 1;
                    foreach (var image in agentEvent.Images)
                    {
                        var item = ChatImageItem.TryCreate(image.Base64);
                        if (item != null) Items.Insert(Math.Min(insertAt++, Items.Count), item);
                    }
                }

                break;

            case AgentEventKind.Status:
                if (!string.IsNullOrWhiteSpace(agentEvent.Text)) Items.Add(new ChatNoteItem(agentEvent.Text!, false));
                break;

            case AgentEventKind.AuthRequired:
                NeedsSignIn = true;
                AuthText = agentEvent.Text ?? "Sign-in required.";
                Items.Add(new ChatNoteItem((agentEvent.Text ?? "Sign-in required.") + " Use Sign in above.", true));
                break;

            case AgentEventKind.Error:
                ForgetSessionIfMissing(sessionKey, agentEvent.Text);
                Items.Add(new ChatNoteItem(agentEvent.Text ?? "Something went wrong.", true));
                break;

            case AgentEventKind.Result:
                if (agentEvent.IsError && !string.IsNullOrWhiteSpace(agentEvent.Text) && !NeedsSignIn)
                {
                    ForgetSessionIfMissing(sessionKey, agentEvent.Text);
                    Items.Add(new ChatNoteItem(agentEvent.Text!, true));
                }

                break;
        }
    }

    // Saklanan oturum program tarafında silinmişse sonraki mesaj yeni oturumla başlasın.
    private void ForgetSessionIfMissing(string sessionKey, string? text)
    {
        if (text == null) return;
        if (text.Contains("No conversation found", StringComparison.OrdinalIgnoreCase)
            || text.Contains("session", StringComparison.OrdinalIgnoreCase) && text.Contains("not found", StringComparison.OrdinalIgnoreCase))
            _host.Sessions.Remove(sessionKey);
    }

    private void FinishAssistantBubble()
    {
        if (_currentAssistant == null) return;
        _currentAssistant.IsStreaming = false;
        if (string.IsNullOrWhiteSpace(_currentAssistant.Text)) Items.Remove(_currentAssistant);
        _currentAssistant = null;
    }

    private ChatToolItem? FindTool(string id) =>
        Items.OfType<ChatToolGroupItem>().SelectMany(group => group.Tools).LastOrDefault(item => item.Id == id);

    private static string ProviderLabel(string providerId) => providerId == "codex" ? "Codex" : "Claude";

    private ChatToolItem FindOrAddTool(string id, string name)
    {
        var existing = FindTool(id);
        if (existing != null) return existing;

        _actionCount++;
        var item = new ChatToolItem(id) { Title = ToolTitle(name, null), IsWrite = name.Contains("modify", StringComparison.OrdinalIgnoreCase) };
        if (Items.LastOrDefault() is ChatToolGroupItem lastGroup) lastGroup.Add(item);
        else
        {
            var group = new ChatToolGroupItem();
            group.Add(item);
            Items.Add(group);
        }

        return item;
    }

    /// <summary>"mcp__modularis_revit__call_tool" + {"tool":"get_levels"} → "get_levels".</summary>
    internal static string ToolTitle(string name, string? inputJson)
    {
        var title = name.StartsWith(ToolPrefix, StringComparison.Ordinal) ? name.Substring(ToolPrefix.Length) : name;
        const string codexPrefix = "modularis_revit.";
        if (title.StartsWith(codexPrefix, StringComparison.Ordinal)) title = title.Substring(codexPrefix.Length);

        if ((title == "call_tool" || title == "call_modify_tool") && !string.IsNullOrWhiteSpace(inputJson))
        {
            try
            {
                using var document = JsonDocument.Parse(inputJson!);
                foreach (var key in new[] { "tool", "toolId", "tool_id", "name", "id" })
                {
                    if (document.RootElement.ValueKind == JsonValueKind.Object
                        && document.RootElement.TryGetProperty(key, out var value)
                        && value.ValueKind == JsonValueKind.String
                        && !string.IsNullOrWhiteSpace(value.GetString()))
                        return value.GetString()!;
                }
            }
            catch (JsonException)
            {
                // Girdi tam değilse genel ad kalır.
            }
        }

        return title;
    }

    public void RefreshSavedTools()
    {
        SavedTools.Clear();
        foreach (var item in SavedToolStore.List()) SavedTools.Add(item);
    }

    public void SaveToolFromChat(ChatToolItem item, string name)
    {
        if (string.IsNullOrWhiteSpace(item.SavedCode)) return;
        var saved = SavedToolStore.Save(name, item.SavedPurpose, item.SavedCode);
        item.CanSaveAsTool = false;
        item.IsSavedTool = true;
        RefreshSavedTools();
        StatusLine = $"Saved tool: {saved.Name}";
    }

    public void DeleteSavedTool(SavedToolRecord tool)
    {
        if (SavedToolStore.Delete(tool.Id)) RefreshSavedTools();
    }

    public void RunSavedToolDirect(SavedToolRecord tool)
    {
        var toolItem = new ChatToolItem("saved-" + Guid.NewGuid().ToString("N"))
        {
            Title = tool.Name,
            IsWrite = true,
            Input = tool.Description
        };
        var group = new ChatToolGroupItem();
        group.Add(toolItem);
        Items.Add(group);
        StatusLine = $"Running {tool.Name}…";

        SavedToolRunner.Run(tool, (outcome, err) => _dispatcher.BeginInvoke(() =>
        {
            toolItem.Output = string.IsNullOrWhiteSpace(outcome.Error)
                ? (string.IsNullOrWhiteSpace(outcome.Output) ? "Completed." : outcome.Output)
                : outcome.Error;
            toolItem.Status = outcome.Success ? ChatToolStatus.Done : ChatToolStatus.Failed;
            if (outcome.Success)
            {
                ChangeCount++;
                RefreshSavedTools();
                var text = string.IsNullOrWhiteSpace(outcome.Output)
                    ? $"**{tool.Name}** completed."
                    : $"**{tool.Name}** completed:\n```\n{outcome.Output.Trim()}\n```";
                Items.Add(new ChatAssistantItem { ProviderName = "Saved tool", Text = text, IsStreaming = false });
                StatusLine = $"Completed {tool.Name}";
            }
            else
            {
                Items.Add(new ChatNoteItem($"{tool.Name} failed: {err ?? outcome.Error}", true));
                StatusLine = $"Failed {tool.Name}";
            }
        }));
    }

    private static string FriendlyModel(string model)
    {
        var name = model.StartsWith("claude-", StringComparison.OrdinalIgnoreCase) ? model.Substring(7) : model;
        return name.Length > 24 ? name.Substring(0, 24) : name;
    }

    private static string FormatDuration(TimeSpan duration) =>
        $"{(int)duration.TotalMinutes}:{duration.Seconds:00}";
}
