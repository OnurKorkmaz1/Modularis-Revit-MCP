using Autodesk.Revit.DB;
using Modularis.Revit.Mcp.Contracts;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Modularis.Revit.Mcp.Tools;

public sealed class CreateSheetTool : WriteToolBase<CreateSheetArguments>
{
    public override string Id => McpProtocol.CreateSheetToolId;
    public override string Description => McpProtocol.CreateSheetDescription;
    protected override string Summary => "Sheet created.";
    protected override object Apply(Document document, CreateSheetArguments a)
    {
        if (string.IsNullOrWhiteSpace(a.Number) || string.IsNullOrWhiteSpace(a.Name)) throw new ToolException("INVALID_ARGUMENT", "number and name are required.");
        var titleBlock = ElementId.InvalidElementId;
        if (a.TitleBlockId.HasValue || !string.IsNullOrWhiteSpace(a.TitleBlockName))
        {
            var symbol = a.TitleBlockId.HasValue
                ? document.GetElement(ToolUtil.Eid(a.TitleBlockId.Value)) as FamilySymbol
                : new FilteredElementCollector(document).OfCategory(BuiltInCategory.OST_TitleBlocks).WhereElementIsElementType().Cast<FamilySymbol>()
                    .FirstOrDefault(s => string.Equals(s.Name, a.TitleBlockName, StringComparison.OrdinalIgnoreCase) || string.Equals(s.FamilyName + ": " + s.Name, a.TitleBlockName, StringComparison.OrdinalIgnoreCase));
            if (symbol == null) throw new ToolException("TYPE_NOT_FOUND", "Title block type was not found.");
            titleBlock = symbol.Id;
        }
        var sheet = ViewSheet.Create(document, titleBlock);
        sheet.SheetNumber = a.Number;
        sheet.Name = a.Name;
        return new { sheetId = ToolUtil.L(sheet.Id), number = sheet.SheetNumber, name = sheet.Name };
    }
}

public sealed class PlaceViewportTool : WriteToolBase<PlaceViewportArguments>
{
    public override string Id => McpProtocol.PlaceViewportToolId;
    public override string Description => McpProtocol.PlaceViewportDescription;
    protected override string Summary => "Viewport placed.";
    protected override object Apply(Document document, PlaceViewportArguments a)
    {
        var sheet = document.GetElement(ToolUtil.Eid(a.SheetId)) as ViewSheet ?? throw new ToolException("ELEMENT_NOT_FOUND", $"Sheet {a.SheetId} was not found.");
        var view = document.GetElement(ToolUtil.Eid(a.ViewId)) as View ?? throw new ToolException("ELEMENT_NOT_FOUND", $"View {a.ViewId} was not found.");
        if (!Viewport.CanAddViewToSheet(document, sheet.Id, view.Id))
            throw new ToolException("CANNOT_PLACE", "This view cannot be added to the sheet (already placed on a sheet, or not a placeable view).");
        var viewport = Viewport.Create(document, sheet.Id, view.Id, new XYZ(ToolUtil.Mm(a.XMm), ToolUtil.Mm(a.YMm), 0));
        return new { viewportId = ToolUtil.L(viewport.Id), sheet = sheet.SheetNumber, view = view.Name };
    }
}

public sealed class CreatePlanViewTool : WriteToolBase<CreatePlanViewArguments>
{
    public override string Id => McpProtocol.CreatePlanViewToolId;
    public override string Description => McpProtocol.CreatePlanViewDescription;
    protected override string Summary => "Plan view created.";
    protected override object Apply(Document document, CreatePlanViewArguments a)
    {
        var level = ToolUtil.ResolveLevel(document, a.LevelId, a.LevelName);
        var family = (a.Kind ?? "floor").Trim().ToLowerInvariant() switch
        {
            "floor" => ViewFamily.FloorPlan,
            "ceiling" => ViewFamily.CeilingPlan,
            "structural" => ViewFamily.StructuralPlan,
            _ => throw new ToolException("INVALID_ARGUMENT", "kind must be floor, ceiling or structural.")
        };
        var type = new FilteredElementCollector(document).OfClass(typeof(ViewFamilyType)).Cast<ViewFamilyType>().FirstOrDefault(t => t.ViewFamily == family)
            ?? throw new ToolException("TYPE_NOT_FOUND", "The project has no view type for " + family + ".");
        var view = ViewPlan.Create(document, type.Id, level.Id);
        if (!string.IsNullOrWhiteSpace(a.Name)) view.Name = a.Name!;
        return new { viewId = ToolUtil.L(view.Id), name = view.Name, level = level.Name };
    }
}

public sealed class CreateSectionViewTool : WriteToolBase<CreateSectionViewArguments>
{
    public override string Id => McpProtocol.CreateSectionViewToolId;
    public override string Description => McpProtocol.CreateSectionViewDescription;
    protected override string Summary => "Section view created.";
    protected override object Apply(Document document, CreateSectionViewArguments a)
    {
        var p1 = new XYZ(ToolUtil.Mm(a.StartXMm), ToolUtil.Mm(a.StartYMm), 0);
        var p2 = new XYZ(ToolUtil.Mm(a.EndXMm), ToolUtil.Mm(a.EndYMm), 0);
        var length = p1.DistanceTo(p2);
        if (length < ToolUtil.Mm(100)) throw new ToolException("INVALID_ARGUMENT", "The section line is shorter than 100 mm.");
        if (a.TopZMm <= a.BottomZMm) throw new ToolException("INVALID_ARGUMENT", "topZMm must be above bottomZMm.");
        var dir = (p2 - p1).Normalize();
        var zMid = ToolUtil.Mm((a.TopZMm + a.BottomZMm) / 2);
        var height = ToolUtil.Mm(a.TopZMm - a.BottomZMm);
        var right = a.Flip ? -dir : dir;
        var transform = Transform.Identity;
        transform.Origin = new XYZ((p1.X + p2.X) / 2, (p1.Y + p2.Y) / 2, zMid);
        transform.BasisX = right;
        transform.BasisY = XYZ.BasisZ;
        transform.BasisZ = right.CrossProduct(XYZ.BasisZ);
        var box = new BoundingBoxXYZ
        {
            Transform = transform,
            Min = new XYZ(-length / 2, -height / 2, -ToolUtil.Mm(a.DepthMm)),
            Max = new XYZ(length / 2, height / 2, 0)
        };
        var type = new FilteredElementCollector(document).OfClass(typeof(ViewFamilyType)).Cast<ViewFamilyType>().FirstOrDefault(t => t.ViewFamily == ViewFamily.Section)
            ?? throw new ToolException("TYPE_NOT_FOUND", "The project has no section view type.");
        var view = ViewSection.CreateSection(document, type.Id, box);
        if (!string.IsNullOrWhiteSpace(a.Name)) view.Name = a.Name!;
        return new { viewId = ToolUtil.L(view.Id), name = view.Name };
    }
}

public sealed class ApplyViewTemplateTool : WriteToolBase<ApplyViewTemplateArguments>
{
    public override string Id => McpProtocol.ApplyViewTemplateToolId;
    public override string Description => McpProtocol.ApplyViewTemplateDescription;
    protected override string Summary => "View template applied.";
    protected override object Apply(Document document, ApplyViewTemplateArguments a)
    {
        var template = a.TemplateId.HasValue
            ? document.GetElement(ToolUtil.Eid(a.TemplateId.Value)) as View
            : new FilteredElementCollector(document).OfClass(typeof(View)).Cast<View>().FirstOrDefault(v => v.IsTemplate && string.Equals(v.Name, a.TemplateName, StringComparison.OrdinalIgnoreCase));
        if (template == null || !template.IsTemplate) throw new ToolException("TYPE_NOT_FOUND", "View template was not found.");
        var views = ToolUtil.Elements(document, a.ViewIds, 500).OfType<View>().ToList();
        var applied = new List<long>();
        var failed = new List<object>();
        foreach (var view in views)
        {
            try { view.ViewTemplateId = template.Id; applied.Add(ToolUtil.L(view.Id)); }
            catch (Exception exception) { failed.Add(new { viewId = ToolUtil.L(view.Id), error = exception.Message }); }
        }
        if (applied.Count == 0) throw new ToolException("APPLY_FAILED", "The template could not be applied to any view.");
        return new { appliedCount = applied.Count, template = template.Name, failed };
    }
}
