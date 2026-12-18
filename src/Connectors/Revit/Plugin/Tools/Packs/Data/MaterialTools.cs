using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Modularis.Revit.Mcp.Tools;

internal static class MaterialOps
{
    public static Material One(Document document, long? id, string? name)
    {
        Material? m = null;
        if (id.HasValue) m = document.GetElement(ToolUtil.Eid(id.Value)) as Material;
        else if (!string.IsNullOrWhiteSpace(name))
            m = new FilteredElementCollector(document).OfClass(typeof(Material)).Cast<Material>().FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));
        else throw new ToolException("INVALID_ARGUMENT", "Give materialId or materialName.");
        return m ?? throw new ToolException("NOT_FOUND", "Material was not found.");
    }

    public static Color ParseColor(string text)
    {
        var t = (text ?? "").Trim().TrimStart('#');
        if (t.Length != 6 || !int.TryParse(t, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var v))
            throw new ToolException("INVALID_ARGUMENT", $"'{text}' is not a #RRGGBB colour.");
        return new Color((byte)((v >> 16) & 255), (byte)((v >> 8) & 255), (byte)(v & 255));
    }

    public static string Hex(Color? c) => c == null || !c.IsValid ? "" : $"#{c.Red:X2}{c.Green:X2}{c.Blue:X2}";

    public static ElementId Pattern(Document document, string name)
    {
        var p = new FilteredElementCollector(document).OfClass(typeof(FillPatternElement)).Cast<FillPatternElement>()
            .FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));
        return p?.Id ?? throw new ToolException("NOT_FOUND", $"Fill pattern '{name}' was not found.");
    }

    public static string AssetName(Document document, ElementId id)
        => id == ElementId.InvalidElementId ? "" : document.GetElement(id)?.Name ?? "";
}

public sealed class GetMaterialPropertiesTool : DirectToolBase<GetMaterialPropertiesArguments>
{
    public override string Id => McpProtocol.GetMaterialPropertiesToolId;
    public override string Description => McpProtocol.GetMaterialPropertiesDescription;

    protected override object Run(UIApplication application, Document document, GetMaterialPropertiesArguments a, out string summary)
    {
        IEnumerable<Material> materials;
        if (a.MaterialIds != null && a.MaterialIds.Count > 0) materials = a.MaterialIds.Select(i => document.GetElement(ToolUtil.Eid(i))).OfType<Material>();
        else
        {
            materials = new FilteredElementCollector(document).OfClass(typeof(Material)).Cast<Material>();
            if (!string.IsNullOrWhiteSpace(a.NameContains)) materials = materials.Where(m => m.Name.IndexOf(a.NameContains, StringComparison.OrdinalIgnoreCase) >= 0);
        }
        var list = materials.OrderBy(m => m.Name, StringComparer.OrdinalIgnoreCase).Take(Math.Clamp(a.MaxItems, 1, 500)).ToList();
        string P(Material m, BuiltInParameter bip) => m.get_Parameter(bip) is Parameter p ? SheetOps.Text(p) : "";
        var rows = list.Select(m => new
        {
            id = ToolUtil.L(m.Id), name = m.Name, materialClass = m.MaterialClass, category = m.MaterialCategory,
            color = MaterialOps.Hex(m.Color), transparency = m.Transparency, shininess = m.Shininess, smoothness = m.Smoothness,
            surfacePattern = MaterialOps.AssetName(document, m.SurfaceForegroundPatternId), surfacePatternColor = MaterialOps.Hex(m.SurfaceForegroundPatternColor),
            cutPattern = MaterialOps.AssetName(document, m.CutForegroundPatternId), cutPatternColor = MaterialOps.Hex(m.CutForegroundPatternColor),
            useRenderAppearanceForShading = m.UseRenderAppearanceForShading,
            appearanceAsset = MaterialOps.AssetName(document, m.AppearanceAssetId),
            structuralAsset = MaterialOps.AssetName(document, m.StructuralAssetId),
            thermalAsset = MaterialOps.AssetName(document, m.ThermalAssetId),
            description = P(m, BuiltInParameter.ALL_MODEL_DESCRIPTION), manufacturer = P(m, BuiltInParameter.ALL_MODEL_MANUFACTURER),
            model = P(m, BuiltInParameter.ALL_MODEL_MODEL), cost = P(m, BuiltInParameter.ALL_MODEL_COST),
            url = P(m, BuiltInParameter.ALL_MODEL_URL), comments = P(m, BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS), mark = P(m, BuiltInParameter.ALL_MODEL_MARK)
        }).ToList();
        summary = $"{rows.Count} materials.";
        return new { count = rows.Count, materials = rows };
    }
}

public sealed class SetMaterialIdentityTool : WriteToolBase<SetMaterialIdentityArguments>
{
    public override string Id => McpProtocol.SetMaterialIdentityToolId;
    public override string Description => McpProtocol.SetMaterialIdentityDescription;
    protected override string Summary => "Material identity updated.";

    protected override object Apply(Document document, SetMaterialIdentityArguments a)
    {
        var material = MaterialOps.One(document, a.MaterialId, a.MaterialName);
        if (a.Values == null || a.Values.Count == 0) throw new ToolException("INVALID_ARGUMENT", "values is required.");
        var done = new List<string>(); var failed = new List<object>();
        foreach (var kv in a.Values)
        {
            var key = kv.Key.Trim().ToLowerInvariant();
            if (key == "class") { material.MaterialClass = kv.Value; done.Add(kv.Key); continue; }
            if (key == "category") { material.MaterialCategory = kv.Value; done.Add(kv.Key); continue; }
            BuiltInParameter? bip = key switch
            {
                "description" => BuiltInParameter.ALL_MODEL_DESCRIPTION, "manufacturer" => BuiltInParameter.ALL_MODEL_MANUFACTURER,
                "model" => BuiltInParameter.ALL_MODEL_MODEL, "cost" => BuiltInParameter.ALL_MODEL_COST, "url" => BuiltInParameter.ALL_MODEL_URL,
                "comments" => BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS, "keynote" => BuiltInParameter.KEYNOTE_PARAM, "mark" => BuiltInParameter.ALL_MODEL_MARK,
                _ => null
            };
            if (bip == null) { failed.Add(new { field = kv.Key, error = "Unknown identity field." }); continue; }
            var p = material.get_Parameter(bip.Value);
            if (p == null) { failed.Add(new { field = kv.Key, error = "The material has no such parameter." }); continue; }
            var error = ParameterSupport.TrySet(p, kv.Value);
            if (error == null) done.Add(kv.Key); else failed.Add(new { field = kv.Key, error });
        }
        return new { material = material.Name, updated = done, failed };
    }
}

public sealed class SetMaterialAppearanceTool : WriteToolBase<SetMaterialAppearanceArguments>
{
    public override string Id => McpProtocol.SetMaterialAppearanceToolId;
    public override string Description => McpProtocol.SetMaterialAppearanceDescription;
    protected override string Summary => "Material appearance updated.";

    protected override object Apply(Document document, SetMaterialAppearanceArguments a)
    {
        var m = MaterialOps.One(document, a.MaterialId, a.MaterialName);
        var changed = new List<string>();
        if (a.Color != null) { m.Color = MaterialOps.ParseColor(a.Color); changed.Add("color"); }
        if (a.TransparencyPercent.HasValue) { m.Transparency = Math.Clamp(a.TransparencyPercent.Value, 0, 100); changed.Add("transparency"); }
        if (a.Shininess.HasValue) { m.Shininess = Math.Clamp(a.Shininess.Value, 0, 128); changed.Add("shininess"); }
        if (a.Smoothness.HasValue) { m.Smoothness = Math.Clamp(a.Smoothness.Value, 0, 100); changed.Add("smoothness"); }
        if (a.SurfacePatternName != null) { m.SurfaceForegroundPatternId = MaterialOps.Pattern(document, a.SurfacePatternName); changed.Add("surfacePattern"); }
        if (a.SurfacePatternColor != null) { m.SurfaceForegroundPatternColor = MaterialOps.ParseColor(a.SurfacePatternColor); changed.Add("surfacePatternColor"); }
        if (a.CutPatternName != null) { m.CutForegroundPatternId = MaterialOps.Pattern(document, a.CutPatternName); changed.Add("cutPattern"); }
        if (a.CutPatternColor != null) { m.CutForegroundPatternColor = MaterialOps.ParseColor(a.CutPatternColor); changed.Add("cutPatternColor"); }
        if (a.AppearanceAssetName != null)
        {
            var asset = new FilteredElementCollector(document).OfClass(typeof(AppearanceAssetElement)).Cast<AppearanceAssetElement>()
                .FirstOrDefault(x => string.Equals(x.Name, a.AppearanceAssetName, StringComparison.OrdinalIgnoreCase))
                ?? throw new ToolException("NOT_FOUND", $"Appearance asset '{a.AppearanceAssetName}' was not found in the project.");
            m.AppearanceAssetId = asset.Id; changed.Add("appearanceAsset");
        }
        if (a.UseRenderAppearanceForShading.HasValue) { m.UseRenderAppearanceForShading = a.UseRenderAppearanceForShading.Value; changed.Add("useRenderAppearanceForShading"); }
        if (changed.Count == 0) throw new ToolException("INVALID_ARGUMENT", "Nothing to change.");
        return new { material = m.Name, changed };
    }
}

public sealed class SetMaterialAssetsTool : WriteToolBase<SetMaterialAssetsArguments>
{
    public override string Id => McpProtocol.SetMaterialAssetsToolId;
    public override string Description => McpProtocol.SetMaterialAssetsDescription;
    protected override string Summary => "Material assets updated.";

    protected override object Apply(Document document, SetMaterialAssetsArguments a)
    {
        var m = MaterialOps.One(document, a.MaterialId, a.MaterialName);
        var changed = new List<string>();
        PropertySetElement Find(string name, bool structural)
            => new FilteredElementCollector(document).OfClass(typeof(PropertySetElement)).Cast<PropertySetElement>()
                .FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase) && (structural ? SafeStructural(x) : SafeThermal(x)))
                ?? throw new ToolException("NOT_FOUND", $"{(structural ? "Structural" : "Thermal")} asset '{name}' was not found in the project.");
        if (a.ClearStructural) { m.StructuralAssetId = ElementId.InvalidElementId; changed.Add("structural cleared"); }
        else if (!string.IsNullOrWhiteSpace(a.StructuralAssetName)) { m.StructuralAssetId = Find(a.StructuralAssetName!, true).Id; changed.Add("structural"); }
        if (a.ClearThermal) { m.ThermalAssetId = ElementId.InvalidElementId; changed.Add("thermal cleared"); }
        else if (!string.IsNullOrWhiteSpace(a.ThermalAssetName)) { m.ThermalAssetId = Find(a.ThermalAssetName!, false).Id; changed.Add("thermal"); }
        if (changed.Count == 0) throw new ToolException("INVALID_ARGUMENT", "Nothing to change.");
        return new { material = m.Name, changed };
    }

    private static bool SafeStructural(PropertySetElement e) { try { return e.GetStructuralAsset() != null; } catch { return false; } }
    private static bool SafeThermal(PropertySetElement e) { try { return e.GetThermalAsset() != null; } catch { return false; } }
}

public sealed class DuplicateMaterialTool : WriteToolBase<DuplicateMaterialArguments>
{
    public override string Id => McpProtocol.DuplicateMaterialToolId;
    public override string Description => McpProtocol.DuplicateMaterialDescription;
    protected override string Summary => "Material duplicated.";

    protected override object Apply(Document document, DuplicateMaterialArguments a)
    {
        if (string.IsNullOrWhiteSpace(a.NewName)) throw new ToolException("INVALID_ARGUMENT", "newName is required.");
        var source = MaterialOps.One(document, a.MaterialId, a.MaterialName);
        if (new FilteredElementCollector(document).OfClass(typeof(Material)).Cast<Material>().Any(x => string.Equals(x.Name, a.NewName, StringComparison.OrdinalIgnoreCase)))
            throw new ToolException("INVALID_ARGUMENT", $"A material named '{a.NewName}' already exists.");
        var copy = source.Duplicate(a.NewName);
        return new { source = source.Name, newId = ToolUtil.L(copy.Id), name = copy.Name };
    }
}

public sealed class AssignMaterialToElementTool : WriteToolBase<AssignMaterialToElementArguments>
{
    public override string Id => McpProtocol.AssignMaterialToElementToolId;
    public override string Description => McpProtocol.AssignMaterialToElementDescription;
    protected override string Summary => "Material assigned.";

    protected override object Apply(Document document, AssignMaterialToElementArguments a)
    {
        if (a.ElementIds == null || a.ElementIds.Count == 0) throw new ToolException("INVALID_ARGUMENT", "elementIds is required.");
        var material = MaterialOps.One(document, a.MaterialId, a.MaterialName);
        var name = string.IsNullOrWhiteSpace(a.ParameterName) ? "Material" : a.ParameterName!;
        int set = 0; var failed = new List<object>();
        foreach (var id in a.ElementIds.Distinct())
        {
            var element = document.GetElement(ToolUtil.Eid(id));
            if (element == null) { failed.Add(new { id, error = "Element not found." }); continue; }
            var p = ParameterSupport.Find(element, name, true, out _);
            if (p == null || p.StorageType != StorageType.ElementId || p.IsReadOnly) { failed.Add(new { id, error = $"No writable material parameter '{name}'." }); continue; }
            if (p.Set(material.Id)) set++; else failed.Add(new { id, error = "Revit refused the value." });
        }
        return new { material = material.Name, set, failedCount = failed.Count, failed = failed.Take(50).ToList() };
    }
}

public sealed class GetMaterialTakeoffTool : DirectToolBase<GetMaterialTakeoffArguments>
{
    public override string Id => McpProtocol.GetMaterialTakeoffToolId;
    public override string Description => McpProtocol.GetMaterialTakeoffDescription;

    protected override object Run(UIApplication application, Document document, GetMaterialTakeoffArguments a, out string summary)
    {
        IEnumerable<Element> elements;
        if (a.ElementIds != null && a.ElementIds.Count > 0) elements = a.ElementIds.Select(i => document.GetElement(ToolUtil.Eid(i))).Where(e => e != null)!;
        else if (a.Categories != null && a.Categories.Count > 0)
        {
            var cats = a.Categories.Select(c => ToolUtil.Category(c)).ToList();
            elements = new FilteredElementCollector(document).WherePasses(new ElementMulticategoryFilter(cats)).WhereElementIsNotElementType().ToList();
        }
        else
            elements = new FilteredElementCollector(document).WhereElementIsNotElementType().Where(e => e.Category != null && e.Category.CategoryType == CategoryType.Model);
        ElementId? levelId = string.IsNullOrWhiteSpace(a.LevelName) ? null : ToolUtil.ResolveLevel(document, null, a.LevelName).Id;

        var totals = new Dictionary<(long, string), (double area, double volume, int count)>();
        var counted = 0;
        foreach (var e in elements)
        {
            if (levelId != null && e.LevelId != levelId) continue;
            ICollection<ElementId> ids;
            try { ids = e.GetMaterialIds(false); } catch { continue; }
            if (ids.Count == 0) continue;
            counted++;
            foreach (var mid in ids)
            {
                var key = (ToolUtil.L(mid), a.GroupByCategory ? e.Category?.Name ?? "" : "");
                totals.TryGetValue(key, out var t);
                totals[key] = (t.area + e.GetMaterialArea(mid, false), t.volume + e.GetMaterialVolume(mid), t.count + 1);
            }
        }
        var rows = totals.Select(kv =>
        {
            var m = document.GetElement(ToolUtil.Eid(kv.Key.Item1)) as Material;
            return new
            {
                materialId = kv.Key.Item1, material = m?.Name ?? "(none)", category = kv.Key.Item2.Length == 0 ? null : kv.Key.Item2,
                areaM2 = RoomOps.M2(kv.Value.area), volumeM3 = Math.Round(kv.Value.volume * 0.028316846592, 4), elementCount = kv.Value.count
            };
        }).OrderByDescending(r => r.volumeM3).ThenBy(r => r.material, StringComparer.OrdinalIgnoreCase).ToList();
        var max = Math.Clamp(a.MaxRows, 1, 2000);
        summary = $"{rows.Count} material rows from {counted} elements.";
        return new { elementsCounted = counted, rowCount = rows.Count, rows = rows.Take(max).ToList(), truncated = rows.Count > max };
    }
}
