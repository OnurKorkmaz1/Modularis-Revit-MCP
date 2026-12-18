using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Tools;
using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;

namespace Modularis.Revit.Mcp.Bridge;

public sealed class McpExternalEventDispatcher : IExternalEventHandler, IDisposable
{
    private readonly ConcurrentQueue<PendingRequest> _requests = new();
    private readonly McpToolRegistry _registry;
    private readonly ExternalEvent _externalEvent;
    private bool _disposed;

    public McpExternalEventDispatcher(McpToolRegistry registry)
    {
        _registry = registry;
        _externalEvent = ExternalEvent.Create(this);
    }

    public Task<BridgeResponse> EnqueueAsync(BridgeRequest request, CancellationToken cancellationToken)
    {
        if (_disposed) return Task.FromResult(BridgeResponse.Failure(request.ToolId, "BRIDGE_STOPPED", "The MCP bridge is stopped."));

        var completion = new TaskCompletionSource<BridgeResponse>(TaskCreationOptions.RunContinuationsAsynchronously);
        var pending = new PendingRequest(request, completion, cancellationToken);
        if (cancellationToken.CanBeCanceled)
        {
            // The timeout only applies while the request is still waiting. Once Revit has started it (it may open an approval
            // dialog or run a long operation), the real result is returned instead of a timeout for work that completes anyway.
            cancellationToken.Register(() =>
            {
                if (!pending.Started)
                    completion.TrySetResult(BridgeResponse.Failure(request.ToolId, "REQUEST_TIMEOUT", "The Revit request timed out before execution started. Nothing was changed."));
            });
        }
        _requests.Enqueue(pending);
        var raiseResult = _externalEvent.Raise();
        if (raiseResult is not ExternalEventRequest.Accepted and not ExternalEventRequest.Pending)
            completion.TrySetResult(BridgeResponse.Failure(request.ToolId, "EXTERNAL_EVENT_REJECTED", "Revit could not queue the MCP request."));
        return completion.Task;
    }

    public void Execute(UIApplication app)
    {
        while (_requests.TryDequeue(out var pending))
        {
            if (pending.Completion.Task.IsCompleted) continue;
            if (pending.CancellationToken.IsCancellationRequested)
            {
                pending.Completion.TrySetResult(BridgeResponse.Failure(pending.Request.ToolId, "OPERATION_CANCELLED", "The request was cancelled."));
                continue;
            }

            pending.Started = true;
            pending.Completion.TrySetResult(_registry.Execute(app, pending.Request));
        }
    }

    public string GetName() => "Modularis MCP Request Dispatcher";

    public void Dispose()
    {
        _disposed = true;
        while (_requests.TryDequeue(out var pending))
            pending.Completion.TrySetResult(BridgeResponse.Failure(pending.Request.ToolId, "BRIDGE_STOPPED", "The MCP bridge was stopped."));
        _externalEvent.Dispose();
    }

    private sealed class PendingRequest
    {
        public PendingRequest(BridgeRequest request, TaskCompletionSource<BridgeResponse> completion, CancellationToken cancellationToken)
        {
            Request = request;
            Completion = completion;
            CancellationToken = cancellationToken;
        }

        public BridgeRequest Request { get; }
        public TaskCompletionSource<BridgeResponse> Completion { get; }
        public CancellationToken CancellationToken { get; }
        public volatile bool Started;
    }
}
