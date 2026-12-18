using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Modularis.MCP.Validation;
using Modularis.Revit.Mcp.Validation;

namespace Modularis.Revit.Mcp.Tools;

public sealed class FindReplaceTextTool : IMcpRevitTool, IMcpRevitStatefulSemanticValidator
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.FindReplaceTextToolId; public string Description => McpProtocol.FindReplaceTextDescription;
    public BridgeResponse Execute(UIApplication app, BridgeRequest request)
    {
        var doc = app.ActiveUIDocument?.Document; if (doc == null) return RevitInspectionTools.NoDocument(Id); var a = JsonSerializer.Deserialize<FindReplaceTextArguments>(request.ArgumentsJson, Options) ?? new FindReplaceTextArguments(); if (string.IsNullOrEmpty(a.Find)) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "find is required."); var source = a.ViewId.HasValue ? new FilteredElementCollector(doc, ElementIdCompat.FromInt64(a.ViewId.Value)) : new FilteredElementCollector(doc); var matches = source.OfClass(typeof(TextNote)).Cast<TextNote>().Where(note => note.Text.Contains(a.Find, StringComparison.OrdinalIgnoreCase)).Select(note => new { note, before = note.Text, after = ReplaceIgnoreCase(note.Text, a.Find, a.Replace) }).ToArray(); if (a.DryRun) return RevitInspectionTools.Success(Id, "Text replacement previewed.", new { count = matches.Length, changes = matches.Select(x => new { id = ElementIdCompat.ToInt64(x.note.Id), before = x.before, after = x.after }), dryRun = true }); using var transaction = new Transaction(doc, "Modularis MCP - Find Replace Text"); transaction.Start(); foreach (var match in matches) match.note.Text = match.after; transaction.Commit(); return RevitInspectionTools.Success(Id, $"Updated {matches.Length} text note(s).", new { count = matches.Length, elementIds = matches.Select(x => ElementIdCompat.ToInt64(x.note.Id)).ToArray(), dryRun = false });
    }
    private static string ReplaceIgnoreCase(string value, string find, string replace) { var index = value.IndexOf(find, StringComparison.OrdinalIgnoreCase); if (index < 0) return value; return value.Remove(index, find.Length).Insert(index, replace); }
    public object? CaptureBefore(UIApplication app, BridgeRequest request) { var doc = app.ActiveUIDocument?.Document; if (doc == null) return new Dictionary<long, string>(); var a = JsonSerializer.Deserialize<FindReplaceTextArguments>(request.ArgumentsJson, Options) ?? new FindReplaceTextArguments(); var source = a.ViewId.HasValue ? new FilteredElementCollector(doc, ElementIdCompat.FromInt64(a.ViewId.Value)) : new FilteredElementCollector(doc); return source.OfClass(typeof(TextNote)).Cast<TextNote>().Where(note => note.Text.Contains(a.Find, StringComparison.OrdinalIgnoreCase)).ToDictionary(note => ElementIdCompat.ToInt64(note.Id), note => ReplaceIgnoreCase(note.Text, a.Find, a.Replace)); }
    public IReadOnlyList<ValidationCheckResult> ValidateAfter(UIApplication app, BridgeRequest request, BridgeResponse response, object? beforeState) { var expected = beforeState as Dictionary<long, string> ?? new Dictionary<long, string>(); var doc = app.ActiveUIDocument?.Document; var passed = expected.Count > 0 && doc != null && expected.All(item => doc.GetElement(ElementIdCompat.FromInt64(item.Key)) is TextNote note && string.Equals(note.Text, item.Value, StringComparison.Ordinal)); return new[] { new ValidationCheckResult { Code = "replaced_text_matches", Status = passed ? ValidationStatuses.Passed : ValidationStatuses.Failed, Message = passed ? $"All {expected.Count} text replacement(s) match." : "One or more text replacements do not match, or no matches were captured." } }; }
}
