using Autodesk.Revit.DB;
using Modularis.Revit.Mcp.Contracts;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Modularis.Revit.Mcp.Tools;

/// <summary>Deletes elements Revit itself reports as purgeable (Purge Unused). Needs approval.</summary>
public sealed class PurgeUnusedTool : WriteToolBase<PurgeUnusedArguments>
{
    public override string Id => McpProtocol.PurgeUnusedToolId;
    public override string Description => McpProtocol.PurgeUnusedDescription;
    protected override string Summary => "Unused elements purged.";
    protected override object Apply(Document document, PurgeUnusedArguments a)
    {
        var unused = document.GetUnusedElements(new HashSet<ElementId>()).Take(Math.Max(1, a.Limit)).ToList();
        var names = unused.Select(id => document.GetElement(id)?.Name ?? "?").Take(30).ToList();
        var deleted = unused.Count == 0 ? 0 : document.Delete(unused).Count;
        return new { purgeableFound = unused.Count, deletedIncludingDependents = deleted, sample = names };
    }
}

public sealed class SetPhaseTool : WriteToolBase<SetPhaseArguments>
{
    public override string Id => McpProtocol.SetPhaseToolId;
    public override string Description => McpProtocol.SetPhaseDescription;
    protected override string Summary => "Phases set.";
    protected override object Apply(Document document, SetPhaseArguments a)
    {
        if (string.IsNullOrWhiteSpace(a.CreatedPhase) && string.IsNullOrWhiteSpace(a.DemolishedPhase))
            throw new ToolException("INVALID_ARGUMENT", "Give createdPhase and/or demolishedPhase.");
        Phase? Find(string? name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            foreach (Phase phase in document.Phases) if (string.Equals(phase.Name, name, StringComparison.OrdinalIgnoreCase)) return phase;
            throw new ToolException("NOT_FOUND", $"Phase '{name}' was not found.");
        }
        var created = Find(a.CreatedPhase);
        var demolished = Find(a.DemolishedPhase);
        var changed = 0;
        foreach (var element in ToolUtil.Elements(document, a.ElementIds))
        {
            var touched = false;
            if (created != null && element.get_Parameter(BuiltInParameter.PHASE_CREATED) is { IsReadOnly: false } pc) touched |= pc.Set(created.Id);
            if (demolished != null && element.get_Parameter(BuiltInParameter.PHASE_DEMOLISHED) is { IsReadOnly: false } pd) touched |= pd.Set(demolished.Id);
            if (touched) changed++;
        }
        return new { changed, requested = a.ElementIds.Count };
    }
}

public sealed class AssignWorksetTool : WriteToolBase<AssignWorksetArguments>
{
    public override string Id => McpProtocol.AssignWorksetToolId;
    public override string Description => McpProtocol.AssignWorksetDescription;
    protected override string Summary => "Workset assigned.";
    protected override object Apply(Document document, AssignWorksetArguments a)
    {
        if (!document.IsWorkshared) throw new ToolException("NOT_WORKSHARED", "The document is not workshared.");
        var workset = new FilteredWorksetCollector(document).OfKind(WorksetKind.UserWorkset).ToWorksets()
            .FirstOrDefault(w => string.Equals(w.Name, a.WorksetName, StringComparison.OrdinalIgnoreCase))
            ?? throw new ToolException("NOT_FOUND", $"Workset '{a.WorksetName}' was not found.");
        var changed = 0;
        foreach (var element in ToolUtil.Elements(document, a.ElementIds))
            if (element.get_Parameter(BuiltInParameter.ELEM_PARTITION_PARAM) is { IsReadOnly: false } p && p.Set(workset.Id.IntegerValue)) changed++;
        return new { changed, requested = a.ElementIds.Count, workset = workset.Name };
    }
}
