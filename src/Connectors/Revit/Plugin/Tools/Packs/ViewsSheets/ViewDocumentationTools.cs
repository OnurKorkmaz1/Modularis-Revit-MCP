using Autodesk.Revit.DB;
using Modularis.Revit.Mcp.Contracts;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Modularis.Revit.Mcp.Tools;

public sealed class CreateViewFilterTool : WriteToolBase<CreateViewFilterArguments>
{
    public override string Id => McpProtocol.CreateViewFilterToolId;
    public override string Description => McpProtocol.CreateViewFilterDescription;
    protected override string Summary => "View filter created.";
    protected override object Apply(Document document, CreateViewFilterArguments a)
    {
        if (string.IsNullOrWhiteSpace(a.Name) || string.IsNullOrWhiteSpace(a.Parameter)) throw new ToolException("INVALID_ARGUMENT", "name and parameter are required.");
        if (a.Categories == null || a.Categories.Count == 0) throw new ToolException("INVALID_ARGUMENT", "categories must not be empty.");
        var categories = a.Categories.Select(ToolUtil.Category).ToList();
        var parameterId = FindParameter(document, categories, a.Parameter);
        FilterRule rule = (a.Op ?? "equal").Trim().ToLowerInvariant() switch
        {
            "equal" => ParameterFilterRuleFactory.CreateEqualsRule(parameterId, a.Value),
            "contains" => ParameterFilterRuleFactory.CreateContainsRule(parameterId, a.Value),
            "beginswith" => ParameterFilterRuleFactory.CreateBeginsWithRule(parameterId, a.Value),
            _ => throw new ToolException("INVALID_ARGUMENT", "op must be equal, contains or beginswith.")
        };
        var filter = ParameterFilterElement.Create(document, a.Name, categories.Select(Compatibility.ElementIdCompat.FromBuiltInCategory).ToList(), new ElementParameterFilter(rule));
        var applied = false;
        if (a.ViewId.HasValue)
        {
            var view = document.GetElement(ToolUtil.Eid(a.ViewId.Value)) as View ?? throw new ToolException("ELEMENT_NOT_FOUND", "View was not found.");
            view.AddFilter(filter.Id);
            if (a.Red.HasValue && a.Green.HasValue && a.Blue.HasValue)
            {
                var overrides = new OverrideGraphicSettings();
                overrides.SetProjectionLineColor(new Color((byte)Math.Clamp(a.Red.Value, 0, 255), (byte)Math.Clamp(a.Green.Value, 0, 255), (byte)Math.Clamp(a.Blue.Value, 0, 255)));
                view.SetFilterOverrides(filter.Id, overrides);
            }
            applied = true;
        }
        return new { filterId = ToolUtil.L(filter.Id), name = filter.Name, appliedToView = applied };
    }

    private static ElementId FindParameter(Document document, IList<BuiltInCategory> categories, string name)
    {
        foreach (var category in categories)
        {
            var sample = new FilteredElementCollector(document).OfCategory(category).WhereElementIsNotElementType().FirstOrDefault();
            var parameter = sample?.LookupParameter(name);
            if (parameter != null) return parameter.Id;
        }
        throw new ToolException("PARAMETER_NOT_FOUND", $"Parameter '{name}' was not found on an element of the given categories (at least one element must exist).");
    }
}

public sealed class AddRevisionTool : WriteToolBase<AddRevisionArguments>
{
    public override string Id => McpProtocol.AddRevisionToolId;
    public override string Description => McpProtocol.AddRevisionDescription;
    protected override string Summary => "Revision added.";
    protected override object Apply(Document document, AddRevisionArguments a)
    {
        if (string.IsNullOrWhiteSpace(a.Description)) throw new ToolException("INVALID_ARGUMENT", "description is required.");
        var revision = Revision.Create(document);
        revision.Description = a.Description;
        if (!string.IsNullOrWhiteSpace(a.Date)) revision.RevisionDate = a.Date!;
        if (!string.IsNullOrWhiteSpace(a.IssuedBy)) revision.IssuedBy = a.IssuedBy!;
        if (!string.IsNullOrWhiteSpace(a.IssuedTo)) revision.IssuedTo = a.IssuedTo!;
        return new { revisionId = ToolUtil.L(revision.Id), sequence = revision.SequenceNumber, description = revision.Description };
    }
}
