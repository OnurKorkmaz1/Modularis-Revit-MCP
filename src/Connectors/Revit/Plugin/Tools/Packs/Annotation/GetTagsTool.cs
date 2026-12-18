using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;
using Autodesk.Revit.DB.Mechanical;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

public sealed class GetTagsTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.GetTagsToolId; public string Description => McpProtocol.GetTagsDescription;
    public BridgeResponse Execute(UIApplication app, BridgeRequest request)
    {
        var doc = app.ActiveUIDocument?.Document; var uidoc = app.ActiveUIDocument;
        if (doc == null || uidoc == null) return RevitInspectionTools.NoDocument(Id);
        var args = JsonSerializer.Deserialize<GetTagsArguments>(request.ArgumentsJson, Options) ?? new GetTagsArguments();
        var view = args.ViewId.HasValue ? doc.GetElement(ElementIdCompat.FromInt64(args.ViewId.Value)) as View : uidoc.ActiveView;
        if (view == null) return BridgeResponse.Failure(Id, "VIEW_NOT_FOUND", "The requested view was not found.");
        var limit = RevitInspectionTools.Limit(args.Limit);
        var items = new List<object>();

        foreach (var tag in new FilteredElementCollector(doc, view.Id).OfClass(typeof(IndependentTag)).Cast<IndependentTag>())
        {
            if (items.Count >= limit) break;
            items.Add(DescribeIndependentTag(tag));
        }

        foreach (var tag in new FilteredElementCollector(doc, view.Id).OfClass(typeof(SpatialElementTag)).Cast<SpatialElementTag>())
        {
            if (items.Count >= limit) break;
            items.Add(DescribeSpatialTag(tag));
        }

        return RevitInspectionTools.Success(Id, $"Returned {items.Count} tag(s).", new { viewId = ElementIdCompat.ToInt64(view.Id), count = items.Count, tags = items });
    }

    private static object DescribeIndependentTag(IndependentTag tag)
    {
        long[] taggedIds = Array.Empty<long>();
        try { taggedIds = tag.GetTaggedLocalElementIds().Select(ElementIdCompat.ToInt64).ToArray(); } catch { }
        string? text = null;
        try { text = tag.TagText; } catch { }
        object? head = null;
        try { head = RevitInspectionTools.Point(tag.TagHeadPosition); } catch { }
        return new
        {
            elementId = ElementIdCompat.ToInt64(tag.Id),
            tagKind = "IndependentTag",
            text,
            type = tag.Name,
            taggedElementIds = taggedIds,
            hasLeader = tag.HasLeader,
            head
        };
    }

    private static object DescribeSpatialTag(SpatialElementTag tag)
    {
        Element? target = tag switch
        {
            RoomTag rt => rt.Room,
            AreaTag at => at.Area,
            SpaceTag st => st.Space,
            _ => null
        };
        long[] taggedIds = target != null ? new[] { ElementIdCompat.ToInt64(target.Id) } : Array.Empty<long>();
        string? text = null;
        try { text = tag.TagText; } catch { }
        object? head = null;
        try { head = RevitInspectionTools.Point(tag.TagHeadPosition); } catch { }
        return new
        {
            elementId = ElementIdCompat.ToInt64(tag.Id),
            tagKind = tag.GetType().Name,
            text,
            type = tag.Name,
            taggedElementIds = taggedIds,
            taggedElementName = target?.Name,
            hasLeader = tag.HasLeader,
            head
        };
    }
}
