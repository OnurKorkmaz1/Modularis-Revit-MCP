using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using IronPython.Hosting;
using Microsoft.Scripting;
using Microsoft.Scripting.Hosting;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

namespace Modularis.Revit.Mcp.Scripting;

public sealed class RevitScriptOutcome
{
    public bool Success { get; set; }
    public string Output { get; set; } = string.Empty;
    public object? Result { get; set; }
    public string Error { get; set; } = string.Empty;
    public bool TimeoutEnforced { get; set; }
    public bool OutputTruncated { get; set; }
}

/// <summary>
/// Runs already-validated Python (IronPython) against the active document. The caller owns the transaction.
/// Each run gets a fresh engine; the Revit API names are pre-imported and the module handles used for that
/// setup are removed from the script's scope afterwards.
/// </summary>
public static class RevitScriptRunner
{
    private const int MaxOutputBytes = 20000;

    // Trusted setup; user code never sees clr, sys or builtins.
    private const string Bootstrap = @"
import clr
clr.AddReference('RevitAPI')
clr.AddReference('RevitAPIUI')
from Autodesk.Revit.DB import *
from Autodesk.Revit.UI import *
from System.Collections.Generic import List
import math
import sys
import builtins
for _n in ('open', 'eval', 'exec', 'compile', 'getattr', 'setattr', 'globals', 'locals', 'vars', 'input', 'exit', 'quit', 'breakpoint', 'help', 'reload', 'delattr'):
    try:
        delattr(builtins, _n)
    except Exception:
        pass
def _tracer(frame, event, arg):
    _check()
    return _tracer
_trace_ok = True
try:
    sys.settrace(_tracer)
except Exception:
    _trace_ok = False
del clr, sys, builtins
";

    public static RevitScriptOutcome Run(UIApplication application, Document document, string code, TimeSpan timeout)
    {
        var outcome = new RevitScriptOutcome();
        var buffer = new MemoryStream();
        var stopwatch = Stopwatch.StartNew();
        ScriptEngine? engine = null;
        try
        {
            engine = Python.CreateEngine(new Dictionary<string, object> { ["Frames"] = true, ["FullFrames"] = true, ["Tracing"] = true });
            engine.Runtime.IO.SetOutput(buffer, Encoding.UTF8);
            engine.Runtime.IO.SetErrorOutput(buffer, Encoding.UTF8);

            var scope = engine.CreateScope();
            scope.SetVariable("doc", document);
            scope.SetVariable("uidoc", application.ActiveUIDocument);
            scope.SetVariable("app", application.Application);
            scope.SetVariable("uiapp", application);
            scope.SetVariable("_check", new Action(() =>
            {
                if (stopwatch.Elapsed > timeout) throw new TimeoutException($"The script ran longer than {timeout.TotalSeconds:0} seconds.");
            }));

            engine.CreateScriptSourceFromString(Bootstrap, SourceCodeKind.Statements).Execute(scope);
            outcome.TimeoutEnforced = scope.TryGetVariable("_trace_ok", out bool traced) && traced;

            stopwatch.Restart();
            engine.CreateScriptSourceFromString(code, SourceCodeKind.Statements).Execute(scope);

            if (scope.TryGetVariable("result", out object? value)) outcome.Result = Convert(value, 0);
            outcome.Success = true;
        }
        catch (Exception exception)
        {
            outcome.Error = Truncate(Describe(engine, exception), 4000);
        }

        var bytes = buffer.ToArray();
        outcome.OutputTruncated = bytes.Length > MaxOutputBytes;
        outcome.Output = Encoding.UTF8.GetString(bytes, 0, Math.Min(bytes.Length, MaxOutputBytes));
        return outcome;
    }

    private static string Describe(ScriptEngine? engine, Exception exception)
    {
        try { if (engine != null) return engine.GetService<ExceptionOperations>().FormatException(exception); }
        catch { /* fall through to the plain message */ }
        return exception.Message;
    }

    private static string Truncate(string value, int max) => value.Length <= max ? value : value.Substring(0, max) + "...";

    // Turns whatever the script left in `result` into plain data the bridge can serialise.
    private static object? Convert(object? value, int depth)
    {
        if (value == null) return null;
        if (depth > 6) return value.ToString();
        switch (value)
        {
            case bool or int or long or double or float or short or byte or decimal: return value;
            case string text: return text.Length > 2000 ? text.Substring(0, 2000) + "..." : text;
            case ElementId id: return ElementIdCompat.ToInt64(id);
            case Element element: return new { id = ElementIdCompat.ToInt64(element.Id), name = element.Name, category = element.Category?.Name };
            case IDictionary dictionary:
                var map = new Dictionary<string, object?>();
                foreach (DictionaryEntry entry in dictionary)
                {
                    if (map.Count >= 200) break;
                    map[entry.Key?.ToString() ?? string.Empty] = Convert(entry.Value, depth + 1);
                }
                return map;
            case IEnumerable sequence:
                var list = new List<object?>();
                foreach (var item in sequence)
                {
                    if (list.Count >= 500) break;
                    list.Add(Convert(item, depth + 1));
                }
                return list;
            default: return value.ToString();
        }
    }
}
