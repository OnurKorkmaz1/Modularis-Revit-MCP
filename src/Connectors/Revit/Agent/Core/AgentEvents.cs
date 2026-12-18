namespace Modularis.Revit.Agent;

public enum AgentEventKind
{
    /// <summary>Oturum kimliği ve model biliniyor (devam ettirmek için saklanır).</summary>
    SessionStarted,
    /// <summary>Asistan metninin yeni bir parçası.</summary>
    TextDelta,
    /// <summary>Bir asistan mesajı tamamlandı; <see cref="AgentEvent.Text"/> mesajın tamamıdır.</summary>
    MessageCompleted,
    Thinking,
    /// <summary>Ajanın çalışma planı (yapılacaklar listesi) güncellendi; <see cref="AgentEvent.PlanSteps"/> listenin tamamıdır.</summary>
    Plan,
    ToolStarted,
    ToolFinished,
    /// <summary>Kullanıcıya gösterilecek bilgi satırı (ör. bağlantı uyarısı).</summary>
    Status,
    /// <summary>Çalıştırma bitti (başarılı ya da hatalı).</summary>
    Result,
    /// <summary>Programda oturum açılmamış.</summary>
    AuthRequired,
    Error
}

public sealed record AgentImage(string MediaType, string Base64);

public enum AgentPlanState { Pending, InProgress, Done }

public sealed record AgentPlanStep(string Text, AgentPlanState State);

/// <summary>Sağlayıcıdan bağımsız, panele gösterilecek tek bir olay.</summary>
public sealed class AgentEvent
{
    public AgentEventKind Kind { get; init; }
    public string? SessionId { get; init; }
    public string? Model { get; init; }
    public string? MessageId { get; init; }
    public string? Text { get; init; }
    public string? ToolCallId { get; init; }
    public string? ToolName { get; init; }
    /// <summary>Aracın girdisi (ham JSON metni).</summary>
    public string? ToolInput { get; init; }
    public bool IsError { get; init; }
    public IReadOnlyList<AgentImage> Images { get; init; } = Array.Empty<AgentImage>();
    public IReadOnlyList<AgentPlanStep> PlanSteps { get; init; } = Array.Empty<AgentPlanStep>();
    public TimeSpan? Duration { get; init; }
    public int? Turns { get; init; }

    public static AgentEvent SessionStarted(string? sessionId, string? model) =>
        new() { Kind = AgentEventKind.SessionStarted, SessionId = sessionId, Model = model };

    public static AgentEvent TextDelta(string text, string? messageId) =>
        new() { Kind = AgentEventKind.TextDelta, Text = text, MessageId = messageId };

    public static AgentEvent MessageCompleted(string text, string? messageId) =>
        new() { Kind = AgentEventKind.MessageCompleted, Text = text, MessageId = messageId };

    public static AgentEvent Plan(IReadOnlyList<AgentPlanStep> steps) => new() { Kind = AgentEventKind.Plan, PlanSteps = steps };

    public static AgentEvent Thinking() => new() { Kind = AgentEventKind.Thinking };

    public static AgentEvent ToolStarted(string? id, string name, string? input) =>
        new() { Kind = AgentEventKind.ToolStarted, ToolCallId = id, ToolName = name, ToolInput = input };

    public static AgentEvent ToolFinished(string? id, string? text, bool isError, IReadOnlyList<AgentImage>? images = null) =>
        new() { Kind = AgentEventKind.ToolFinished, ToolCallId = id, Text = text, IsError = isError, Images = images ?? Array.Empty<AgentImage>() };

    public static AgentEvent Status(string text) => new() { Kind = AgentEventKind.Status, Text = text };

    public static AgentEvent Result(string? text, bool isError, string? sessionId, TimeSpan? duration, int? turns) =>
        new() { Kind = AgentEventKind.Result, Text = text, IsError = isError, SessionId = sessionId, Duration = duration, Turns = turns };

    public static AgentEvent AuthRequired(string text) =>
        new() { Kind = AgentEventKind.AuthRequired, Text = text, IsError = true };

    public static AgentEvent Error(string text) => new() { Kind = AgentEventKind.Error, Text = text, IsError = true };
}
