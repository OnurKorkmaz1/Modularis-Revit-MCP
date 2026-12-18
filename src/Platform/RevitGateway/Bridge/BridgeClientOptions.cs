namespace Modularis.Revit.Mcp.Gateway.Bridge;

public sealed class BridgeClientOptions
{
    public BridgeClientOptions(string[] args)
    {
        for (var index = 0; index < args.Length - 1; index++)
        {
            if (string.Equals(args[index], "--revit-pid", StringComparison.OrdinalIgnoreCase) &&
                int.TryParse(args[index + 1], out var processId))
            {
                RevitProcessId = processId;
            }
            else if (string.Equals(args[index], "--client-name", StringComparison.OrdinalIgnoreCase))
            {
                ClientName = args[index + 1];
            }
        }
    }

    public int? RevitProcessId { get; }
    public string ClientName { get; } = "MCP Client";
}
