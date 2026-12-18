using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Modularis.Revit.Mcp.Agent;

// Tools sayfası ve Model Check panosu.
public sealed partial class AgentPanelViewModel
{
    [ObservableProperty]
    private bool isToolsOpen;

    [ObservableProperty]
    private bool isCheckOpen;

    [ObservableProperty]
    private bool isChecking;

    [ObservableProperty]
    private string checkError = string.Empty;

    [ObservableProperty]
    private string checkTitle = string.Empty;

    [ObservableProperty]
    private string checkSubtitle = string.Empty;

    [ObservableProperty]
    private int checkScore;

    [ObservableProperty]
    private double scoreFraction;

    [ObservableProperty]
    private string checkScoreStatus = "ok";

    [ObservableProperty]
    private string scoreDeltaText = string.Empty;

    [ObservableProperty]
    private string checkFilter = "all";

    [ObservableProperty]
    private int criticalCount;

    [ObservableProperty]
    private int attentionCount;

    [ObservableProperty]
    private int passedCount;

    [ObservableProperty]
    private int totalChecks;

    [ObservableProperty]
    private string fixAllText = string.Empty;

    [ObservableProperty]
    private string fixAllGain = string.Empty;

    [ObservableProperty]
    private CheckCategory? selectedCategory;

    /// <summary>Tüm kontroller: önem sırasıyla (kritik, dikkat, geçti).</summary>
    public ObservableCollection<CheckCategory> CheckCategories { get; } = new();

    /// <summary>Seçili süzgece göre görünen kontroller.</summary>
    public ObservableCollection<CheckCategory> VisibleCategories { get; } = new();

    public ObservableCollection<CheckFigure> CheckFigures { get; } = new();
    public ObservableCollection<CheckIssue> CategoryIssues { get; } = new();
    public ObservableCollection<FixSuggestion> FixSuggestions { get; } = new();

    /// <summary>Tools sayfasındaki hazır iş akışları ("/" komutlarıyla aynı liste).</summary>
    public IEnumerable<SlashCommandItem> ToolCards => AllSlashCommands;

    public bool HasCheckResult => CheckCategories.Count > 0;
    public bool HasFixes => FixSuggestions.Count > 0;
    public bool IsFilterAll => CheckFilter == "all";
    public bool IsFilterCritical => CheckFilter == "fail";
    public bool IsFilterAttention => CheckFilter == "warn";
    public bool IsFilterPassed => CheckFilter == "ok";

    partial void OnCheckFilterChanged(string value)
    {
        OnPropertyChanged(nameof(IsFilterAll));
        OnPropertyChanged(nameof(IsFilterCritical));
        OnPropertyChanged(nameof(IsFilterAttention));
        OnPropertyChanged(nameof(IsFilterPassed));
        RefreshVisibleCategories();
    }

    [RelayCommand]
    private void ToggleTools()
    {
        IsHistoryOpen = false;
        IsSettingsOpen = false;
        IsToolsOpen = !IsToolsOpen;
    }

    [RelayCommand]
    private async Task OpenModelCheckAsync()
    {
        IsToolsOpen = false;
        IsCheckOpen = true;
        await RunModelCheckAsync();
    }

    [RelayCommand]
    private void CloseCheck() => IsCheckOpen = false;

    [RelayCommand]
    private async Task RunModelCheckAsync()
    {
        if (IsChecking) return;
        IsChecking = true;
        CheckError = string.Empty;
        try
        {
            var result = await ModelCheckRunner.RunAsync();
            if (!string.IsNullOrEmpty(result.Error))
            {
                CheckError = result.Error;
                return;
            }

            // Önceki çalıştırmaya göre değişim
            var previous = CheckHistory.Load(result.Title);
            foreach (var category in result.Categories)
                category.Delta = previous != null && previous.Counts.TryGetValue(category.Name, out var before) ? category.Count - before : null;
            ScoreDeltaText = previous == null
                ? "First run"
                : result.Score == previous.Score
                    ? "Same as last run"
                    : (result.Score > previous.Score ? "+" : "-") + Math.Abs(result.Score - previous.Score) + " since last run";
            CheckHistory.Save(result.Title, result.Score, result.Categories);

            CheckTitle = result.Title;
            CheckSubtitle = result.Title + " · checked " + DateTime.Now.ToString("HH:mm");
            CheckScore = result.Score;
            ScoreFraction = result.Score / 100.0;
            CheckScoreStatus = result.Score >= 80 ? "ok" : result.Score >= 50 ? "warn" : "fail";

            var ordered = result.Categories.OrderBy(StatusRank).ThenBy(c => c.Score).ToList();
            CheckCategories.Clear();
            foreach (var category in ordered) CheckCategories.Add(category);
            CriticalCount = ordered.Count(c => c.Status == "fail");
            AttentionCount = ordered.Count(c => c.Status == "warn");
            PassedCount = ordered.Count(c => c.Status == "ok");
            TotalChecks = ordered.Count;

            CheckFigures.Clear();
            foreach (var figure in result.Figures) CheckFigures.Add(figure);

            BuildFixSuggestions(ordered, result.Score);
            CheckFilter = "all";
            RefreshVisibleCategories();
            OnPropertyChanged(nameof(HasCheckResult));
            ShowCategory(ordered.FirstOrDefault());
        }
        catch (Exception exception)
        {
            CheckError = exception.Message;
        }
        finally
        {
            IsChecking = false;
        }
    }

    private static int StatusRank(CheckCategory category) => category.Status == "fail" ? 0 : category.Status == "warn" ? 1 : 2;

    private void RefreshVisibleCategories()
    {
        VisibleCategories.Clear();
        foreach (var category in CheckCategories)
            if (CheckFilter == "all" || category.Status == CheckFilter) VisibleCategories.Add(category);
    }

    /// <summary>Genel puan kontrol puanlarının ortalamasıdır: bir kontrolü 100'e çıkarmanın kazancı (100 - puan) / kontrol sayısı.</summary>
    private void BuildFixSuggestions(List<CheckCategory> ordered, int score)
    {
        FixSuggestions.Clear();
        var count = Math.Max(1, ordered.Count);
        foreach (var fix in ordered.Where(c => c.Status != "ok")
                     .Select(c => new FixSuggestion(c, Math.Max(1, (int)Math.Round((100 - c.Score) / (double)count))))
                     .OrderByDescending(f => f.Gain).Take(3))
            FixSuggestions.Add(fix);

        var gain = FixSuggestions.Sum(f => f.Gain);
        FixAllText = FixSuggestions.Count == 0 ? string.Empty : $"All {FixSuggestions.Count}: score {score} to {Math.Min(100, score + gain)}";
        FixAllGain = gain > 0 ? "+" + gain : string.Empty;
        OnPropertyChanged(nameof(HasFixes));
    }

    internal void SetFilter(string key) => CheckFilter = key;

    internal void ShowCategory(CheckCategory? category)
    {
        foreach (var item in CheckCategories) item.IsSelected = ReferenceEquals(item, category);
        SelectedCategory = category;
        CategoryIssues.Clear();
        if (category == null) return;
        foreach (var issue in category.Issues) CategoryIssues.Add(issue);
    }

    internal void SelectIssue(CheckIssue issue)
    {
        if (issue.CanSelect) RevitSelection.Select(issue.ElementIds);
    }

    internal void SelectAllInCategory()
    {
        if (SelectedCategory == null) return;
        RevitSelection.Select(SelectedCategory.Issues.SelectMany(i => i.ElementIds));
    }

    /// <summary>Seçili kontrol için ajana düzeltme isteği hazırlar; kullanıcı gözden geçirip gönderir.</summary>
    internal void AskAgentToFix() => AskAgentToFix(SelectedCategory);

    internal void AskAgentToFix(CheckCategory? category)
    {
        if (category == null) return;
        PrepareFixRequest(new[] { category });
    }

    internal void AskAgentToFixSuggestions() => PrepareFixRequest(FixSuggestions.Select(f => f.Category).ToList());

    /// <summary>Footer: sorunu olan tüm kontroller.</summary>
    internal void AskAgentToFixAll() => PrepareFixRequest(CheckCategories.Where(c => c.Status != "ok").ToList());

    private void PrepareFixRequest(IReadOnlyList<CheckCategory> categories)
    {
        if (categories.Count == 0) return;
        var builder = new StringBuilder();
        builder.Append(categories.Count == 1
            ? $"The model check found {categories[0].Summary} in \"{categories[0].Name}\". "
            : "The model check found these issues: " + string.Join("; ", categories.Select(c => $"{c.Name} ({c.Summary})")) + ". ");
        builder.Append("Explain the likely cause, propose a fix plan and preview it with dryRun first. Do not change anything until I approve.");
        InputText = builder.ToString();
        IsCheckOpen = false;
    }

    /// <summary>Panodaki sonucu düz metin rapora çevirir (panoya kopyalamak için).</summary>
    internal string BuildReportText()
    {
        var builder = new StringBuilder();
        builder.AppendLine($"Model check: {CheckTitle}");
        builder.AppendLine($"Score: {CheckScore}/100 ({CriticalCount} critical, {AttentionCount} need attention, {PassedCount} passed)");
        foreach (var figure in CheckFigures) builder.AppendLine($"{figure.Label}: {figure.Value}");
        builder.AppendLine();
        foreach (var category in CheckCategories)
            builder.AppendLine($"- [{(category.Status == "fail" ? "Critical" : category.Status == "warn" ? "Attention" : "Passed")}] {category.Name}: {category.Summary}");
        return builder.ToString();
    }

    internal void UseTool(SlashCommandItem tool)
    {
        IsToolsOpen = false;
        InputText = tool.Prompt;
    }
}
