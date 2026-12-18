using System.Text.Json;

namespace Modularis.MCP.Observability;

public sealed class JsonlOperationEventSink : IOperationEventSink, IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly string _directory;
    private readonly SemaphoreSlim _writeLock = new(1, 1);

    public JsonlOperationEventSink() : this(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "Modularis", "MCP", "observability"))
    {
    }

    public JsonlOperationEventSink(string directory)
    {
        _directory = Path.GetFullPath(directory);
    }

    public async ValueTask WriteAsync(OperationEvent operationEvent, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(_directory);
        var path = Path.Combine(_directory, $"operations-{operationEvent.TimestampUtc:yyyyMMdd}.jsonl");
        var line = JsonSerializer.Serialize(operationEvent, JsonOptions) + Environment.NewLine;
        await _writeLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await File.AppendAllTextAsync(path, line, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public void Dispose() => _writeLock.Dispose();
}
