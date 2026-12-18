using Autodesk.Revit.DB;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Modularis.Revit.Mcp.Tools;

internal static class ViewExtraSupport
{
    public static void Name(View view, string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return;
        try { view.Name = name!.Trim(); }
        catch (Exception exception) { throw new ToolException("DUPLICATE", "The view name is not valid or already used: " + exception.Message); }
    }

    public static ViewFamilyType FamilyType(Document document, ViewFamily family) =>
        new FilteredElementCollector(document).OfClass(typeof(ViewFamilyType)).Cast<ViewFamilyType>().FirstOrDefault(t => t.ViewFamily == family)
        ?? throw new ToolException("NOT_FOUND", $"The project has no {family} view type.");
}

public sealed class CreateCalloutTool : WriteToolBase<CreateCalloutArguments>
{
    public override string Id => McpProtocol.CreateCalloutToolId;
    public override string Description => McpProtocol.CreateCalloutDescription;
    protected override string Summary => "Callout created.";
    protected override object Apply(Document document, CreateCalloutArguments a)
    {
        var parent = document.GetElement(ToolUtil.Eid(a.ParentViewId)) as View ?? throw new ToolException("NOT_FOUND", "Parent view was not found.");
        ElementId typeId = parent is ViewPlan ? parent.GetTypeId() : ViewExtraSupport.FamilyType(document, ViewFamily.Detail).Id;
        var callout = ViewSection.CreateCallout(document, parent.Id, typeId, SiteSupport.P(a.Corner1), SiteSupport.P(a.Corner2));
        ViewExtraSupport.Name(callout, a.Name);
        return new { viewId = ToolUtil.L(callout.Id), name = callout.Name, parentViewId = a.ParentViewId };
    }
}

public sealed class CreateDraftingViewTool : WriteToolBase<CreateDraftingViewArguments>
{
    public override string Id => McpProtocol.CreateDraftingViewToolId;
    public override string Description => McpProtocol.CreateDraftingViewDescription;
    protected override string Summary => "Drafting view created.";
    protected override object Apply(Document document, CreateDraftingViewArguments a)
    {
        if (a.Scale.HasValue && a.Scale.Value < 1) throw new ToolException("INVALID_ARGUMENT", "scale must be 1 or larger.");
        var view = ViewDrafting.Create(document, ViewExtraSupport.FamilyType(document, ViewFamily.Drafting).Id);
        ViewExtraSupport.Name(view, a.Name);
        if (a.Scale.HasValue) view.Scale = a.Scale.Value;
        return new { viewId = ToolUtil.L(view.Id), name = view.Name, scale = view.Scale };
    }
}

public sealed class CreateLegendTool : WriteToolBase<CreateLegendArguments>
{
    public override string Id => McpProtocol.CreateLegendToolId;
    public override string Description => McpProtocol.CreateLegendDescription;
    protected override string Summary => "Legend created.";
    protected override object Apply(Document document, CreateLegendArguments a)
    {
        var source = new FilteredElementCollector(document).OfClass(typeof(View)).Cast<View>().FirstOrDefault(v => !v.IsTemplate && v.ViewType == ViewType.Legend)
            ?? throw new ToolException("NOT_FOUND", "Revit can only create a legend by copying one. The project needs at least one legend.");
        var newId = source.Duplicate(ViewDuplicateOption.Duplicate);
        var view = (View)document.GetElement(newId);
        ViewExtraSupport.Name(view, a.Name);
        return new { viewId = ToolUtil.L(view.Id), name = view.Name, copiedFromViewId = ToolUtil.L(source.Id) };
    }
}

public sealed class CreateElevationViewTool : WriteToolBase<CreateElevationViewArguments>
{
    public override string Id => McpProtocol.CreateElevationViewToolId;
    public override string Description => McpProtocol.CreateElevationViewDescription;
    protected override string Summary => "Elevation views created.";
    protected override object Apply(Document document, CreateElevationViewArguments a)
    {
        var plan = document.GetElement(ToolUtil.Eid(a.PlanViewId)) as ViewPlan ?? throw new ToolException("NOT_FOUND", "planViewId is not a plan view.");
        if (a.Scale < 1) throw new ToolException("INVALID_ARGUMENT", "scale must be 1 or larger.");
        var directions = (a.Directions == null || a.Directions.Count == 0) ? new List<int> { 0 } : a.Directions.Distinct().ToList();
        if (directions.Any(d => d < 0 || d > 3)) throw new ToolException("INVALID_ARGUMENT", "directions must be 0, 1, 2 or 3.");
        var type = ViewExtraSupport.FamilyType(document, ViewFamily.Elevation);
        var marker = ElevationMarker.CreateElevationMarker(document, type.Id, SiteSupport.P(a.Point), a.Scale);
        var views = new List<object>();
        foreach (var direction in directions)
        {
            var view = marker.CreateElevation(document, plan.Id, direction);
            if (views.Count == 0) ViewExtraSupport.Name(view, a.Name);
            views.Add(new { viewId = ToolUtil.L(view.Id), name = view.Name, direction });
        }
        return new { markerId = ToolUtil.L(marker.Id), views };
    }
}

public sealed class ApplyColorSchemeTool : WriteToolBase<ApplyColorSchemeArguments>
{
    public override string Id => McpProtocol.ApplyColorSchemeToolId;
    public override string Description => McpProtocol.ApplyColorSchemeDescription;
    protected override string Summary => "Colour scheme applied.";
    protected override object Apply(Document document, ApplyColorSchemeArguments a)
    {
        var view = document.GetElement(ToolUtil.Eid(a.ViewId)) as View ?? throw new ToolException("NOT_FOUND", "View was not found.");
        if (string.IsNullOrWhiteSpace(a.SchemeName)) throw new ToolException("INVALID_ARGUMENT", "schemeName is required.");
        var category = string.IsNullOrWhiteSpace(a.Category) ? BuiltInCategory.OST_Rooms : ToolUtil.Category(a.Category);
        var categoryId = ElementIdCompat.FromBuiltInCategory(category);
        var scheme = new FilteredElementCollector(document).OfClass(typeof(ColorFillScheme)).Cast<ColorFillScheme>()
            .FirstOrDefault(s => s.CategoryId == categoryId && string.Equals(s.Name, a.SchemeName, StringComparison.OrdinalIgnoreCase));
        if (scheme == null)
        {
            var available = new FilteredElementCollector(document).OfClass(typeof(ColorFillScheme)).Cast<ColorFillScheme>()
                .Where(s => s.CategoryId == categoryId).Select(s => s.Name).ToList();
            throw new ToolException("NOT_FOUND", $"No colour scheme '{a.SchemeName}'. Available: {string.Join(", ", available)}");
        }
        view.SetColorFillSchemeId(categoryId, scheme.Id);
        return new { viewId = a.ViewId, scheme = scheme.Name, category = category.ToString() };
    }
}

public sealed class ApplyScopeBoxTool : WriteToolBase<ApplyScopeBoxArguments>
{
    public override string Id => McpProtocol.ApplyScopeBoxToolId;
    public override string Description => McpProtocol.ApplyScopeBoxDescription;
    protected override string Summary => "Scope box applied.";
    protected override object Apply(Document document, ApplyScopeBoxArguments a)
    {
        if (a.ViewIds == null || a.ViewIds.Count == 0) throw new ToolException("INVALID_ARGUMENT", "viewIds must not be empty.");
        var boxes = new FilteredElementCollector(document).OfCategory(BuiltInCategory.OST_VolumeOfInterest).WhereElementIsNotElementType().ToList();
        Element? box = a.ScopeBoxId.HasValue ? boxes.FirstOrDefault(b => ToolUtil.L(b.Id) == a.ScopeBoxId.Value)
            : boxes.FirstOrDefault(b => string.Equals(b.Name, a.ScopeBoxName, StringComparison.OrdinalIgnoreCase));
        if (box == null) throw new ToolException("NOT_FOUND", "Scope box was not found. Give a valid scopeBoxId or scopeBoxName.");
        var applied = new List<long>();
        var skipped = new List<object>();
        foreach (var id in a.ViewIds.Distinct())
        {
            var view = document.GetElement(ToolUtil.Eid(id)) as View;
            var parameter = view?.get_Parameter(BuiltInParameter.VIEWER_VOLUME_OF_INTEREST_CROP);
            if (view == null || parameter == null || parameter.IsReadOnly) { skipped.Add(new { viewId = id, reason = "The view does not support a scope box." }); continue; }
            parameter.Set(box.Id);
            applied.Add(id);
        }
        return new { scopeBox = box.Name, applied, skipped };
    }
}
