using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;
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

public sealed class FitRoomTagsTool : IMcpRevitTool, IMcpRevitSemanticValidator
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.FitRoomTagsToolId; public string Description => McpProtocol.FitRoomTagsDescription;
    public BridgeResponse Execute(UIApplication app, BridgeRequest request)
    {
        var doc = app.ActiveUIDocument?.Document; var uidoc = app.ActiveUIDocument; if (doc == null || uidoc == null) return RevitInspectionTools.NoDocument(Id); var a = JsonSerializer.Deserialize<FitRoomTagsArguments>(request.ArgumentsJson, Options) ?? new FitRoomTagsArguments(); var view = AnnotationRemainingSupport.GetView(doc, uidoc, a.ViewId); if (view == null) return AnnotationRemainingSupport.NoView(Id);
        var tags = new FilteredElementCollector(doc, view.Id).OfClass(typeof(IndependentTag)).Cast<IndependentTag>().Where(t => t.GetTaggedLocalElementIds().Any(id => doc.GetElement(id) is Room)).ToArray(); using var transaction = new Transaction(doc, "Modularis MCP - Fit Room Tags"); transaction.Start(); var moved = 0; foreach (var tag in tags) { var room = tag.GetTaggedLocalElementIds().Select(id => doc.GetElement(id)).OfType<Room>().FirstOrDefault(); if (room?.Location is LocationPoint point) { tag.TagHeadPosition = point.Point; moved++; } } transaction.Commit(); return RevitInspectionTools.Success(Id, $"Moved {moved} room tag(s) to room centers.", new { moved });
    }
    public IReadOnlyList<ValidationCheckResult> Validate(UIApplication app, BridgeRequest request, BridgeResponse response) { var doc = app.ActiveUIDocument?.Document; var uidoc = app.ActiveUIDocument; var a = JsonSerializer.Deserialize<FitRoomTagsArguments>(request.ArgumentsJson, Options) ?? new FitRoomTagsArguments(); var view = doc == null || uidoc == null ? null : AnnotationRemainingSupport.GetView(doc, uidoc, a.ViewId); var pairs = doc == null || view == null ? Array.Empty<(IndependentTag Tag, Room Room)>() : new FilteredElementCollector(doc, view.Id).OfClass(typeof(IndependentTag)).Cast<IndependentTag>().Select(tag => (Tag: tag, Room: tag.GetTaggedLocalElementIds().Select(id => doc.GetElement(id)).OfType<Room>().FirstOrDefault())).Where(pair => pair.Room != null).Select(pair => (Tag: pair.Tag, Room: pair.Room!)).ToArray(); var passed = pairs.Length > 0 && pairs.All(pair => pair.Room.Location is LocationPoint point && pair.Tag.TagHeadPosition.DistanceTo(point.Point) < 1e-6); return new[] { AnnotationRemainingSupport.Check("room_tags_centered", passed, passed ? "All room tags are at their room centers." : "One or more room tags are not centered, or no room tags were found.") }; }
}
