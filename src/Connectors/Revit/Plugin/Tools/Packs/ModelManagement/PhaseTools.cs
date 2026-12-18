using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Modularis.Revit.Mcp.Tools;

public sealed class CreatePhaseFilterTool : WriteToolBase<CreatePhaseFilterArguments>
{
    public override string Id => McpProtocol.CreatePhaseFilterToolId;
    public override string Description => McpProtocol.CreatePhaseFilterDescription;
    protected override string Summary => "Phase filter created.";

    private static PhaseStatusPresentation Present(string? text, PhaseStatusPresentation fallback)
    {
        if (string.IsNullOrWhiteSpace(text)) return fallback;
        return text.Trim().ToLowerInvariant() switch
        {
            "by_category" => PhaseStatusPresentation.ShowByCategory,
            "overridden" => PhaseStatusPresentation.ShowOverriden,
            "not_displayed" => PhaseStatusPresentation.DontShow,
            _ => throw new ToolException("INVALID_ARGUMENT", "Use by_category, overridden or not_displayed.")
        };
    }

    protected override object Apply(Document document, CreatePhaseFilterArguments a)
    {
        if (string.IsNullOrWhiteSpace(a.Name)) throw new ToolException("INVALID_ARGUMENT", "name is required.");
        if (new FilteredElementCollector(document).OfClass(typeof(PhaseFilter)).Cast<PhaseFilter>().Any(p => string.Equals(p.Name, a.Name.Trim(), StringComparison.OrdinalIgnoreCase)))
            throw new ToolException("DUPLICATE", $"A phase filter named '{a.Name}' already exists.");
        var filter = PhaseFilter.Create(document, a.Name.Trim());
        filter.SetPhaseStatusPresentation(ElementOnPhaseStatus.New, Present(a.New, PhaseStatusPresentation.ShowByCategory));
        filter.SetPhaseStatusPresentation(ElementOnPhaseStatus.Existing, Present(a.Existing, PhaseStatusPresentation.ShowByCategory));
        filter.SetPhaseStatusPresentation(ElementOnPhaseStatus.Demolished, Present(a.Demolished, PhaseStatusPresentation.ShowOverriden));
        filter.SetPhaseStatusPresentation(ElementOnPhaseStatus.Temporary, Present(a.Temporary, PhaseStatusPresentation.ShowByCategory));
        return new { phaseFilterId = ToolUtil.L(filter.Id), name = filter.Name };
    }
}

public sealed class SetViewPhaseTool : WriteToolBase<SetViewPhaseArguments>
{
    public override string Id => McpProtocol.SetViewPhaseToolId;
    public override string Description => McpProtocol.SetViewPhaseDescription;
    protected override string Summary => "View phase updated.";
    protected override object Apply(Document document, SetViewPhaseArguments a)
    {
        if (a.ViewIds == null || a.ViewIds.Count == 0) throw new ToolException("INVALID_ARGUMENT", "viewIds must not be empty.");
        if (string.IsNullOrWhiteSpace(a.PhaseName) && string.IsNullOrWhiteSpace(a.PhaseFilterName)) throw new ToolException("INVALID_ARGUMENT", "Give phaseName or phaseFilterName.");
        Phase? phase = null;
        PhaseFilter? filter = null;
        if (!string.IsNullOrWhiteSpace(a.PhaseName))
            phase = new FilteredElementCollector(document).OfClass(typeof(Phase)).Cast<Phase>().FirstOrDefault(p => string.Equals(p.Name, a.PhaseName!.Trim(), StringComparison.OrdinalIgnoreCase))
                ?? throw new ToolException("NOT_FOUND", $"Phase '{a.PhaseName}' was not found.");
        if (!string.IsNullOrWhiteSpace(a.PhaseFilterName))
            filter = new FilteredElementCollector(document).OfClass(typeof(PhaseFilter)).Cast<PhaseFilter>().FirstOrDefault(p => string.Equals(p.Name, a.PhaseFilterName!.Trim(), StringComparison.OrdinalIgnoreCase))
                ?? throw new ToolException("NOT_FOUND", $"Phase filter '{a.PhaseFilterName}' was not found.");
        var updated = 0;
        var skipped = new List<object>();
        foreach (var id in a.ViewIds.Distinct())
        {
            var view = document.GetElement(ToolUtil.Eid(id)) as View;
            if (view == null) { skipped.Add(new { viewId = id, reason = "not a view" }); continue; }
            var any = false;
            if (phase != null) { var p = view.get_Parameter(BuiltInParameter.VIEW_PHASE); if (p != null && !p.IsReadOnly) { p.Set(phase.Id); any = true; } }
            if (filter != null) { var p = view.get_Parameter(BuiltInParameter.VIEW_PHASE_FILTER); if (p != null && !p.IsReadOnly) { p.Set(filter.Id); any = true; } }
            if (any) updated++; else skipped.Add(new { viewId = id, reason = "the view does not accept it (a view template may control the phase)" });
        }
        if (updated == 0) throw new ToolException("NOTHING_CHANGED", "No view was changed. " + (skipped.Count > 0 ? skipped[0].ToString() : ""));
        return new { updated, skipped, phase = phase?.Name, phaseFilter = filter?.Name };
    }
}

public sealed class GetDesignOptionsTool : DirectToolBase<GetDesignOptionsArguments>
{
    public override string Id => McpProtocol.GetDesignOptionsToolId;
    public override string Description => McpProtocol.GetDesignOptionsDescription;
    protected override object Run(UIApplication application, Document document, GetDesignOptionsArguments args, out string summary)
    {
        var active = DesignOption.GetActiveDesignOptionId(document);
        var options = new FilteredElementCollector(document).OfClass(typeof(DesignOption)).Cast<DesignOption>().Select(o =>
        {
            var setId = o.get_Parameter(BuiltInParameter.OPTION_SET_ID)?.AsElementId();
            var set = setId != null && setId != ElementId.InvalidElementId ? document.GetElement(setId) : null;
            var count = new FilteredElementCollector(document).WherePasses(new ElementDesignOptionFilter(o.Id)).GetElementCount();
            return new { designOptionId = ToolUtil.L(o.Id), name = o.Name, optionSet = set?.Name, isPrimary = o.IsPrimary, elementCount = count, isActive = o.Id == active };
        }).ToList();
        summary = $"{options.Count} design option(s).";
        return new { count = options.Count, activeDesignOptionId = active == ElementId.InvalidElementId ? (long?)null : ToolUtil.L(active), options };
    }
}
