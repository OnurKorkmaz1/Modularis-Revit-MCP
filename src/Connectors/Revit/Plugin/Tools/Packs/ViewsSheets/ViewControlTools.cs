using Autodesk.Revit.DB;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Modularis.Revit.Mcp.Tools;

public sealed class SetCropRegionTool : WriteToolBase<SetCropRegionArguments>
{
    public override string Id => McpProtocol.SetCropRegionToolId;
    public override string Description => McpProtocol.SetCropRegionDescription;
    protected override string Summary => "Crop region updated.";
    protected override object Apply(Document document, SetCropRegionArguments a)
    {
        var view = document.GetElement(ToolUtil.Eid(a.ViewId)) as View ?? throw new ToolException("NOT_FOUND", "View was not found.");
        if (view is View3D) throw new ToolException("INVALID_ARGUMENT", "Use set_section_box for 3D views.");
        if (view is ViewSheet || view.IsTemplate) throw new ToolException("INVALID_ARGUMENT", "Choose a plan, section, elevation or drafting view.");
        var byElements = a.ElementIds != null && a.ElementIds.Count > 0;
        var byBox = a.Min != null && a.Max != null;
        if (byElements && byBox) throw new ToolException("INVALID_ARGUMENT", "Give elementIds or min/max, not both.");

        if (byElements || byBox)
        {
            XYZ min, max;
            if (byElements)
            {
                var boxes = ToolUtil.Elements(document, a.ElementIds, 2000).Select(e => e.get_BoundingBox(null)).Where(b => b != null).ToList();
                if (boxes.Count == 0) throw new ToolException("INVALID_ARGUMENT", "The elements have no geometry.");
                var margin = ToolUtil.Mm(a.MarginMm);
                min = new XYZ(boxes.Min(b => b!.Min.X) - margin, boxes.Min(b => b!.Min.Y) - margin, boxes.Min(b => b!.Min.Z) - margin);
                max = new XYZ(boxes.Max(b => b!.Max.X) + margin, boxes.Max(b => b!.Max.Y) + margin, boxes.Max(b => b!.Max.Z) + margin);
            }
            else
            {
                var p = SiteSupport.P(a.Min); var q = SiteSupport.P(a.Max);
                min = new XYZ(Math.Min(p.X, q.X), Math.Min(p.Y, q.Y), Math.Min(p.Z, q.Z));
                max = new XYZ(Math.Max(p.X, q.X), Math.Max(p.Y, q.Y), Math.Max(p.Z, q.Z));
            }
            var crop = view.CropBox;
            var inverse = crop.Transform.Inverse;
            var corners = new List<XYZ>();
            foreach (var x in new[] { min.X, max.X }) foreach (var y in new[] { min.Y, max.Y }) foreach (var z in new[] { min.Z, max.Z })
                corners.Add(inverse.OfPoint(new XYZ(x, y, z)));
            var lo = new XYZ(corners.Min(c => c.X), corners.Min(c => c.Y), crop.Min.Z);
            var hi = new XYZ(corners.Max(c => c.X), corners.Max(c => c.Y), crop.Max.Z);
            if (hi.X - lo.X < 1e-6 || hi.Y - lo.Y < 1e-6) throw new ToolException("INVALID_ARGUMENT", "The region is empty.");
            view.CropBoxActive = true;
            crop.Min = lo; crop.Max = hi;
            view.CropBox = crop;
        }
        else if (!a.CropActive.HasValue && !a.CropVisible.HasValue) throw new ToolException("INVALID_ARGUMENT", "Give elementIds, min and max, cropActive or cropVisible.");
        if (a.CropActive.HasValue) view.CropBoxActive = a.CropActive.Value;
        if (a.CropVisible.HasValue) view.CropBoxVisible = a.CropVisible.Value;
        var result = view.CropBox;
        return new { viewId = a.ViewId, cropActive = view.CropBoxActive, cropVisible = view.CropBoxVisible, widthMm = Math.Round(UnitCompat.FromInternalLengthToMillimeters(result.Max.X - result.Min.X), 1), heightMm = Math.Round(UnitCompat.FromInternalLengthToMillimeters(result.Max.Y - result.Min.Y), 1) };
    }
}

public sealed class SetWorksetVisibilityTool : WriteToolBase<SetWorksetVisibilityArguments>
{
    public override string Id => McpProtocol.SetWorksetVisibilityToolId;
    public override string Description => McpProtocol.SetWorksetVisibilityDescription;
    protected override string Summary => "Workset visibility updated.";
    protected override object Apply(Document document, SetWorksetVisibilityArguments a)
    {
        LinkSupport.RequireWorkshared(document);
        if (a.ViewIds == null || a.ViewIds.Count == 0) throw new ToolException("INVALID_ARGUMENT", "viewIds must not be empty.");
        var visibility = (a.Visibility ?? "").Trim().ToLowerInvariant() switch
        {
            "visible" => WorksetVisibility.Visible, "hidden" => WorksetVisibility.Hidden, "use_global" => WorksetVisibility.UseGlobalSetting,
            _ => throw new ToolException("INVALID_ARGUMENT", "visibility must be visible, hidden or use_global.")
        };
        var all = new FilteredWorksetCollector(document).OfKind(WorksetKind.UserWorkset).ToList();
        List<Workset> worksets;
        if (a.AllUserWorksets) worksets = all;
        else
        {
            if (a.WorksetNames == null || a.WorksetNames.Count == 0) throw new ToolException("INVALID_ARGUMENT", "Give worksetNames or allUserWorksets.");
            worksets = new List<Workset>();
            foreach (var name in a.WorksetNames)
                worksets.Add(all.FirstOrDefault(w => string.Equals(w.Name, name.Trim(), StringComparison.OrdinalIgnoreCase))
                    ?? throw new ToolException("NOT_FOUND", $"Workset '{name}' was not found. Available: {string.Join(", ", all.Select(w => w.Name).Take(20))}"));
        }
        var updated = 0;
        var skipped = new List<object>();
        foreach (var id in a.ViewIds.Distinct())
        {
            var view = document.GetElement(ToolUtil.Eid(id)) as View;
            if (view == null || view.IsTemplate) { skipped.Add(new { viewId = id, reason = "not a normal view" }); continue; }
            try { foreach (var w in worksets) view.SetWorksetVisibility(w.Id, visibility); updated++; }
            catch (Exception exception) { skipped.Add(new { viewId = id, reason = exception.Message.Split('\n')[0] }); }
        }
        if (updated == 0) throw new ToolException("NOTHING_CHANGED", "No view was changed. " + (skipped.Count > 0 ? skipped[0].ToString() : ""));
        return new { visibility = visibility.ToString(), worksets = worksets.Count, viewsUpdated = updated, skipped };
    }
}

public sealed class CreateRevisionCloudTool : WriteToolBase<CreateRevisionCloudArguments>
{
    public override string Id => McpProtocol.CreateRevisionCloudToolId;
    public override string Description => McpProtocol.CreateRevisionCloudDescription;
    protected override string Summary => "Revision cloud created.";
    protected override object Apply(Document document, CreateRevisionCloudArguments a)
    {
        var view = document.GetElement(ToolUtil.Eid(a.ViewId)) as View ?? throw new ToolException("NOT_FOUND", "View was not found.");
        if (view is View3D || view.IsTemplate) throw new ToolException("INVALID_ARGUMENT", "Revision clouds need a plan, section, elevation, drafting view or sheet.");
        var points = SiteSupport.Polygon(a.Points, "points");
        Revision revision;
        if (a.RevisionId.HasValue) revision = document.GetElement(ToolUtil.Eid(a.RevisionId.Value)) as Revision ?? throw new ToolException("NOT_FOUND", "Revision was not found.");
        else
        {
            var last = Revision.GetAllRevisionIds(document).LastOrDefault() ?? throw new ToolException("NOT_FOUND", "The project has no revision. Create one with add_revision first.");
            revision = (Revision)document.GetElement(last);
        }
        if (revision.Issued) throw new ToolException("INVALID_ARGUMENT", $"Revision '{revision.Description}' is already issued. Choose an open revision.");
        var normal = view.ViewDirection;
        var origin = view.Origin;
        var flat = points.Select(p => p - normal * (p - origin).DotProduct(normal)).ToList();
        var curves = new List<Curve>();
        for (var i = 0; i < flat.Count; i++)
        {
            var next = flat[(i + 1) % flat.Count];
            if (flat[i].DistanceTo(next) < document.Application.ShortCurveTolerance) throw new ToolException("INVALID_ARGUMENT", "Two neighbouring points are too close together.");
            curves.Add(Line.CreateBound(flat[i], next));
        }
        var cloud = RevisionCloud.Create(document, view, revision.Id, curves);
        return new { revisionCloudId = ToolUtil.L(cloud.Id), revisionId = ToolUtil.L(revision.Id), revisionNumber = revision.SequenceNumber };
    }
}

public sealed class PlaceDetailComponentTool : WriteToolBase<PlaceDetailComponentArguments>
{
    public override string Id => McpProtocol.PlaceDetailComponentToolId;
    public override string Description => McpProtocol.PlaceDetailComponentDescription;
    protected override string Summary => "Detail components placed.";
    protected override object Apply(Document document, PlaceDetailComponentArguments a)
    {
        var view = document.GetElement(ToolUtil.Eid(a.ViewId)) as View ?? throw new ToolException("NOT_FOUND", "View was not found.");
        if (view is View3D || view.IsTemplate) throw new ToolException("INVALID_ARGUMENT", "Detail components need a plan, section, elevation, drafting or legend view.");
        if (a.Points == null || a.Points.Count == 0) throw new ToolException("INVALID_ARGUMENT", "points must not be empty.");
        if (a.Points.Count > 500) throw new ToolException("INVALID_ARGUMENT", "At most 500 points per call.");
        FamilySymbol? symbol;
        if (a.SymbolId.HasValue) symbol = document.GetElement(ToolUtil.Eid(a.SymbolId.Value)) as FamilySymbol;
        else
        {
            if (string.IsNullOrWhiteSpace(a.FamilyName)) throw new ToolException("INVALID_ARGUMENT", "Give symbolId or familyName.");
            var candidates = new FilteredElementCollector(document).OfClass(typeof(FamilySymbol)).Cast<FamilySymbol>()
                .Where(s => string.Equals(s.FamilyName, a.FamilyName, StringComparison.OrdinalIgnoreCase)).ToList();
            symbol = string.IsNullOrWhiteSpace(a.TypeName) ? (candidates.Count == 1 ? candidates[0] : null)
                : candidates.FirstOrDefault(s => string.Equals(s.Name, a.TypeName, StringComparison.OrdinalIgnoreCase));
            if (symbol == null && candidates.Count > 1) throw new ToolException("INVALID_ARGUMENT", "The family has several types. Give typeName.");
        }
        if (symbol == null) throw new ToolException("NOT_FOUND", "Family type was not found.");
        if (symbol.Category == null || ElementIdCompat.ToInt64(symbol.Category.Id) != (long)BuiltInCategory.OST_DetailComponents)
            throw new ToolException("INVALID_ARGUMENT", "The family is not a detail component.");
        if (!symbol.IsActive) symbol.Activate();
        var ids = new List<long>();
        foreach (var point in a.Points)
        {
            var location = SiteSupport.P(point);
            var instance = document.Create.NewFamilyInstance(location, symbol, view);
            if (Math.Abs(a.RotationDeg) > 1e-9)
                ElementTransformUtils.RotateElement(document, instance.Id, Line.CreateBound(location, location + view.ViewDirection), a.RotationDeg * Math.PI / 180.0);
            ids.Add(ToolUtil.L(instance.Id));
        }
        return new { placed = ids.Count, family = symbol.FamilyName, type = symbol.Name, elementIds = ids.Take(200).ToList() };
    }
}
