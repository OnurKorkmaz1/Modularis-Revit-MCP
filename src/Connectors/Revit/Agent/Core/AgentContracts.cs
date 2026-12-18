namespace Modularis.Revit.Agent;

/// <summary>Panelin yazma yetkisi. Revit tarafındaki onay penceresi her modda ayrıca çalışır.</summary>
public enum AgentMode
{
    /// <summary>Yalnızca okuma ve soru-cevap; değiştiren araçlar kapalı.</summary>
    Ask,
    /// <summary>Model değişikliklerine izin verilir; araçlar dryRun ile önizleme yapar, Revit onay ister.</summary>
    Edit,
    /// <summary>Model değişikliklerine izin verilir; önizleme zorunlu tutulmaz (Revit onayı yine sorulur).</summary>
    Full
}

public enum AgentAuthState
{
    Unknown,
    NotInstalled,
    SignedOut,
    /// <summary>Üyelik (Claude Pro/Max, ChatGPT Plus/Pro) ile giriş yapılmış.</summary>
    SignedInSubscription,
    /// <summary>API anahtarıyla giriş: kullanıcı üyelik kullanmak istiyor, bu durum uyarı gerektirir.</summary>
    SignedInApiKey
}

public sealed record AgentAuthStatus(AgentAuthState State, string Detail, string? Account = null)
{
    public bool CanRun => State is AgentAuthState.SignedInSubscription or AgentAuthState.SignedInApiKey or AgentAuthState.Unknown;
}

public sealed record LoginLaunch(string FileName, IReadOnlyList<string> Arguments);

public sealed class AgentRunRequest
{
    public required string Prompt { get; init; }
    public required string WorkingDirectory { get; init; }
    /// <summary>Önceki oturumu sürdürmek için sağlayıcının oturum kimliği.</summary>
    public string? ResumeSessionId { get; init; }
    /// <summary>Modularis.MCP.Revit.Gateway.exe yolu.</summary>
    public required string GatewayPath { get; init; }
    public required int RevitProcessId { get; init; }
    public AgentMode Mode { get; init; } = AgentMode.Edit;
    public bool ClarifyFirst { get; init; }
    public string? Model { get; init; }
    /// <summary>Programın yolunu elle vermek için (otomatik bulunamazsa).</summary>
    public string? ExecutableOverride { get; init; }
    /// <summary>Sağlayıcıya özel ek argümanlar (ileri kullanıcı ayarı).</summary>
    public IReadOnlyList<string> ExtraArguments { get; init; } = Array.Empty<string>();
}

public sealed record AgentRunResult(int ExitCode, string? SessionId, bool Succeeded, bool AuthRequired, string? Error);

public interface IAgentProvider
{
    string Id { get; }
    string DisplayName { get; }

    Task<AgentAuthStatus> GetAuthStatusAsync(string? executableOverride, CancellationToken cancellationToken);

    /// <summary>Oturum açmak için çalıştırılacak komut (kullanıcı tarayıcıda giriş yapar). Program yoksa null.</summary>
    LoginLaunch? GetLoginLaunch(string? executableOverride);

    /// <summary>İstemi çalıştırır; olayları <paramref name="onEvent"/> ile (arka plan thread'inden) bildirir.</summary>
    Task<AgentRunResult> RunAsync(AgentRunRequest request, Action<AgentEvent> onEvent, CancellationToken cancellationToken);
}
