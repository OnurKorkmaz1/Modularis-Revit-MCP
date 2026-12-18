using Autodesk.Revit.DB;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Modularis.Revit.Mcp.Tools;

public sealed class EditWallTool : WriteToolBase<EditWallArguments>
{
    public override string Id => McpProtocol.EditWallToolId;
    public override string Description => McpProtocol.EditWallDescription;
    protected override string Summary => "Walls edited.";

    protected override object Apply(Document document, EditWallArguments a)
    {
        var walls = ToolUtil.Elements(document, a.ElementIds, 2000);
        var baseLevel = (a.BaseLevelId.HasValue || !string.IsNullOrWhiteSpace(a.BaseLevelName)) ? ToolUtil.ResolveLevel(document, a.BaseLevelId, a.BaseLevelName) : null;
        var topLevel = (a.TopLevelId.HasValue || !string.IsNullOrWhiteSpace(a.TopLevelName)) ? ToolUtil.ResolveLevel(document, a.TopLevelId, a.TopLevelName) : null;
        if (topLevel != null && a.UnconnectedHeightMm.HasValue) throw new ToolException("INVALID_ARGUMENT", "Give a top level or an unconnected height, not both.");
        var wallType = (a.WallTypeId.HasValue || !string.IsNullOrWhiteSpace(a.WallTypeName)) ? ToolUtil.Resolve<WallType>(document, a.WallTypeId, a.WallTypeName, "Wall type") : null;
        int? locationLine = null;
        if (!string.IsNullOrWhiteSpace(a.LocationLine))
        {
            if (!Enum.TryParse<WallLocationLine>(a.LocationLine.Trim(), true, out var line))
                throw new ToolException("INVALID_ARGUMENT", "locationLine must be WallCenterline, CoreCenterline, FinishFaceExterior, FinishFaceInterior, CoreExterior or CoreInterior.");
            locationLine = (int)line;
        }
        if (a.AttachTopToId.HasValue && a.DetachTop) throw new ToolException("INVALID_ARGUMENT", "attachTopToId and detachTop exclude each other.");
        if (a.AttachBaseToId.HasValue && a.DetachBase) throw new ToolException("INVALID_ARGUMENT", "attachBaseToId and detachBase exclude each other.");
        var changed = a.Flip || a.AllowJoinAtStart.HasValue || a.AllowJoinAtEnd.HasValue || a.AttachTopToId.HasValue || a.AttachBaseToId.HasValue || a.DetachTop || a.DetachBase
            || baseLevel != null || topLevel != null || a.BaseOffsetMm.HasValue || a.TopOffsetMm.HasValue || a.UnconnectedHeightMm.HasValue || wallType != null || locationLine.HasValue;
        if (!changed) throw new ToolException("INVALID_ARGUMENT", "Nothing to change.");

        var results = new List<object>();
        foreach (var element in walls)
        {
            if (element is not Wall wall) throw new ToolException("INVALID_ARGUMENT", $"Element {ToolUtil.L(element.Id)} is not a wall.");
            var notes = new List<string>();
            if (wallType != null) wall.WallType = wallType;
            if (locationLine.HasValue) wall.get_Parameter(BuiltInParameter.WALL_KEY_REF_PARAM)?.Set(locationLine.Value);
            if (baseLevel != null) wall.get_Parameter(BuiltInParameter.WALL_BASE_CONSTRAINT)?.Set(baseLevel.Id);
            if (a.BaseOffsetMm.HasValue) wall.get_Parameter(BuiltInParameter.WALL_BASE_OFFSET)?.Set(ToolUtil.Mm(a.BaseOffsetMm.Value));
            if (topLevel != null) wall.get_Parameter(BuiltInParameter.WALL_HEIGHT_TYPE)?.Set(topLevel.Id);
            if (a.UnconnectedHeightMm.HasValue)
            {
                wall.get_Parameter(BuiltInParameter.WALL_HEIGHT_TYPE)?.Set(ElementId.InvalidElementId);
                wall.get_Parameter(BuiltInParameter.WALL_USER_HEIGHT_PARAM)?.Set(ToolUtil.Mm(a.UnconnectedHeightMm.Value));
            }
            if (a.TopOffsetMm.HasValue) wall.get_Parameter(BuiltInParameter.WALL_TOP_OFFSET)?.Set(ToolUtil.Mm(a.TopOffsetMm.Value));

            if (a.DetachTop) foreach (var id in wall.GetAttachmentIds(AttachmentLocation.Top).ToList()) wall.RemoveAttachment(id, AttachmentLocation.Top);
            if (a.DetachBase) foreach (var id in wall.GetAttachmentIds(AttachmentLocation.Base).ToList()) wall.RemoveAttachment(id, AttachmentLocation.Base);
            if (a.AttachTopToId.HasValue) Attach(document, wall, a.AttachTopToId.Value, AttachmentLocation.Top, "top", notes);
            if (a.AttachBaseToId.HasValue) Attach(document, wall, a.AttachBaseToId.Value, AttachmentLocation.Base, "base", notes);

            if (a.Flip) wall.Flip();
            if (a.AllowJoinAtStart.HasValue) { if (a.AllowJoinAtStart.Value) WallUtils.AllowWallJoinAtEnd(wall, 0); else WallUtils.DisallowWallJoinAtEnd(wall, 0); }
            if (a.AllowJoinAtEnd.HasValue) { if (a.AllowJoinAtEnd.Value) WallUtils.AllowWallJoinAtEnd(wall, 1); else WallUtils.DisallowWallJoinAtEnd(wall, 1); }
            results.Add(new { wallId = ToolUtil.L(wall.Id), notes = notes.Count == 0 ? null : notes });
        }
        return new { count = results.Count, walls = results };
    }

    private static void Attach(Document document, Wall wall, long targetId, AttachmentLocation where, string label, List<string> notes)
    {
        var target = ToolUtil.Eid(targetId);
        if (document.GetElement(target) == null) throw new ToolException("ELEMENT_NOT_FOUND", $"Attach target {targetId} was not found.");
        if (!Wall.IsValidTargetAttachment(document, target)) { notes.Add($"{label}: element {targetId} cannot be a wall attachment target"); return; }
        wall.AddAttachment(target, where);
    }
}

public sealed class CreateProfileWallTool : WriteToolBase<CreateProfileWallArguments>
{
    public override string Id => McpProtocol.CreateProfileWallToolId;
    public override string Description => McpProtocol.CreateProfileWallDescription;
    protected override string Summary => "Profile wall created.";

    protected override object Apply(Document document, CreateProfileWallArguments a)
    {
        if (a.Profile == null || a.Profile.Count < 3) throw new ToolException("INVALID_ARGUMENT", "profile needs at least 3 points.");
        if (a.Profile.Count > 500) throw new ToolException("INVALID_ARGUMENT", "profile has too many points.");
        var level = ToolUtil.ResolveLevel(document, a.LevelId, a.LevelName);
        var type = ToolUtil.Resolve<WallType>(document, a.WallTypeId, a.WallTypeName, "Wall type");
        var start = new XYZ(ToolUtil.Mm(a.StartXMm), ToolUtil.Mm(a.StartYMm), level.Elevation);
        var end = new XYZ(ToolUtil.Mm(a.EndXMm), ToolUtil.Mm(a.EndYMm), level.Elevation);
        var run = end - start;
        if (run.GetLength() < document.Application.ShortCurveTolerance) throw new ToolException("INVALID_ARGUMENT", "The wall baseline is too short.");
        var direction = run.Normalize();
        var points = a.Profile.Select(p => start + direction * ToolUtil.Mm(p.AlongMm) + XYZ.BasisZ * ToolUtil.Mm(p.HeightMm)).ToList();
        var tolerance = document.Application.ShortCurveTolerance;
        var curves = new List<Curve>();
        for (var i = 0; i < points.Count; i++)
        {
            var p = points[i]; var q = points[(i + 1) % points.Count];
            if (p.DistanceTo(q) < tolerance * 1.01) throw new ToolException("INVALID_ARGUMENT", "A profile edge is too short.");
            curves.Add(Line.CreateBound(p, q));
        }
        var wall = Wall.Create(document, curves, type.Id, level.Id, a.Structural);
        return new { wallId = ToolUtil.L(wall.Id), type = type.Name, level = level.Name, lengthMm = Math.Round(UnitCompat.FromInternalLengthToMillimeters(run.GetLength()), 1) };
    }
}

public sealed class CreateWallSweepTool : WriteToolBase<CreateWallSweepArguments>
{
    public override string Id => McpProtocol.CreateWallSweepToolId;
    public override string Description => McpProtocol.CreateWallSweepDescription;
    protected override string Summary => "Wall sweeps created.";

    protected override object Apply(Document document, CreateWallSweepArguments a)
    {
        if (a.WallIds == null || a.WallIds.Count == 0) throw new ToolException("INVALID_ARGUMENT", "wallIds must not be empty.");
        if (a.WallIds.Count > 1000) throw new ToolException("INVALID_ARGUMENT", "At most 1000 walls per call.");
        var profile = ArchSupport.Symbol(document, a.ProfileId, a.ProfileFamilyName, a.ProfileTypeName);
        var from = (a.MeasuredFrom ?? "base").Trim().ToLowerInvariant();
        if (from != "base" && from != "top") throw new ToolException("INVALID_ARGUMENT", "measuredFrom must be base or top.");
        var side = (a.Side ?? "exterior").Trim().ToLowerInvariant();
        if (side != "exterior" && side != "interior") throw new ToolException("INVALID_ARGUMENT", "side must be exterior or interior.");
        var type = a.Reveal ? WallSweepType.Reveal : WallSweepType.Sweep;
        var sweepCategory = a.Reveal ? BuiltInCategory.OST_Reveals : BuiltInCategory.OST_Cornices;
        var sweepTypes = new FilteredElementCollector(document).OfCategory(sweepCategory).WhereElementIsElementType().ToList();
        var sweepType = string.IsNullOrWhiteSpace(a.SweepTypeName) ? sweepTypes.FirstOrDefault() : sweepTypes.FirstOrDefault(t => string.Equals(t.Name, a.SweepTypeName, StringComparison.OrdinalIgnoreCase));
        if (sweepType == null) throw new ToolException("NOT_FOUND", a.Reveal ? "The project has no reveal type." : "The project has no wall sweep type.");
        var created = new List<object>();
        var skipped = new List<object>();
        foreach (var id in a.WallIds.Distinct())
        {
            var wall = document.GetElement(ToolUtil.Eid(id)) as Wall;
            if (wall == null) { skipped.Add(new { wallId = id, reason = "not a wall" }); continue; }
            if (!WallSweep.WallAllowsWallSweep(wall)) { skipped.Add(new { wallId = id, reason = "this wall cannot take a sweep" }); continue; }
            var info = new WallSweepInfo(type, false)
            {
                Distance = ToolUtil.Mm(a.DistanceMm),
                DistanceMeasuredFrom = from == "top" ? DistanceMeasuredFrom.Top : DistanceMeasuredFrom.Base,
                WallSide = side == "interior" ? WallSide.Interior : WallSide.Exterior,
                WallOffset = ToolUtil.Mm(a.WallOffsetMm),
                ProfileId = profile.Id,
                CutsWall = a.CutsWall ?? a.Reveal
            };
            var sweep = WallSweep.Create(wall, sweepType.Id, info);
            created.Add(new { wallId = id, sweepId = ToolUtil.L(sweep.Id) });
        }
        return new { count = created.Count, created, skipped };
    }
}

public sealed class CreateSlopedFloorTool : WriteToolBase<CreateSlopedFloorArguments>
{
    public override string Id => McpProtocol.CreateSlopedFloorToolId;
    public override string Description => McpProtocol.CreateSlopedFloorDescription;
    protected override string Summary => "Sloped floor created.";

    protected override object Apply(Document document, CreateSlopedFloorArguments a)
    {
        var level = ToolUtil.ResolveLevel(document, a.LevelId, a.LevelName);
        var type = ToolUtil.Resolve<FloorType>(document, a.FloorTypeId, a.FloorTypeName, "Floor type");
        var polygon = ArchSupport.Polygon(a.Profile, level.Elevation, "profile");
        var loop = new CurveLoop();
        foreach (var edge in ArchSupport.Edges(polygon, document)) loop.Append(edge);
        var p0 = new XYZ(ToolUtil.Mm(a.ArrowStart.XMm), ToolUtil.Mm(a.ArrowStart.YMm), level.Elevation);
        var p1 = new XYZ(ToolUtil.Mm(a.ArrowEnd.XMm), ToolUtil.Mm(a.ArrowEnd.YMm), level.Elevation);
        if (p0.DistanceTo(p1) < document.Application.ShortCurveTolerance * 1.01) throw new ToolException("INVALID_ARGUMENT", "The slope arrow is too short.");
        if (a.SlopePercent == 0 || Math.Abs(a.SlopePercent) > 100) throw new ToolException("INVALID_ARGUMENT", "slopePercent must be non-zero and within +-100.");
        var floor = Floor.Create(document, new List<CurveLoop> { loop }, type.Id, level.Id, a.Structural, Line.CreateBound(p0, p1), a.SlopePercent / 100.0);

        // Report the slope Revit actually produced, so the unit of the API value is never a guess.
        document.Regenerate();
        double? measured = null;
        var box = floor.get_BoundingBox(null);
        if (box != null)
        {
            var direction = (p1 - p0).Normalize();
            var along = polygon.Select(p => p.DotProduct(direction)).ToList();
            var span = along.Max() - along.Min();
            var thickness = floor.get_Parameter(BuiltInParameter.FLOOR_ATTR_THICKNESS_PARAM)?.AsDouble() ?? type.get_Parameter(BuiltInParameter.FLOOR_ATTR_DEFAULT_THICKNESS_PARAM)?.AsDouble() ?? 0;
            if (span > 1e-9) measured = Math.Round(((box.Max.Z - box.Min.Z) - thickness) / span * 100.0, 3);
        }
        return new
        {
            floorId = ToolUtil.L(floor.Id), type = type.Name, level = level.Name, requestedSlopePercent = a.SlopePercent, measuredSlopePercent = measured,
            areaM2 = Math.Round(floor.get_Parameter(BuiltInParameter.HOST_AREA_COMPUTED)?.AsDouble() * ArchSupport.SqFtToM2 ?? 0, 3)
        };
    }
}

public sealed class EditSlabShapeTool : WriteToolBase<EditSlabShapeArguments>
{
    public override string Id => McpProtocol.EditSlabShapeToolId;
    public override string Description => McpProtocol.EditSlabShapeDescription;
    protected override string Summary => "Slab shape edited.";

    protected override object Apply(Document document, EditSlabShapeArguments a)
    {
        var floor = document.GetElement(ToolUtil.Eid(a.FloorId)) as Floor ?? throw new ToolException("NOT_FOUND", $"Floor {a.FloorId} was not found.");
        var editor = floor.GetSlabShapeEditor() ?? throw new ToolException("INVALID_ARGUMENT", "This floor does not support shape editing.");
        if ((a.AddPoints == null || a.AddPoints.Count == 0) && (a.VertexOffsets == null || a.VertexOffsets.Count == 0) && !a.Reset)
            throw new ToolException("INVALID_ARGUMENT", "Give addPoints, vertexOffsets or reset.");
        if (a.Reset) editor.ResetSlabShape();
        if (!editor.IsEnabled) editor.Enable();

        var topZ = floor.get_BoundingBox(null)?.Max.Z ?? 0;
        var added = 0;
        foreach (var p in a.AddPoints ?? new List<SlabPointArguments>())
        {
            var vertex = editor.AddPoint(new XYZ(ToolUtil.Mm(p.XMm), ToolUtil.Mm(p.YMm), topZ));
            if (vertex == null) throw new ToolException("OPERATION_FAILED", $"Revit did not add a point at ({p.XMm}, {p.YMm}). It must lie inside the slab.");
            editor.ModifySubElement(vertex, ToolUtil.Mm(p.OffsetMm));
            added++;
        }

        var vertices = Vertices(editor);
        var moved = 0;
        foreach (var change in a.VertexOffsets ?? new List<SlabVertexOffsetArguments>())
        {
            if (change.VertexIndex < 0 || change.VertexIndex >= vertices.Count) throw new ToolException("INVALID_ARGUMENT", $"vertexIndex {change.VertexIndex} does not exist; the slab has {vertices.Count} vertices.");
            editor.ModifySubElement(vertices[change.VertexIndex], ToolUtil.Mm(change.OffsetMm));
            moved++;
        }
        vertices = Vertices(editor);
        return new
        {
            floorId = a.FloorId, pointsAdded = added, verticesChanged = moved,
            vertices = vertices.Select((v, i) => new
            {
                index = i,
                xMm = Math.Round(UnitCompat.FromInternalLengthToMillimeters(v.Position.X), 1),
                yMm = Math.Round(UnitCompat.FromInternalLengthToMillimeters(v.Position.Y), 1),
                zMm = Math.Round(UnitCompat.FromInternalLengthToMillimeters(v.Position.Z), 1)
            }).ToList()
        };
    }

    private static List<SlabShapeVertex> Vertices(SlabShapeEditor editor)
    {
        var list = new List<SlabShapeVertex>();
        foreach (SlabShapeVertex v in editor.SlabShapeVertices) list.Add(v);
        return list;
    }
}

public sealed class EditRoofSlopesTool : WriteToolBase<EditRoofSlopesArguments>
{
    public override string Id => McpProtocol.EditRoofSlopesToolId;
    public override string Description => McpProtocol.EditRoofSlopesDescription;
    protected override string Summary => "Roof slopes edited.";

    protected override object Apply(Document document, EditRoofSlopesArguments a)
    {
        var roof = document.GetElement(ToolUtil.Eid(a.RoofId)) as FootPrintRoof ?? throw new ToolException("NOT_FOUND", $"Roof {a.RoofId} is not a footprint roof.");
        var profiles = roof.GetProfiles();
        var edges = new List<List<ModelCurve>>();
        foreach (ModelCurveArray array in profiles)
        {
            var list = new List<ModelCurve>();
            foreach (ModelCurve curve in array) list.Add(curve);
            edges.Add(list);
        }

        var changed = 0;
        foreach (var edit in a.Edges ?? new List<RoofEdgeSlopeArguments>())
        {
            if (edit.ProfileIndex < 0 || edit.ProfileIndex >= edges.Count) throw new ToolException("INVALID_ARGUMENT", $"profileIndex {edit.ProfileIndex} does not exist; the roof has {edges.Count} profile(s).");
            var profile = edges[edit.ProfileIndex];
            IEnumerable<ModelCurve> targets;
            if (edit.EdgeIndex.HasValue)
            {
                if (edit.EdgeIndex.Value < 0 || edit.EdgeIndex.Value >= profile.Count) throw new ToolException("INVALID_ARGUMENT", $"edgeIndex {edit.EdgeIndex.Value} does not exist in profile {edit.ProfileIndex} ({profile.Count} edges).");
                targets = new[] { profile[edit.EdgeIndex.Value] };
            }
            else targets = profile;
            double? ratio = null;
            if (edit.SlopePercent.HasValue) ratio = edit.SlopePercent.Value / 100.0;
            else if (edit.SlopeDegrees.HasValue) ratio = Math.Tan(edit.SlopeDegrees.Value * Math.PI / 180.0);
            foreach (var curve in targets)
            {
                if (edit.DefinesSlope.HasValue) roof.set_DefinesSlope(curve, edit.DefinesSlope.Value);
                if (ratio.HasValue) { roof.set_DefinesSlope(curve, true); roof.set_SlopeAngle(curve, ratio.Value); }
                if (edit.OverhangMm.HasValue) roof.set_Overhang(curve, ToolUtil.Mm(edit.OverhangMm.Value));
                if (edit.ExtendIntoWall.HasValue) roof.set_ExtendIntoWall(curve, edit.ExtendIntoWall.Value);
                changed++;
            }
        }
        if (changed > 0) document.Regenerate();

        var listing = new List<object>();
        for (var p = 0; p < edges.Count; p++)
            for (var e = 0; e < edges[p].Count; e++)
            {
                var curve = edges[p][e];
                var defines = roof.get_DefinesSlope(curve);
                var ratio = defines ? roof.get_SlopeAngle(curve) : (double?)null;
                listing.Add(new
                {
                    profileIndex = p, edgeIndex = e, curveId = ToolUtil.L(curve.Id), lengthMm = Math.Round(UnitCompat.FromInternalLengthToMillimeters(curve.GeometryCurve.Length), 1),
                    definesSlope = defines,
                    slopePercent = ratio.HasValue ? Math.Round(ratio.Value * 100, 3) : (double?)null,
                    slopeDegrees = ratio.HasValue ? Math.Round(Math.Atan(ratio.Value) * 180 / Math.PI, 3) : (double?)null,
                    overhangMm = Math.Round(UnitCompat.FromInternalLengthToMillimeters(roof.get_Overhang(curve)), 1),
                    extendIntoWall = roof.get_ExtendIntoWall(curve)
                });
            }
        return new { roofId = a.RoofId, edgesChanged = changed, edges = listing, note = "Slope is read as rise over run; check one edge against the roof in Revit the first time." };
    }
}
