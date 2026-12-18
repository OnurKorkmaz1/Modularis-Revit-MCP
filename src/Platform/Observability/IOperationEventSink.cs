namespace Modularis.MCP.Observability;

public interface IOperationEventSink
{
    ValueTask WriteAsync(OperationEvent operationEvent, CancellationToken cancellationToken = default);
}
