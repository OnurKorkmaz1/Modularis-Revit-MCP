using Autodesk.Revit.DB;
using Modularis.Revit.Mcp.Contracts;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Modularis.Revit.Mcp.Tools;

public sealed class CreateMaterialTool : WriteToolBase<CreateMaterialArguments>
{
    public override string Id => McpProtocol.CreateMaterialToolId;
    public override string Description => McpProtocol.CreateMaterialDescription;
    protected override string Summary => "Material created.";
    protected override object Apply(Document document, CreateMaterialArguments a)
    {
        if (string.IsNullOrWhiteSpace(a.Name)) throw new ToolException("INVALID_ARGUMENT", "name is required.");
        if (ToolUtil.ByName<Material>(document, a.Name) != null) throw new ToolException("ALREADY_EXISTS", $"Material '{a.Name}' already exists.");
        var material = document.GetElement(Material.Create(document, a.Name)) as Material ?? throw new ToolException("CREATE_FAILED", "Revit did not return the material.");
        if (a.Red.HasValue && a.Green.HasValue && a.Blue.HasValue)
            material.Color = new Color((byte)Math.Clamp(a.Red.Value, 0, 255), (byte)Math.Clamp(a.Green.Value, 0, 255), (byte)Math.Clamp(a.Blue.Value, 0, 255));
        if (a.Transparency.HasValue) material.Transparency = Math.Clamp(a.Transparency.Value, 0, 100);
        return new { materialId = ToolUtil.L(material.Id), name = material.Name };
    }
}

public sealed class SetCompoundStructureTool : WriteToolBase<SetCompoundStructureArguments>
{
    public override string Id => McpProtocol.SetCompoundStructureToolId;
    public override string Description => McpProtocol.SetCompoundStructureDescription;
    protected override string Summary => "Layers set.";
    protected override object Apply(Document document, SetCompoundStructureArguments a)
    {
        if (a.Layers == null || a.Layers.Count == 0) throw new ToolException("INVALID_ARGUMENT", "layers must contain at least one layer.");
        var type = a.TypeId.HasValue
            ? document.GetElement(ToolUtil.Eid(a.TypeId.Value)) as HostObjAttributes
            : new FilteredElementCollector(document).WhereElementIsElementType().OfType<HostObjAttributes>().FirstOrDefault(t => string.Equals(t.Name, a.TypeName, StringComparison.OrdinalIgnoreCase));
        if (type == null) throw new ToolException("TYPE_NOT_FOUND", "A wall, floor or roof type was not found.");
        if (!string.IsNullOrWhiteSpace(a.DuplicateAs))
            type = type.Duplicate(a.DuplicateAs!) as HostObjAttributes ?? throw new ToolException("CREATE_FAILED", "The type could not be duplicated.");

        var layers = new List<CompoundStructureLayer>();
        foreach (var layer in a.Layers)
        {
            if (layer.ThicknessMm <= 0) throw new ToolException("INVALID_ARGUMENT", "Every layer needs a thickness above 0.");
            var function = MaterialFunctionAssignment.Structure;
            if (!string.IsNullOrWhiteSpace(layer.Function) && !Enum.TryParse(layer.Function, true, out function))
                throw new ToolException("INVALID_ARGUMENT", $"Unknown layer function '{layer.Function}'.");
            var materialId = ElementId.InvalidElementId;
            if (layer.MaterialId.HasValue || !string.IsNullOrWhiteSpace(layer.MaterialName))
                materialId = ToolUtil.Resolve<Material>(document, layer.MaterialId, layer.MaterialName, "Material").Id;
            layers.Add(new CompoundStructureLayer(ToolUtil.Mm(layer.ThicknessMm), function, materialId));
        }
        type.SetCompoundStructure(CompoundStructure.CreateSimpleCompoundStructure(layers));
        return new { typeId = ToolUtil.L(type.Id), type = type.Name, layerCount = layers.Count, totalThicknessMm = a.Layers.Sum(l => l.ThicknessMm) };
    }
}
