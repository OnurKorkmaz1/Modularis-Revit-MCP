using Autodesk.Revit.DB;
using Modularis.Revit.Mcp.Contracts;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Modularis.Revit.Mcp.Tools;

public sealed class MoveElementsTool : WriteToolBase<MoveElementsArguments>
{
    public override string Id => McpProtocol.MoveElementsToolId;
    public override string Description => McpProtocol.MoveElementsDescription;
    protected override string Summary => "Elements moved.";
    protected override object Apply(Document document, MoveElementsArguments a)
    {
        var elements = ToolUtil.Elements(document, a.ElementIds);
        var offset = new XYZ(ToolUtil.Mm(a.DxMm), ToolUtil.Mm(a.DyMm), ToolUtil.Mm(a.DzMm));
        if (offset.IsZeroLength()) throw new ToolException("INVALID_ARGUMENT", "The offset is zero.");
        ElementTransformUtils.MoveElements(document, elements.Select(e => e.Id).ToList(), offset);
        return new { moved = elements.Count, dxMm = a.DxMm, dyMm = a.DyMm, dzMm = a.DzMm };
    }
}

public sealed class RotateElementsTool : WriteToolBase<RotateElementsArguments>
{
    public override string Id => McpProtocol.RotateElementsToolId;
    public override string Description => McpProtocol.RotateElementsDescription;
    protected override string Summary => "Elements rotated.";
    protected override object Apply(Document document, RotateElementsArguments a)
    {
        var elements = ToolUtil.Elements(document, a.ElementIds);
        if (Math.Abs(a.AngleDeg) < 1e-9) throw new ToolException("INVALID_ARGUMENT", "angleDeg is zero.");
        var origin = new XYZ(ToolUtil.Mm(a.CenterXMm), ToolUtil.Mm(a.CenterYMm), 0);
        var axis = Line.CreateBound(origin, origin + XYZ.BasisZ);
        ElementTransformUtils.RotateElements(document, elements.Select(e => e.Id).ToList(), axis, a.AngleDeg * Math.PI / 180.0);
        return new { rotated = elements.Count, angleDeg = a.AngleDeg };
    }
}

public sealed class CopyElementsTool : WriteToolBase<CopyElementsArguments>
{
    public override string Id => McpProtocol.CopyElementsToolId;
    public override string Description => McpProtocol.CopyElementsDescription;
    protected override string Summary => "Elements copied.";
    protected override object Apply(Document document, CopyElementsArguments a)
    {
        var elements = ToolUtil.Elements(document, a.ElementIds, 1000);
        if (a.Count < 1 || a.Count > 200) throw new ToolException("INVALID_ARGUMENT", "count must be between 1 and 200.");
        var step = new XYZ(ToolUtil.Mm(a.DxMm), ToolUtil.Mm(a.DyMm), ToolUtil.Mm(a.DzMm));
        if (step.IsZeroLength()) throw new ToolException("INVALID_ARGUMENT", "The offset is zero.");
        var ids = elements.Select(e => e.Id).ToList();
        var created = new List<long>();
        for (var i = 1; i <= a.Count; i++)
            created.AddRange(ElementTransformUtils.CopyElements(document, ids, step * i).Select(ToolUtil.L));
        return new { createdCount = created.Count, elementIds = created };
    }
}

public sealed class ChangeElementTypeTool : WriteToolBase<ChangeElementTypeArguments>
{
    public override string Id => McpProtocol.ChangeElementTypeToolId;
    public override string Description => McpProtocol.ChangeElementTypeDescription;
    protected override string Summary => "Element types changed.";
    protected override object Apply(Document document, ChangeElementTypeArguments a)
    {
        var elements = ToolUtil.Elements(document, a.ElementIds);
        ElementType? type = a.TypeId.HasValue ? document.GetElement(ToolUtil.Eid(a.TypeId.Value)) as ElementType : null;
        if (type == null && !string.IsNullOrWhiteSpace(a.TypeName))
        {
            var category = elements[0].Category?.Id;
            type = new FilteredElementCollector(document).WhereElementIsElementType().Cast<ElementType>()
                .FirstOrDefault(t => string.Equals(t.Name, a.TypeName, StringComparison.OrdinalIgnoreCase) && (category == null || t.Category?.Id == category));
        }
        if (type == null) throw new ToolException("TYPE_NOT_FOUND", "Give a valid typeId or typeName of the same category.");
        var changed = new List<long>();
        var failed = new List<object>();
        foreach (var element in elements)
        {
            try
            {
                if (!element.IsValidType(type.Id)) { failed.Add(new { elementId = ToolUtil.L(element.Id), error = "Type is not valid for this element." }); continue; }
                var newId = element.ChangeTypeId(type.Id);
                changed.Add(ToolUtil.L(newId));
            }
            catch (Exception exception) { failed.Add(new { elementId = ToolUtil.L(element.Id), error = exception.Message }); }
        }
        if (changed.Count == 0) throw new ToolException("CHANGE_FAILED", "No element could be changed: " + string.Join("; ", failed.Take(3).Select(f => f.ToString())));
        return new { changedCount = changed.Count, elementIds = changed, type = type.Name, failed };
    }
}

public sealed class RenameElementTool : WriteToolBase<RenameElementArguments>
{
    public override string Id => McpProtocol.RenameElementToolId;
    public override string Description => McpProtocol.RenameElementDescription;
    protected override string Summary => "Element renamed.";
    protected override object Apply(Document document, RenameElementArguments a)
    {
        if (string.IsNullOrWhiteSpace(a.NewName)) throw new ToolException("INVALID_ARGUMENT", "newName is required.");
        var element = document.GetElement(ToolUtil.Eid(a.ElementId)) ?? throw new ToolException("ELEMENT_NOT_FOUND", $"Element {a.ElementId} was not found.");
        var old = element.Name;
        element.Name = a.NewName;
        return new { elementId = a.ElementId, oldName = old, newName = element.Name };
    }
}
