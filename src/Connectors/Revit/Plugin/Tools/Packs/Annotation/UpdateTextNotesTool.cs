using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using Modularis.MCP.Validation;
using Modularis.Revit.Mcp.Validation;

namespace Modularis.Revit.Mcp.Tools;

public sealed class UpdateTextNotesTool : IMcpRevitTool, IMcpRevitSemanticValidator
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.UpdateTextNotesToolId; public string Description => McpProtocol.UpdateTextNotesDescription;
    public BridgeResponse Execute(UIApplication app, BridgeRequest request)
    {
        var doc = RevitInspectionTools.GetDocument(app, Id); if (doc == null) return RevitInspectionTools.NoDocument(Id); var a = JsonSerializer.Deserialize<UpdateTextNotesArguments>(request.ArgumentsJson, Options) ?? new UpdateTextNotesArguments(); var notes = a.Updates.Select(update => new { update, note = doc.GetElement(ElementIdCompat.FromInt64(update.ElementId)) as TextNote }).ToArray();
        var missing = notes.Where(x => x.note == null).Select(x => x.update.ElementId).ToArray(); if (a.DryRun) return RevitInspectionTools.Success(Id, "Text note changes previewed.", new { count = notes.Length - missing.Length, missingElementIds = missing, dryRun = true });
        using var transaction = new Transaction(doc, "Modularis MCP - Update Text Notes"); transaction.Start(); var updated = new List<long>(); foreach (var item in notes.Where(x => x.note != null)) { item.note!.Text = item.update.Text; updated.Add(item.update.ElementId); } transaction.Commit();
        return RevitInspectionTools.Success(Id, $"Updated {updated.Count} text note(s).", new { count = updated.Count, updatedElementIds = updated, missingElementIds = missing, dryRun = false });
    }
    public IReadOnlyList<ValidationCheckResult> Validate(UIApplication app, BridgeRequest request, BridgeResponse response)
    {
        var a = JsonSerializer.Deserialize<UpdateTextNotesArguments>(request.ArgumentsJson, Options) ?? new UpdateTextNotesArguments();
        var document = app.ActiveUIDocument?.Document;
        var mismatches = document == null ? a.Updates.Length : a.Updates.Count(update =>
            document.GetElement(ElementIdCompat.FromInt64(update.ElementId)) is not TextNote note ||
            !string.Equals(note.Text, update.Text, StringComparison.Ordinal));
        var passed = a.Updates.Length > 0 && mismatches == 0;
        return new[] { SetParameterTool.Check("text_note_values_match", passed,
            passed ? "All requested text note values match." : $"{mismatches} requested text note value(s) do not match or no updates were supplied.") };
    }
}
