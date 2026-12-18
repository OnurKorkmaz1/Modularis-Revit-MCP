using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Modularis.Revit.Mcp.Core.Scripting;

/// <summary>
/// Static checks for Python code that execute_revit_code is asked to run. The policy keeps a script to the Revit API:
/// no file system, network, process, reflection or dynamic code. It is a first line of defence, not a sandbox;
/// the approval dialog that shows the code to the person in Revit is the control that matters.
/// </summary>
public static class ScriptPolicy
{
    public const int MaxCodeLength = 20000;

    private static readonly string[] AllowedModulePrefixes =
    {
        "Autodesk.Revit.DB", "Autodesk.Revit.UI", "Autodesk.Revit.Exceptions", "Autodesk.Revit.Creation",
        "System.Collections.Generic", "math"
    };

    private static readonly HashSet<string> AllowedSystemNames = new(StringComparer.Ordinal)
    {
        "Guid", "Math", "Double", "Int32", "Int64", "String", "Array", "Enum", "Boolean", "Byte"
    };

    // Regular expressions; identifier-like tokens use word boundaries so legitimate Revit API names
    // such as AssemblyInstance are not caught.
    private static readonly string[] ForbiddenTokens =
    {
        "__", @"\bGetType\b", @"\.Assembly\b", @"\bReflection\b", @"\bActivator\b", @"\bAppDomain\b", @"\bMarshal\b",
        @"\bProcess\b", @"\bEnvironment\b", @"System\.IO", @"System\.Net", @"System\.Diagnostics", @"System\.Threading",
        @"System\.Runtime", @"Microsoft\.Win32", @"\bctypes\b"
    };

    private static readonly string[] ForbiddenCalls =
    {
        "open", "eval", "exec", "compile", "getattr", "setattr", "delattr", "globals", "locals", "vars",
        "input", "exit", "quit", "breakpoint", "help", "reload"
    };

    private static readonly Regex ImportStatement = new(@"(?m)(?:^|;)[ \t]*(import|from)[ \t]+([^\r\n;]+)", RegexOptions.Compiled);
    private static readonly Regex ForbiddenCallPattern = new(@"(?<![\w.])(" + string.Join("|", ForbiddenCalls) + @")[ \t]*\(", RegexOptions.Compiled);

    /// <summary>Returns the reasons the code is refused; an empty list means it may run.</summary>
    public static IReadOnlyList<string> Check(string? code)
    {
        var violations = new List<string>();
        if (string.IsNullOrWhiteSpace(code)) return new[] { "The code is empty." };
        if (code!.Length > MaxCodeLength) return new[] { $"The code is longer than {MaxCodeLength} characters." };

        foreach (var token in ForbiddenTokens)
            if (Regex.IsMatch(code, token)) violations.Add($"'{token.Replace("\\b", string.Empty).Replace("\\", string.Empty)}' is not allowed.");

        foreach (Match match in ForbiddenCallPattern.Matches(code))
            violations.Add($"'{match.Groups[1].Value}()' is not allowed.");

        foreach (Match match in ImportStatement.Matches(code))
            CheckImport(match.Groups[1].Value, match.Groups[2].Value.Trim(), violations);

        return violations.Distinct().ToList();
    }

    private static void CheckImport(string keyword, string rest, List<string> violations)
    {
        if (keyword == "from")
        {
            var parts = Regex.Match(rest, @"^(\S+)\s+import\s+(.+)$");
            if (!parts.Success) { violations.Add($"Unrecognised import: 'from {rest}'."); return; }
            var module = parts.Groups[1].Value;
            if (module == "System")
            {
                var names = parts.Groups[2].Value.Split(',').Select(n => Regex.Replace(n, @"\s+as\s+\w+$", "").Trim().Trim('(', ')'));
                foreach (var name in names.Where(n => n.Length > 0))
                    if (!AllowedSystemNames.Contains(name)) violations.Add($"'from System import {name}' is not allowed.");
                return;
            }
            if (!IsAllowedModule(module)) violations.Add($"Importing '{module}' is not allowed.");
            return;
        }

        foreach (var item in rest.Split(','))
        {
            var module = Regex.Replace(item.Trim(), @"\s+as\s+\w+$", "");
            if (module.Length > 0 && !IsAllowedModule(module)) violations.Add($"Importing '{module}' is not allowed.");
        }
    }

    private static bool IsAllowedModule(string module) =>
        AllowedModulePrefixes.Any(prefix => module == prefix || module.StartsWith(prefix + ".", StringComparison.Ordinal));
}
