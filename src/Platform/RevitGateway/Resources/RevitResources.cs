using ModelContextProtocol.Server;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Gateway.Bridge;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Gateway.Resources;

[McpServerResourceType]
public sealed class RevitResources
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly RevitBridgeClient _bridgeClient;

    public RevitResources(RevitBridgeClient bridgeClient)
    {
        _bridgeClient = bridgeClient;
    }

    [McpServerResource(
        UriTemplate = "modularis://revit/project-context",
        Name = "project_context",
        Title = "Active Revit Project Context",
        MimeType = "application/json")]
    public async Task<string> GetProjectContextAsync(CancellationToken cancellationToken)
    {
        var response = await _bridgeClient.InvokeAsync(
            McpProtocol.GetProjectContextToolId,
            "{}",
            cancellationToken).ConfigureAwait(false);
        return JsonSerializer.Serialize(response, JsonOptions);
    }

    [McpServerResource(
        UriTemplate = "modularis://revit/model/selection",
        Name = "model_selection",
        Title = "Current Revit Selection",
        MimeType = "application/json")]
    public async Task<string> GetSelectionAsync(CancellationToken cancellationToken)
    {
        var response = await _bridgeClient.InvokeAsync(
            McpProtocol.GetSelectedElementsToolId,
            "{}",
            cancellationToken).ConfigureAwait(false);
        return JsonSerializer.Serialize(response, JsonOptions);
    }

    [McpServerResource(
        UriTemplate = "modularis://revit/model/elements/{elementId}",
        Name = "element_context",
        Title = "Revit Element Context",
        MimeType = "application/json")]
    public async Task<string> GetElementContextAsync(string elementId, CancellationToken cancellationToken)
    {
        if (!long.TryParse(elementId, out var id))
            return JsonSerializer.Serialize(
                BridgeResponse.Failure(McpProtocol.GetElementContextToolId, "INVALID_ELEMENT_ID", "The resource elementId must be an integer."),
                JsonOptions);

        var arguments = JsonSerializer.Serialize(new { elementId = id }, JsonOptions);
        var response = await _bridgeClient.InvokeAsync(
            McpProtocol.GetElementContextToolId,
            arguments,
            cancellationToken).ConfigureAwait(false);
        return JsonSerializer.Serialize(response, JsonOptions);
    }

    [McpServerResource(
        UriTemplate = "modularis://revit/standards-context",
        Name = "standards_context",
        Title = "Active Revit Project Standards",
        MimeType = "application/json")]
    public async Task<string> GetProjectStandardsAsync(CancellationToken cancellationToken)
    {
        var response = await _bridgeClient.InvokeAsync(
            McpProtocol.GetProjectStandardsToolId,
            "{}",
            cancellationToken).ConfigureAwait(false);
        return JsonSerializer.Serialize(response, JsonOptions);
    }
}
