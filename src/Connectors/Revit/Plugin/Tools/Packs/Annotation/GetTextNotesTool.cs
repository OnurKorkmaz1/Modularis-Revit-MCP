using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Linq;
using System.Diagnostics;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

public sealed class GetTextNotesTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.GetTextNotesToolId; public string Description => McpProtocol.GetTextNotesDescription;
    public BridgeResponse Execute(UIApplication app, BridgeRequest request)
    {
        var doc = app.ActiveUIDocument?.Document; var uidoc = app.ActiveUIDocument;
        if (doc == null || uidoc == null) return RevitInspectionTools.NoDocument(Id);
        var args = JsonSerializer.Deserialize<GetTextNotesArguments>(request.ArgumentsJson, Options) ?? new GetTextNotesArguments();
        var source = args.ViewId.HasValue ? new FilteredElementCollector(doc, ElementIdCompat.FromInt64(args.ViewId.Value)) : new FilteredElementCollector(doc);
        var notes = source.OfClass(typeof(TextNote)).Cast<TextNote>().Where(note => string.IsNullOrWhiteSpace(args.Search) || note.Text.Contains(args.Search, StringComparison.OrdinalIgnoreCase)).Take(RevitInspectionTools.Limit(args.Limit)).Select(note => new { id = ElementIdCompat.ToInt64(note.Id), viewId = ElementIdCompat.ToInt64(note.OwnerViewId), text = note.Text, type = note.Name }).ToArray();
        return RevitInspectionTools.Success(Id, $"Returned {notes.Length} text note(s).", new { count = notes.Length, notes });
    }
}
