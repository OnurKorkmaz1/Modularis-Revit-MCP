using Autodesk.Revit.UI;
using CommunityToolkit.Mvvm.ComponentModel;
using Modularis.Revit.Mcp.Bridge;
using Modularis.Revit.Mcp.Compatibility;
using Modularis.Revit.Mcp.Contracts;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace Modularis.Revit.Mcp.Agent;

/// <summary>Bir kontrol bulgusu. ElementIds doluysa Revit'te seçilebilir.</summary>
public sealed record CheckIssue(string Title, string Detail, long[] ElementIds)
{
    public bool CanSelect => ElementIds.Length > 0;
}

/// <summary>
/// Kontrol: 0-100 puan, durum (ok / warn / fail) ve bulgular.
/// "ok" yalnızca sorun sayısı 0 iken olur; en az bir sorun varsa puan en çok 79 olur.
/// </summary>
public sealed class CheckCategory : ObservableObject
{
    private bool _isSelected;

    public string Name { get; init; } = string.Empty;
    public string Hint { get; init; } = string.Empty;
    public string FixTitle { get; init; } = string.Empty;
    public string Unit { get; init; } = string.Empty;
    public int Count { get; init; }
    public int Total { get; init; }
    public int Score { get; init; }
    public string? CountLabel { get; init; }
    public bool ShowDelta { get; init; } = true;

    /// <summary>Önceki çalıştırmaya göre değişim (yoksa null).</summary>
    public int? Delta { get; set; }

    public List<CheckIssue> Issues { get; } = new();

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public string Status => Score >= 80 ? "ok" : Score >= 50 ? "warn" : "fail";
    public double Fraction => Score / 100.0;
    public string CountText => CountLabel ?? Count.ToString("N0");

    public string DeltaText =>
        ShowDelta && Delta is int d && d != 0 ? (d < 0 ? "↓ " : "↑ ") + Math.Abs(d).ToString("N0") : string.Empty;

    public string Summary =>
        CountLabel ?? (Total > 0 ? $"{Count:N0} of {Total:N0} {Unit}".TrimEnd() : $"{Count:N0} {Unit}".TrimEnd());

    public int ElementCount => Issues.SelectMany(i => i.ElementIds).Distinct().Count();
    public bool HasElements => ElementCount > 0;
    public string SelectText => HasElements ? $"Select {ElementCount:N0}" : "Nothing to select";
}

/// <summary>Önerilen düzeltme: puana en çok katkı yapan kontroller önce gelir.</summary>
public sealed record FixSuggestion(CheckCategory Category, int Gain)
{
    public string Title => Category.FixTitle;
    public string Detail => Category.Summary;
    public string GainText => "+" + Gain;
    public string Status => Category.Status;
}

public sealed record CheckFigure(string Label, string Value);

public sealed class ModelCheckResult
{
    public string Error { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public int Score { get; set; }
    public List<CheckCategory> Categories { get; } = new();
    public List<CheckFigure> Figures { get; } = new();
}

/// <summary>Son çalıştırmanın sonuçları: "önceki çalıştırmaya göre" değişimi için modele göre saklanır.</summary>
internal static class CheckHistory
{
    public sealed class Snapshot
    {
        public int Score { get; set; }
        public Dictionary<string, int> Counts { get; set; } = new();
    }

    private static string PathFor(string title)
    {
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Modularis", "ModelCheck");
        var safe = new string((title ?? string.Empty).Select(c => char.IsLetterOrDigit(c) ? c : '_').ToArray());
        if (safe.Length == 0) safe = "model";
        if (safe.Length > 80) safe = safe.Substring(0, 80);
        return Path.Combine(folder, safe + ".json");
    }

    public static Snapshot? Load(string title)
    {
        try
        {
            var path = PathFor(title);
            return File.Exists(path) ? JsonSerializer.Deserialize<Snapshot>(File.ReadAllText(path)) : null;
        }
        catch (Exception) { return null; }
    }

    public static void Save(string title, int score, IEnumerable<CheckCategory> categories)
    {
        try
        {
            var path = PathFor(title);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var snapshot = new Snapshot { Score = score };
            foreach (var category in categories) snapshot.Counts[category.Name] = category.Count;
            File.WriteAllText(path, JsonSerializer.Serialize(snapshot));
        }
        catch (Exception)
        {
            // Geçmiş kaydı yardımcıdır; yazılamazsa sessizce atlanır.
        }
    }
}

/// <summary>
/// Model kontrolü: mevcut okuma araçlarını (uyarılar, view/family/CAD denetimi, dosya raporu) ve birkaç doğrudan
/// Revit API okumasını (grid/level, oda, link, dosya boyutu) panelden çalıştırır. Hiçbiri modeli değiştirmez.
/// Revit API'sine yalnızca Revit iş parçacığından erişilir; bu yüzden ExternalEvent kullanılır.
/// </summary>
internal static class ModelCheckRunner
{
    private static readonly ConcurrentQueue<TaskCompletionSource<ModelCheckResult>> Requests = new();
    private static ExternalEvent? _event;

    public static bool IsAvailable => _event != null;

    /// <summary>Application.OnStartup içinde çağrılır.</summary>
    public static void Initialize()
    {
        if (_event != null) return;
        _event = ExternalEvent.Create(new Handler());
    }

    public static Task<ModelCheckResult> RunAsync()
    {
        var source = new TaskCompletionSource<ModelCheckResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        if (_event == null)
        {
            source.SetResult(new ModelCheckResult { Error = "Revit is not ready." });
            return source.Task;
        }

        Requests.Enqueue(source);
        _event.Raise();
        return source.Task;
    }

    private sealed class Handler : IExternalEventHandler
    {
        public void Execute(UIApplication app)
        {
            while (Requests.TryDequeue(out var source))
            {
                try { source.TrySetResult(Build(app)); }
                catch (Exception exception) { source.TrySetResult(new ModelCheckResult { Error = exception.Message }); }
            }
        }

        public string GetName() => "Modularis Agent – Model check";
    }

    private static BridgeResponse Call(UIApplication app, string toolId, string argumentsJson)
    {
        var request = new BridgeRequest { ToolId = toolId, ArgumentsJson = argumentsJson };
        return McpBridgeRuntime.Current.Registry.Execute(app, request);
    }

    private static ModelCheckResult Build(UIApplication app)
    {
        var report = Call(app, McpProtocol.GetModelFileReportToolId, "{}");
        if (!report.Success) return new ModelCheckResult { Error = string.IsNullOrWhiteSpace(report.Summary) ? "No active model." : report.Summary };

        var result = new ModelCheckResult();
        var file = Data(report);
        result.Title = Str(Child(file, "title"));
        var counts = Child(file, "counts");
        result.Figures.Add(new CheckFigure("Elements", Int(Child(counts, "elements")).ToString("N0")));
        result.Figures.Add(new CheckFigure("Warnings", Int(Child(counts, "warnings")).ToString("N0")));
        result.Figures.Add(new CheckFigure("Views", Int(Child(counts, "views")).ToString("N0")));
        result.Figures.Add(new CheckFigure("Sheets", Int(Child(counts, "sheets")).ToString("N0")));

        // Uyarılar: aynı açıklamaya sahip olanlar gruplanır.
        var warnings = Data(Call(app, McpProtocol.GetWarningsToolId, "{}"));
        var warningCount = Int(Child(warnings, "count"));
        var warningCategory = new CheckCategory
        {
            Name = "Warnings", Hint = "Revit's own warning list", FixTitle = "Resolve model warnings", Unit = "warnings",
            Count = warningCount, Score = ScoreFor(warningCount, 100.0 - warningCount * 0.5)
        };
        foreach (var group in Array(Child(warnings, "warnings"))
                     .GroupBy(w => Str(Child(w, "description")))
                     .OrderByDescending(g => g.Count()).Take(15))
        {
            var ids = group.SelectMany(w => Longs(Child(w, "failingElementIds"))).Distinct().Take(300).ToArray();
            var severity = Str(Child(group.First(), "severity"));
            warningCategory.Issues.Add(new CheckIssue(Shorten(group.Key, 140), group.Count() + " × " + severity, ids));
        }
        result.Categories.Add(warningCategory);

        // Görünümler ve paftalar ("sheet'e konmamış view" bilerek yok)
        var views = Data(Call(app, McpProtocol.AuditViewsToolId, "{\"limit\":100}"));
        var viewTotal = Int(Child(Child(views, "totals"), "views"));
        result.Categories.Add(FromItems("No template", "Views without a view template", "Apply a view template", "views",
            Child(views, "withoutViewTemplate"), viewTotal, viewTotal, "viewId", "name", "type"));
        var sheetTotal = Int(Child(Child(views, "totals"), "sheets"));
        result.Categories.Add(FromItems("Empty sheets", "Sheets with no views or schedules", "Delete empty sheets", "sheets",
            Child(views, "emptySheets"), sheetTotal, sheetTotal, "sheetId", "number", "name"));

        // Aileler
        var families = Data(Call(app, McpProtocol.AuditFamiliesToolId, "{\"limit\":100}"));
        var familyTotal = Int(Child(Child(families, "totals"), "families"));
        result.Categories.Add(FromItems("In-place", "In-place families are heavy and not reusable", "Replace in-place families", "families",
            Child(families, "inPlaceFamilies"), familyTotal / 10 + 1, familyTotal, null, "name", "category"));
        result.Categories.Add(FromItems("Unused families", "Loaded but never placed", "Purge unused families", "families",
            Child(families, "unusedFamilies"), familyTotal, familyTotal, null, "name", "category"));

        // CAD
        var cad = Data(Call(app, McpProtocol.AuditCadImportsToolId, "{\"limit\":100}"));
        var imported = Int(Child(cad, "imported"));
        var cadCategory = new CheckCategory
        {
            Name = "Imported CAD", Hint = "Imports bloat the model; prefer links", FixTitle = "Replace CAD imports with links", Unit = "imports",
            Count = imported, Score = ScoreFor(imported, 100 - imported * 20)
        };
        foreach (var item in Array(Child(cad, "items")))
        {
            if (Bool(Child(item, "isLinked"))) continue;
            var id = Long(Child(item, "elementId"));
            cadCategory.Issues.Add(new CheckIssue(Str(Child(item, "name")), "Imported", id > 0 ? new[] { id } : System.Array.Empty<long>()));
        }
        result.Categories.Add(cadCategory);

        // Doğrudan Revit API okumaları: her biri bağımsız; biri başarısız olursa diğerleri etkilenmez.
        var document = app.ActiveUIDocument?.Document;
        if (document != null)
        {
            TryAdd(result, () => UnpinnedGridsAndLevels(document));
            TryAdd(result, () => BadRooms(document));
            TryAdd(result, () => LinkIssues(document));
            TryAdd(result, () => FileSize(document));
        }

        result.Score = result.Categories.Count == 0 ? 0 : (int)Math.Round(result.Categories.Average(c => (double)c.Score));
        return result;
    }

    private static void TryAdd(ModelCheckResult result, Func<CheckCategory?> build)
    {
        try
        {
            var category = build();
            if (category != null) result.Categories.Add(category);
        }
        catch (Exception)
        {
            // Bu kontrol okunamadıysa listeden çıkar; diğerleri çalışmaya devam eder.
        }
    }

    private static CheckCategory UnpinnedGridsAndLevels(Autodesk.Revit.DB.Document document)
    {
        var elements = new List<Autodesk.Revit.DB.Element>();
        elements.AddRange(new Autodesk.Revit.DB.FilteredElementCollector(document).OfClass(typeof(Autodesk.Revit.DB.Grid)).ToElements());
        elements.AddRange(new Autodesk.Revit.DB.FilteredElementCollector(document).OfClass(typeof(Autodesk.Revit.DB.Level)).ToElements());
        var unpinned = elements.Where(e => !e.Pinned).ToList();
        var category = new CheckCategory
        {
            Name = "Unpinned grids", Hint = "Unpinned grids and levels can be moved by accident", FixTitle = "Pin grids and levels",
            Unit = "grids and levels", Count = unpinned.Count, Total = elements.Count,
            Score = ScoreFor(unpinned.Count, Share(unpinned.Count, elements.Count))
        };
        foreach (var element in unpinned.Take(100))
        {
            var kind = element is Autodesk.Revit.DB.Level ? "Level" : "Grid";
            category.Issues.Add(new CheckIssue(element.Name, kind, new[] { ElementIdCompat.ToInt64(element.Id) }));
        }
        return category;
    }

    private static CheckCategory BadRooms(Autodesk.Revit.DB.Document document)
    {
        var rooms = new Autodesk.Revit.DB.FilteredElementCollector(document)
            .OfCategory(Autodesk.Revit.DB.BuiltInCategory.OST_Rooms)
            .WhereElementIsNotElementType()
            .OfType<Autodesk.Revit.DB.Architecture.Room>()
            .ToList();
        var bad = rooms.Where(room => room.Location == null || room.Area <= 0).ToList();
        var category = new CheckCategory
        {
            Name = "Bad rooms", Hint = "Rooms that are not placed or not enclosed", FixTitle = "Fix unplaced and unenclosed rooms",
            Unit = "rooms", Count = bad.Count, Total = rooms.Count,
            Score = ScoreFor(bad.Count, Share(bad.Count, rooms.Count))
        };
        foreach (var room in bad.Take(100))
        {
            var detail = room.Location == null ? "Not placed" : "Not enclosed";
            category.Issues.Add(new CheckIssue((room.Number + " " + room.Name).Trim(), detail, new[] { ElementIdCompat.ToInt64(room.Id) }));
        }
        return category;
    }

    private static CheckCategory LinkIssues(Autodesk.Revit.DB.Document document)
    {
        var links = new Autodesk.Revit.DB.FilteredElementCollector(document)
            .OfClass(typeof(Autodesk.Revit.DB.RevitLinkType))
            .Cast<Autodesk.Revit.DB.RevitLinkType>()
            .ToList();
        var bad = links.Where(link => IsBadLinkStatus(link.GetLinkedFileStatus().ToString())).ToList();
        var category = new CheckCategory
        {
            Name = "Link issues", Hint = "Links that are unloaded, missing or failed to import", FixTitle = "Reload or repair links",
            Unit = "links", Count = bad.Count, Total = links.Count,
            Score = ScoreFor(bad.Count, Share(bad.Count, links.Count))
        };
        foreach (var link in bad.Take(50))
            category.Issues.Add(new CheckIssue(link.Name, link.GetLinkedFileStatus().ToString(), System.Array.Empty<long>()));
        return category;
    }

    private static bool IsBadLinkStatus(string status) =>
        status == "NotFound" || status == "Unloaded" || status == "ImportFailed" || status == "InClosedWorkset";

    private static CheckCategory? FileSize(Autodesk.Revit.DB.Document document)
    {
        var path = document.PathName;
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return null;
        var megabytes = (int)Math.Round(new FileInfo(path).Length / 1048576.0);
        return new CheckCategory
        {
            Name = "File size", Hint = "Large files open and synchronize slowly", FixTitle = "Reduce file size",
            Count = megabytes, CountLabel = megabytes.ToString("N0") + " MB", ShowDelta = false,
            Score = Clamp(megabytes <= 200 ? 100 : 100 - (megabytes - 200) * 0.2)
        };
    }

    /// <summary>Sorun oranına göre puan: 0 sorun = 100.</summary>
    private static double Share(int bad, int total) => 100.0 * (1.0 - Math.Min(1.0, bad / (double)Math.Max(1, total)));

    /// <summary>En az bir sorun varsa durum "ok" olamaz (puan en çok 79).</summary>
    private static int ScoreFor(int count, double raw) => count > 0 ? Math.Min(79, Clamp(raw)) : Clamp(raw);

    private static CheckCategory FromItems(string name, string hint, string fixTitle, string unit, JsonElement? node,
        int scoringTotal, int population, string? idProperty, string titleProperty, string detailProperty)
    {
        var count = Int(Child(node, "count"));
        // Denetim toplamı bazı view türlerini saymayabilir; pay hiçbir zaman paydadan büyük görünmesin.
        var total = Math.Max(population, count);
        var category = new CheckCategory
        {
            Name = name, Hint = hint, FixTitle = fixTitle, Unit = unit, Count = count, Total = total,
            Score = ScoreFor(count, Share(count, Math.Max(scoringTotal, count)))
        };
        foreach (var item in Array(Child(node, "items")))
        {
            var title = Str(Child(item, titleProperty));
            var detail = Str(Child(item, detailProperty));
            long[] ids = System.Array.Empty<long>();
            if (idProperty != null)
            {
                var id = Long(Child(item, idProperty));
                if (id > 0) ids = new[] { id };
            }
            category.Issues.Add(new CheckIssue(string.IsNullOrWhiteSpace(title) ? "(no name)" : title, detail, ids));
        }
        return category;
    }

    // ---- JSON yardımcıları ----
    private static JsonElement? Data(BridgeResponse response)
    {
        if (response == null || !response.Success) return null;
        try { return JsonSerializer.SerializeToElement(response.Data); }
        catch (Exception) { return null; }
    }

    private static JsonElement? Child(JsonElement? element, string name)
    {
        if (element is JsonElement e && e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var child)) return child;
        return null;
    }

    private static IEnumerable<JsonElement> Array(JsonElement? element)
    {
        if (element is JsonElement e && e.ValueKind == JsonValueKind.Array) return e.EnumerateArray().ToList();
        return System.Array.Empty<JsonElement>();
    }

    private static long[] Longs(JsonElement? element) => Array(element).Where(x => x.ValueKind == JsonValueKind.Number).Select(x => x.GetInt64()).ToArray();
    private static int Int(JsonElement? element) => element is JsonElement e && e.ValueKind == JsonValueKind.Number && e.TryGetInt32(out var n) ? n : 0;
    private static long Long(JsonElement? element) => element is JsonElement e && e.ValueKind == JsonValueKind.Number && e.TryGetInt64(out var n) ? n : 0;
    private static bool Bool(JsonElement? element) => element is JsonElement e && e.ValueKind == JsonValueKind.True;
    private static string Str(JsonElement? element) => element is JsonElement e && e.ValueKind == JsonValueKind.String ? (e.GetString() ?? string.Empty) : string.Empty;
    private static int Clamp(double value) => (int)Math.Round(Math.Max(0, Math.Min(100, value)));
    private static string Shorten(string text, int max) => text.Length <= max ? text : text.Substring(0, max - 1) + "…";
}
