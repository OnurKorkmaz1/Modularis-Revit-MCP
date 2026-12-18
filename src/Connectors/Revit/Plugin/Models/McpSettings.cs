namespace Modularis.Revit.Mcp.Models;

public sealed class McpSettings
{
    public bool EnableOnStartup { get; set; } = true;
    public bool AllowModelModifications { get; set; }
    public bool RequireRevitApproval { get; set; } = true;
    public bool DiagnosticLogging { get; set; }
}

public enum McpBridgeState
{
    Disabled,
    Ready,
    Connected,
    Disconnected,
    Error
}
