using CommunityToolkit.Mvvm.ComponentModel;
using Modularis.Revit.Agent;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows.Media.Imaging;

namespace Modularis.Revit.Mcp.Agent;

public abstract class ChatItem : ObservableObject
{
}

public sealed class ChatUserItem : ChatItem
{
    public ChatUserItem(string text) => Text = text;
    public string Text { get; }
    public string? ContextLabel { get; init; }
}

public sealed partial class ChatAssistantItem : ChatItem
{
    public string? MessageId { get; set; }
    public string ProviderName { get; set; } = "Assistant";
    [ObservableProperty] private string text = string.Empty;
    [ObservableProperty] private bool isStreaming = true;
    [ObservableProperty] private bool canRegenerate;
}

/// <summary>Mesaja eklenen metin dosyası.</summary>
public sealed record AttachmentItem(string Name, string Text, string SizeText);

public enum ChatToolStatus
{
    Running,
    Done,
    Failed
}

public sealed partial class ChatToolItem : ChatItem
{
    public ChatToolItem(string id) => Id = id;

    public string Id { get; }
    public bool IsWrite { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FriendlyTitle))]
    private string title = string.Empty;

    /// <summary>"get_selected_elements" → "Get selected elements".</summary>
    public string FriendlyTitle
    {
        get
        {
            var text = (Title ?? string.Empty).Replace('_', ' ').Replace('.', ' ').Trim();
            return text.Length == 0 ? "Tool" : char.ToUpperInvariant(text[0]) + text.Substring(1);
        }
    }

    [ObservableProperty] private string input = string.Empty;
    [ObservableProperty] private string output = string.Empty;
    [ObservableProperty] private bool canSaveAsTool;
    [ObservableProperty] private bool isSavedTool;
    public string SavedCode { get; set; } = string.Empty;
    public string SavedPurpose { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusGlyph))]
    [NotifyPropertyChangedFor(nameof(IsAwaitingApproval))]
    private ChatToolStatus status = ChatToolStatus.Running;

    [ObservableProperty] private string durationText = string.Empty;

    private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();

    /// <summary>Yazma aracı çalışırken Revit onay penceresi bekler.</summary>
    public bool IsAwaitingApproval => IsWrite && Status == ChatToolStatus.Running;

    partial void OnStatusChanged(ChatToolStatus value)
    {
        if (value == ChatToolStatus.Running) return;
        _clock.Stop();
        DurationText = _clock.Elapsed.TotalSeconds.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "s";
    }

    public string StatusGlyph => Status switch
    {
        ChatToolStatus.Done => IsWrite ? "✎" : "✓",
        ChatToolStatus.Failed => "✕",
        _ => "…"
    };
}

public sealed class ChatImageItem : ChatItem
{
    private ChatImageItem(BitmapSource image) => Image = image;

    public BitmapSource Image { get; }

    public static ChatImageItem? TryCreate(string base64)
    {
        try
        {
            var bytes = Convert.FromBase64String(base64);
            var bitmap = new BitmapImage();
            using var stream = new MemoryStream(bytes);
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.StreamSource = stream;
            bitmap.EndInit();
            bitmap.Freeze();
            return new ChatImageItem(bitmap);
        }
        catch (Exception)
        {
            return null;
        }
    }
}

public sealed class ChatNoteItem : ChatItem
{
    public ChatNoteItem(string text, bool isError)
    {
        Text = text;
        IsError = isError;
    }

    public string Text { get; }
    public bool IsError { get; }
}

/// <summary>Panelde onay: ajan modeli değiştirmek istiyor; kişi Apply ya da Skip der.</summary>
public sealed partial class ChatApprovalItem : ChatItem
{
    public ChatApprovalItem(string toolId, string detail, string? documentTitle)
    {
        ToolId = toolId;
        Detail = detail;
        DocumentTitle = documentTitle ?? string.Empty;
        var text = toolId.Replace('_', ' ').Trim();
        Title = text.Length == 0 ? "Change the model" : char.ToUpperInvariant(text[0]) + text.Substring(1);
    }

    public string ToolId { get; }
    public string Title { get; }
    public string Detail { get; }
    public string DocumentTitle { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPending))]
    [NotifyPropertyChangedFor(nameof(ResultText))]
    private bool? decision;

    public bool IsPending => Decision == null;
    public string ResultText => Decision switch { true => "Applied", false => "Skipped", _ => string.Empty };

    public event Action<bool>? Decided;

    public void Decide(bool apply)
    {
        if (Decision != null) return;
        Decision = apply;
        Decided?.Invoke(apply);
    }
}

public sealed partial class ChatPlanStep : ObservableObject
{
    public ChatPlanStep(string text, AgentPlanState state)
    {
        Text = text;
        State = state;
    }

    public string Text { get; }
    [ObservableProperty] private AgentPlanState state;
}

/// <summary>Ajanın çalışma planı: adımlar işaretlenerek ilerler, tek kart olarak güncellenir.</summary>
public sealed partial class ChatPlanItem : ChatItem
{
    public ObservableCollection<ChatPlanStep> Steps { get; } = new();
    [ObservableProperty] private string summary = string.Empty;
    [ObservableProperty] private string stateText = string.Empty;
    [ObservableProperty] private bool isComplete;
    [ObservableProperty] private bool isExpanded = true;
    [ObservableProperty] private string counter = string.Empty;
    [ObservableProperty] private double progress;

    public void Update(IReadOnlyList<AgentPlanStep> steps)
    {
        for (var index = 0; index < steps.Count; index++)
        {
            if (index < Steps.Count && Steps[index].Text == steps[index].Text) Steps[index].State = steps[index].State;
            else if (index < Steps.Count) Steps[index] = new ChatPlanStep(steps[index].Text, steps[index].State);
            else Steps.Add(new ChatPlanStep(steps[index].Text, steps[index].State));
        }

        while (Steps.Count > steps.Count) Steps.RemoveAt(Steps.Count - 1);

        var done = Steps.Count(step => step.State == AgentPlanState.Done);
        Summary = $"{done} of {Steps.Count}";
        Counter = $"{done}/{Steps.Count}";
        Progress = Steps.Count == 0 ? 0 : (double)done / Steps.Count;
        IsComplete = Steps.Count > 0 && done == Steps.Count;
        StateText = IsComplete ? "Done" : "In progress";
    }

    /// <summary>Çalışma bittiğinde yarım kalan adımlar "devam ediyor" görünmesin.</summary>
    public string? CurrentStepText => Steps.FirstOrDefault(step => step.State == AgentPlanState.InProgress)?.Text;
}

/// <summary>Art arda gelen araç çağrıları tek satırda toplanır ("Used 3 tools"), tıklayınca ayrıntılar açılır.</summary>
public sealed partial class ChatToolGroupItem : ChatItem
{
    public ObservableCollection<ChatToolItem> Tools { get; } = new();
    [ObservableProperty] private string summary = string.Empty;
    [ObservableProperty] private bool hasRunning;
    [ObservableProperty] private bool isExpanded;

    public void Add(ChatToolItem tool)
    {
        Tools.Add(tool);
        tool.PropertyChanged += OnToolChanged;
        Refresh();
    }

    private void OnToolChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ChatToolItem.Status) or nameof(ChatToolItem.Title)) Refresh();
    }

    private void Refresh()
    {
        var running = Tools.LastOrDefault(tool => tool.Status == ChatToolStatus.Running);
        HasRunning = running != null;
        Summary = running != null
            ? running.Title
            : Tools.Count == 1 ? "Used 1 tool · " + Tools[0].Title : $"Used {Tools.Count} tools";
    }
}
