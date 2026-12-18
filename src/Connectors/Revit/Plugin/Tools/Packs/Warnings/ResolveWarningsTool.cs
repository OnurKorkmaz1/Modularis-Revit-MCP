using Autodesk.Revit.DB;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Modularis.Revit.Mcp.Tools;

public sealed class ResolveWarningsTool : WriteToolBase<ResolveWarningsArguments>
{
    public override string Id => McpProtocol.ResolveWarningsToolId;
    public override string Description => McpProtocol.ResolveWarningsDescription;
    protected override string Summary => "Warnings handled.";

    protected override object Apply(Document document, ResolveWarningsArguments a)
    {
        var action = (a.Action ?? "delete_duplicates").Trim().ToLowerInvariant();
        if (action != "delete_duplicates" && action != "join_overlapping") throw new ToolException("INVALID_ARGUMENT", "action must be delete_duplicates or join_overlapping.");
        var limit = Math.Max(1, Math.Min(a.Limit, 2000));
        var warnings = document.GetWarnings().ToList();

        var overlapIds = new List<FailureDefinitionId> { BuiltInFailures.OverlapFailures.WallsOverlap, BuiltInFailures.OverlapFailures.FloorsOverlap };
        var duplicateId = BuiltInFailures.OverlapFailures.DuplicateInstances;
        var selected = warnings.Where(w => action == "delete_duplicates"
            ? w.GetFailureDefinitionId() == duplicateId
            : overlapIds.Contains(w.GetFailureDefinitionId())).ToList();
        if (!string.IsNullOrWhiteSpace(a.Contains))
            selected = selected.Where(w => (w.GetDescriptionText() ?? "").IndexOf(a.Contains!, StringComparison.OrdinalIgnoreCase) >= 0).ToList();

        var handled = 0;
        var elementsDeleted = new List<long>();
        var failed = new List<object>();
        var removed = new HashSet<long>();
        foreach (var warning in selected.Take(limit))
        {
            var ids = warning.GetFailingElements().Where(id => !removed.Contains(ToolUtil.L(id)) && document.GetElement(id) != null).ToList();
            if (ids.Count < 2) continue;
            try
            {
                if (action == "delete_duplicates")
                {
                    foreach (var id in ids.Skip(1))
                    {
                        var element = document.GetElement(id);
                        if (element == null || element.Pinned) continue;
                        document.Delete(id);
                        removed.Add(ToolUtil.L(id));
                        elementsDeleted.Add(ToolUtil.L(id));
                    }
                }
                else
                {
                    var first = document.GetElement(ids[0]);
                    var second = document.GetElement(ids[1]);
                    if (JoinGeometryUtils.AreElementsJoined(document, first, second)) continue;
                    JoinGeometryUtils.JoinGeometry(document, first, second);
                }
                handled++;
            }
            catch (Exception exception) { failed.Add(new { elementIds = ids.Select(ToolUtil.L).ToList(), reason = exception.Message }); }
        }
        return new { action, matchingWarnings = selected.Count, handled, deletedElementIds = elementsDeleted, failed, remainingNotHandled = Math.Max(0, selected.Count - limit) };
    }
}
