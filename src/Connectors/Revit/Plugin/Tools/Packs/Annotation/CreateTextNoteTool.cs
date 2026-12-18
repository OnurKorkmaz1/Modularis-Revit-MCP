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

public sealed class CreateTextNoteTool : IMcpRevitTool, IMcpRevitSemanticValidator
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.CreateTextNoteToolId; public string Description => McpProtocol.CreateTextNoteDescription;
    public BridgeResponse Execute(UIApplication app, BridgeRequest request) { var doc = app.ActiveUIDocument?.Document; var uidoc = app.ActiveUIDocument; if (doc == null || uidoc == null) return RevitInspectionTools.NoDocument(Id); var a = JsonSerializer.Deserialize<CreateTextNoteArguments>(request.ArgumentsJson, Options) ?? new CreateTextNoteArguments(); var view = a.ViewId.HasValue ? doc.GetElement(ElementIdCompat.FromInt64(a.ViewId.Value)) as View : uidoc.ActiveView; if (view == null || string.IsNullOrWhiteSpace(a.Text)) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "A valid view and non-empty text are required."); var typeId = a.TextTypeId.HasValue ? ElementIdCompat.FromInt64(a.TextTypeId.Value) : new FilteredElementCollector(doc).OfClass(typeof(TextNoteType)).FirstElementId(); if (typeId == ElementId.InvalidElementId) return BridgeResponse.Failure(Id, "TYPE_NOT_FOUND", "No text note type was found."); using var transaction = new Transaction(doc, "Modularis MCP - Create Text Note"); transaction.Start(); var note = TextNote.Create(doc, view.Id, new XYZ(a.XMm / 304.8, a.YMm / 304.8, a.ZMm / 304.8), a.Text, typeId); transaction.Commit(); return RevitInspectionTools.Success(Id, "Text note created.", new { id = ElementIdCompat.ToInt64(note.Id), viewId = ElementIdCompat.ToInt64(view.Id), text = note.Text }); }
    public IReadOnlyList<ValidationCheckResult> Validate(UIApplication app, BridgeRequest request, BridgeResponse response) { var a = JsonSerializer.Deserialize<CreateTextNoteArguments>(request.ArgumentsJson, Options) ?? new CreateTextNoteArguments(); var viewId = a.ViewId ?? (app.ActiveUIDocument == null ? null : ElementIdCompat.ToInt64(app.ActiveUIDocument.ActiveView.Id)); return RevitElementPostconditions.CreatedElements(app.ActiveUIDocument?.Document, response, typeof(TextNote), viewId); }
}
