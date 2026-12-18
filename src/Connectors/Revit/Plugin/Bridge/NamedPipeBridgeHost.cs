using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Models;
using System;
using System.IO;
using System.IO.Pipes;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Modularis.Revit.Mcp.Bridge;

public sealed class NamedPipeBridgeHost : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly McpExternalEventDispatcher _dispatcher;
    private readonly string _sessionToken;
    private readonly CancellationTokenSource _shutdown = new();
    private Task? _listenerTask;

    public NamedPipeBridgeHost(McpExternalEventDispatcher dispatcher, string pipeName, string sessionToken)
    {
        _dispatcher = dispatcher;
        PipeName = pipeName;
        _sessionToken = sessionToken;
    }

    public string PipeName { get; }
    public event EventHandler<McpBridgeConnectionEventArgs>? ConnectionChanged;

    public void Start() => _listenerTask = Task.Run(() => ListenAsync(_shutdown.Token));

    private async Task ListenAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            NamedPipeServerStream? pipe = null;
            try
            {
                pipe = new NamedPipeServerStream(PipeName, PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances,
                    PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await pipe.WaitForConnectionAsync(cancellationToken).ConfigureAwait(false);
                _ = HandleConnectionAsync(pipe, cancellationToken);
                pipe = null;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                pipe?.Dispose();
                break;
            }
            catch (Exception exception)
            {
                pipe?.Dispose();
                ConnectionChanged?.Invoke(this, new McpBridgeConnectionEventArgs(McpBridgeState.Error, string.Empty, exception.Message));
                await Task.Delay(500, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private async Task HandleConnectionAsync(NamedPipeServerStream pipe, CancellationToken shutdownToken)
    {
        using (pipe)
        using (var reader = new StreamReader(pipe, leaveOpen: true))
        using (var writer = new StreamWriter(pipe, leaveOpen: true) { AutoFlush = true })
        {
            try
            {
                var line = await reader.ReadLineAsync(shutdownToken).ConfigureAwait(false);
                var request = string.IsNullOrWhiteSpace(line)
                    ? null
                    : JsonSerializer.Deserialize<BridgeRequest>(line, JsonOptions);

                if (request == null)
                {
                    await WriteResponseAsync(writer, BridgeResponse.Failure(string.Empty, "INVALID_ARGUMENT", "Invalid bridge request.")).ConfigureAwait(false);
                    return;
                }
                if (!FixedTimeEquals(request.SessionToken, _sessionToken))
                {
                    await WriteResponseAsync(writer, BridgeResponse.Failure(request.ToolId, "UNAUTHORIZED_CLIENT", "The MCP bridge session token is invalid.")).ConfigureAwait(false);
                    return;
                }

                ConnectionChanged?.Invoke(this, new McpBridgeConnectionEventArgs(McpBridgeState.Connected, request.ClientName, string.Empty, request.ToolId));
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(shutdownToken);
                timeout.CancelAfter(TimeSpan.FromSeconds(30));
                var response = await _dispatcher.EnqueueAsync(request, timeout.Token).ConfigureAwait(false);
                await WriteResponseAsync(writer, response).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                await WriteResponseAsync(writer, BridgeResponse.Failure(string.Empty, "REQUEST_TIMEOUT", "The Revit request timed out.")).ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                await WriteResponseAsync(writer, BridgeResponse.Failure(string.Empty, "BRIDGE_ERROR", exception.Message)).ConfigureAwait(false);
            }
            finally
            {
                ConnectionChanged?.Invoke(this, new McpBridgeConnectionEventArgs(McpBridgeState.Disconnected, string.Empty, string.Empty));
            }
        }
    }

    private static Task WriteResponseAsync(StreamWriter writer, BridgeResponse response) =>
        writer.WriteLineAsync(JsonSerializer.Serialize(response, JsonOptions));

    private static bool FixedTimeEquals(string left, string right)
    {
        if (left.Length != right.Length) return false;
        var difference = 0;
        for (var index = 0; index < left.Length; index++) difference |= left[index] ^ right[index];
        return difference == 0;
    }

    public void Dispose()
    {
        _shutdown.Cancel();
        try { _listenerTask?.Wait(TimeSpan.FromSeconds(2)); } catch { }
        _shutdown.Dispose();
    }
}

public sealed class McpBridgeConnectionEventArgs : EventArgs
{
    /// <summary>Bu olayı doğuran isteğin araç kimliği (bağlantı kesilmesi gibi olaylarda boş).</summary>
    public string ToolId { get; }

    public McpBridgeConnectionEventArgs(McpBridgeState state, string clientName, string error, string toolId = "")
    {
        ToolId = toolId;
        State = state;
        ClientName = clientName;
        Error = error;
    }

    public McpBridgeState State { get; }
    public string ClientName { get; }
    public string Error { get; }
}
