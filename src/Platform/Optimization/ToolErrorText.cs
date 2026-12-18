using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

namespace Modularis.MCP.Optimization;

/// <summary>Araç istisnalarını istemcinin okuyup düzeltebileceği tek bir metne çevirir.</summary>
public static class ToolErrorText
{
    public const int MaxLength = 4000;

    public static string Format(string? toolName, Exception exception)
    {
        var text = new StringBuilder();
        text.Append("Tool '").Append(toolName ?? "?").Append("' failed: ");
        var depth = 0;
        for (var ex = Unwrap(exception); ex is not null && depth < 5; ex = Unwrap(ex.InnerException), depth++)
        {
            if (depth > 0) text.Append(" <- caused by ");
            text.Append(ex.GetType().Name).Append(": ").Append(ex.Message.Trim());
            if (ex is ArgumentException { ParamName: { Length: > 0 } param } && !ex.Message.Contains(param, StringComparison.Ordinal))
                text.Append(" (parameter '").Append(param).Append("')");
            if (ex is COMException or ExternalException) text.Append($" (HRESULT 0x{ex.HResult:X8})");
        }
        return text.Length <= MaxLength ? text.ToString() : text.ToString(0, MaxLength) + "...";
    }

    /// <summary>Reflection ve async sarmalayıcıları gerçek istisnayı gizlemesin.</summary>
    private static Exception? Unwrap(Exception? ex)
    {
        while (ex is TargetInvocationException { InnerException: not null } or AggregateException { InnerExceptions.Count: 1 })
            ex = ex.InnerException;
        return ex;
    }
}
