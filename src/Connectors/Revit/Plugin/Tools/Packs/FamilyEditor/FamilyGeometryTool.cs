using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Modularis.Revit.Mcp.Tools;

/// <summary>
/// family_geometry: manage_family_forms, merge_family_forms, paint_family_faces,
/// manage_reference_planes_and_dimensions, manage_family_annotations. Edits a family session only.
/// </summary>
public sealed class FamilyGeometryTool : IMcpRevitTool
{
    public string Id => McpProtocol.FamilyGeometryToolId;
    public string Description => McpProtocol.FamilyGeometryDescription;

    private static readonly string[] Operations =
    {
        "manage_family_forms", "merge_family_forms", "paint_family_faces",
        "manage_reference_planes_and_dimensions", "manage_family_annotations", "constrain_family_geometry", "manage_family_materials"
    };

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var args = FamilyToolSupport.Read<FamilyGeometryArguments>(request);
        var operation = (args.Operation ?? string.Empty).Trim().ToLowerInvariant();
        if (!Operations.Contains(operation)) return FamilyToolSupport.BadOperation(Id, args.Operation, Operations);
        var session = FamilyToolSupport.RequireSession(Id, args.FamilySessionId, out var failure);
        if (session == null) return failure!;
        var stale = FamilyEditSupport.CheckRevision(Id, session, args.ExpectedFamilyRevision);
        if (stale != null) return stale;

        var document = session.Document;
        var dryRun = FamilyEditSupport.IsDryRun(request);
        var results = new List<FamilyActionResult>();
        object? extra = null;

        using var transaction = new Transaction(document, "Modularis MCP - Family geometry");
        if (!dryRun && transaction.Start() != TransactionStatus.Started)
            return BridgeResponse.Failure(Id, "TRANSACTION_FAILED", "Could not start a transaction on the family document.");

        try
        {
            switch (operation)
            {
                case "manage_family_forms": ManageForms(document, args, dryRun, results); break;
                case "merge_family_forms": extra = Merge(document, args, dryRun, results); break;
                case "paint_family_faces": Paint(document, args, dryRun, results); break;
                case "constrain_family_geometry": extra = Constrain(document, args, dryRun, results); break;
                case "manage_family_materials": extra = Materials(application, document, args, dryRun, results); break;
                case "manage_reference_planes_and_dimensions": extra = Planes(document, args, dryRun, results); break;
                default: extra = Annotations(document, args, dryRun, results); break;
            }
        }
        catch (Exception exception)
        {
            results.Add(new FamilyActionResult(operation, null, "error", exception.Message));
        }

        var failed = results.Count(r => r.Status == "error");
        if (dryRun)
            return RevitInspectionTools.Success(Id, $"Previewed {results.Count} action(s): {failed} would fail.", new
            { familyName = session.FamilyName, familyRevision = session.FamilyRevision, dryRun = true, results = FamilyEditSupport.Summarize(results), details = extra });

        if (failed > 0 && !args.ContinueOnError)
        {
            transaction.RollBack();
            var response = BridgeResponse.Failure(Id, "FAMILY_EDIT_FAILED", "An action failed; the whole batch was rolled back.");
            response.Data = new { familyName = session.FamilyName, familyRevision = session.FamilyRevision, rolledBack = true, results = FamilyEditSupport.Summarize(results) };
            return response;
        }

        transaction.Commit();
        FamilySessionStore.Touch(session, Id);
        return RevitInspectionTools.Success(Id, $"{operation}: {results.Count - failed} of {results.Count} action(s) applied.", new
        { familyName = session.FamilyName, familyRevision = session.FamilyRevision, dryRun = false, results = FamilyEditSupport.Summarize(results), details = extra });
    }

    // ---- forms ----
    private static void ManageForms(Document document, FamilyGeometryArguments args, bool dryRun, List<FamilyActionResult> results)
    {
        foreach (var action in args.Forms ?? Array.Empty<FamilyFormAction>())
        {
            var verb = (action.Action ?? string.Empty).Trim().ToLowerInvariant();
            try
            {
                switch (verb)
                {
                    case "add": results.Add(AddForm(document, action, dryRun)); break;
                    case "edit": case "delete":
                    {
                        var element = action.FormId.HasValue ? document.GetElement(FamilyToolSupport.ElementIdFrom(action.FormId.Value)) : null;
                        if (element == null) { results.Add(new FamilyActionResult(verb, action.FormId?.ToString(), "error", "Form not found; pass formId from get_family_geometry.")); break; }
                        if (dryRun) { results.Add(new FamilyActionResult(verb, element.Id.ToString(), "would_apply", null)); break; }
                        if (verb == "delete") { document.Delete(element.Id); results.Add(new FamilyActionResult(verb, element.Id.ToString(), "applied", null)); break; }
                        results.Add(EditForm(document, element, action));
                        break;
                    }
                    default: results.Add(new FamilyActionResult(verb, null, "error", "Unknown action. Use add, edit or delete.")); break;
                }
            }
            catch (Exception exception) { results.Add(new FamilyActionResult(verb, action.FormId?.ToString(), "error", exception.Message)); }
            if (results.Count > 0 && results[^1].Status == "error" && !args.ContinueOnError) break;
        }
    }

    private static CurveArray Loop(XYZ origin, XYZ u, XYZ v, double widthFt, double heightFt, double radiusFt, bool circle, bool splitCircle)
    {
        var loop = new CurveArray();
        if (circle)
        {
            if (splitCircle)
            {
                loop.Append(Arc.Create(origin, radiusFt, 0, Math.PI, u, v));
                loop.Append(Arc.Create(origin, radiusFt, Math.PI, 2 * Math.PI, u, v));
            }
            else loop.Append(Arc.Create(origin, radiusFt, 0, 2 * Math.PI, u, v));
            return loop;
        }
        var hw = widthFt / 2; var hh = heightFt / 2;
        var p0 = origin - u.Multiply(hw) - v.Multiply(hh); var p1 = origin + u.Multiply(hw) - v.Multiply(hh);
        var p2 = origin + u.Multiply(hw) + v.Multiply(hh); var p3 = origin - u.Multiply(hw) + v.Multiply(hh);
        loop.Append(Line.CreateBound(p0, p1)); loop.Append(Line.CreateBound(p1, p2)); loop.Append(Line.CreateBound(p2, p3)); loop.Append(Line.CreateBound(p3, p0));
        return loop;
    }

    private static string? ValidateProfile(FamilyFormAction action, bool top)
    {
        var circle = string.Equals(action.Profile, "circle", StringComparison.OrdinalIgnoreCase);
        var radius = top ? action.TopRadiusMm ?? action.RadiusMm : action.RadiusMm;
        var width = top ? action.TopWidthMm ?? action.WidthMm : action.WidthMm;
        var height = top ? action.TopHeightMm ?? action.HeightMm : action.HeightMm;
        if (circle ? !(radius > 0) : !(width > 0 && height > 0))
            return circle ? "radiusMm is required for a circle profile." : "widthMm and heightMm are required for a rectangle profile.";
        return null;
    }

    private static FamilyActionResult AddForm(Document document, FamilyFormAction action, bool dryRun)
    {
        var kind = (action.Kind ?? "extrusion").Trim().ToLowerInvariant();
        if (kind is not ("extrusion" or "blend" or "revolve" or "sweep" or "swept_blend"))
            return new FamilyActionResult("add", null, "error", "kind must be extrusion, blend, revolve, sweep or swept_blend.");
        var circle = string.Equals(action.Profile, "circle", StringComparison.OrdinalIgnoreCase);
        if (kind == "revolve" && circle) return new FamilyActionResult("add", null, "error", "revolve uses a rectangle profile (widthMm, heightMm, axisGapMm).");
        var problem = ValidateProfile(action, false) ?? (kind is "blend" or "swept_blend" ? ValidateProfile(action, true) : null);
        if (problem != null) return new FamilyActionResult("add", null, "error", problem);
        if (kind is "extrusion" or "blend" or "swept_blend" && !(action.DepthMm > 0))
            return new FamilyActionResult("add", null, "error", "depthMm must be positive.");
        if (kind == "sweep" && (action.PathMm == null || action.PathMm.Length < 2 || action.PathMm.Any(p => p == null || p.Length < 2)))
            return new FamilyActionResult("add", null, "error", "pathMm needs at least two [x, y] points (the path is drawn in the XY plane at zMm).");
        if (dryRun) return new FamilyActionResult("add", null, "would_apply", null);

        const double mm = FamilyToolSupport.FeetToMm;
        var solid = action.IsSolid ?? true;
        var origin = new XYZ((action.XMm ?? 0) / mm, (action.YMm ?? 0) / mm, (action.ZMm ?? 0) / mm);
        var plane = (action.Plane ?? "xy").Trim().ToLowerInvariant();
        XYZ normal, u, v;
        switch (plane)
        {
            case "xz": normal = XYZ.BasisY.Negate(); u = XYZ.BasisX; v = XYZ.BasisZ; break;
            case "yz": normal = XYZ.BasisX; u = XYZ.BasisY; v = XYZ.BasisZ; break;
            default: normal = XYZ.BasisZ; u = XYZ.BasisX; v = XYZ.BasisY; break;
        }
        var w = (action.WidthMm ?? 0) / mm; var h = (action.HeightMm ?? 0) / mm; var r = (action.RadiusMm ?? 0) / mm;
        var depth = (action.DepthMm ?? 0) / mm;
        Element form;

        switch (kind)
        {
            case "extrusion":
            {
                var sketchPlane = SketchPlane.Create(document, Plane.CreateByNormalAndOrigin(normal, origin));
                var profile = new CurveArrArray(); profile.Append(Loop(origin, u, v, w, h, r, circle, false));
                form = document.FamilyCreate.NewExtrusion(solid, profile, sketchPlane, depth);
                break;
            }
            case "blend":
            {
                var sketchPlane = SketchPlane.Create(document, Plane.CreateByNormalAndOrigin(normal, origin));
                var bottom = Loop(origin, u, v, w, h, r, circle, true);
                var top = Loop(origin, u, v, (action.TopWidthMm ?? action.WidthMm ?? 0) / mm, (action.TopHeightMm ?? action.HeightMm ?? 0) / mm, (action.TopRadiusMm ?? action.RadiusMm ?? 0) / mm, circle, true);
                var blend = document.FamilyCreate.NewBlend(solid, top, bottom, sketchPlane);
                blend.TopOffset = depth; blend.BottomOffset = 0;
                form = blend;
                break;
            }
            case "revolve":
            {
                var sketchPlane = SketchPlane.Create(document, Plane.CreateByNormalAndOrigin(normal, origin));
                var gap = (action.AxisGapMm ?? 0) / mm;
                var axisPoint = origin - u.Multiply(w / 2 + gap);
                var axis = Line.CreateBound(axisPoint - v.Multiply(Math.Max(h, 1.0)), axisPoint + v.Multiply(Math.Max(h, 1.0)));
                var profile = new CurveArrArray(); profile.Append(Loop(origin, u, v, w, h, 0, false, false));
                var start = (action.StartAngleDeg ?? 0) * Math.PI / 180; var end = (action.EndAngleDeg ?? 360) * Math.PI / 180;
                form = document.FamilyCreate.NewRevolution(solid, profile, sketchPlane, axis, start, end);
                break;
            }
            case "sweep":
            {
                var pathPlane = SketchPlane.Create(document, Plane.CreateByNormalAndOrigin(XYZ.BasisZ, new XYZ(0, 0, origin.Z)));
                var path = new CurveArray();
                for (var i = 0; i < action.PathMm!.Length - 1; i++)
                    path.Append(Line.CreateBound(new XYZ(action.PathMm[i][0] / mm, action.PathMm[i][1] / mm, origin.Z), new XYZ(action.PathMm[i + 1][0] / mm, action.PathMm[i + 1][1] / mm, origin.Z)));
                var profileArr = new CurveArrArray(); profileArr.Append(Loop(XYZ.Zero, XYZ.BasisX, XYZ.BasisY, w, h, r, circle, true));
                var sweepProfile = document.Application.Create.NewCurveLoopsProfile(profileArr);
                form = document.FamilyCreate.NewSweep(solid, path, pathPlane, sweepProfile, 0, ProfilePlaneLocation.Start);
                break;
            }
            default: // swept_blend
            {
                var pathPlane = SketchPlane.Create(document, Plane.CreateByNormalAndOrigin(XYZ.BasisZ, new XYZ(0, 0, origin.Z)));
                var pathCurve = Line.CreateBound(new XYZ(origin.X, origin.Y, origin.Z), new XYZ(origin.X + depth, origin.Y, origin.Z));
                var bottomArr = new CurveArrArray(); bottomArr.Append(Loop(XYZ.Zero, XYZ.BasisX, XYZ.BasisY, w, h, r, circle, true));
                var topArr = new CurveArrArray(); topArr.Append(Loop(XYZ.Zero, XYZ.BasisX, XYZ.BasisY, (action.TopWidthMm ?? action.WidthMm ?? 0) / mm, (action.TopHeightMm ?? action.HeightMm ?? 0) / mm, (action.TopRadiusMm ?? action.RadiusMm ?? 0) / mm, circle, true));
                form = document.FamilyCreate.NewSweptBlend(solid, pathCurve, pathPlane, document.Application.Create.NewCurveLoopsProfile(bottomArr), document.Application.Create.NewCurveLoopsProfile(topArr));
                break;
            }
        }
        var note = ApplyMaterial(document, form, action.Material);
        return new FamilyActionResult("add", form.Id.ToString(), note == null ? "applied" : "error", note);
    }

    private static FamilyActionResult EditForm(Document document, Element element, FamilyFormAction action)
    {
        var verb = "edit"; var id = element.Id.ToString();
        if (action.DxMm.HasValue || action.DyMm.HasValue || action.DzMm.HasValue)
            ElementTransformUtils.MoveElement(document, element.Id, new XYZ((action.DxMm ?? 0) / FamilyToolSupport.FeetToMm, (action.DyMm ?? 0) / FamilyToolSupport.FeetToMm, (action.DzMm ?? 0) / FamilyToolSupport.FeetToMm));
        if (element is Extrusion extrusion)
        {
            if (action.DepthMm.HasValue && action.DepthMm > 0) { extrusion.StartOffset = 0; extrusion.EndOffset = action.DepthMm.Value / FamilyToolSupport.FeetToMm; }
        }
        else if (action.DepthMm.HasValue) return new FamilyActionResult(verb, id, "error", "depthMm applies to extrusions only.");
        var note = ApplyMaterial(document, element, action.Material);
        return new FamilyActionResult(verb, id, note == null ? "applied" : "error", note);
    }

    private static string? ApplyMaterial(Document document, Element element, string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        var material = FindMaterial(document, name);
        if (material == null) return $"No material named '{name}' in the family; add it with manage_family_materials (create or import) first.";
        var parameter = element.get_Parameter(BuiltInParameter.MATERIAL_ID_PARAM);
        if (parameter == null || parameter.IsReadOnly) return "This form has no settable material; it may be bound to a material parameter.";
        parameter.Set(material.Id);
        return null;
    }

    private static Material? FindMaterial(Document document, string? name) =>
        string.IsNullOrWhiteSpace(name) ? null : FamilyToolSupport.Collect<Material>(document).FirstOrDefault(m => string.Equals(m.Name, name.Trim(), StringComparison.Ordinal));

    // ---- combine / separate ----
    private static object? Merge(Document document, FamilyGeometryArguments args, bool dryRun, List<FamilyActionResult> results)
    {
        var mode = (args.Mode ?? "combine").Trim().ToLowerInvariant();
        var preservePaint = args.PreservePaint ?? true;
        var ids = (args.FormIds ?? Array.Empty<long>()).Distinct().ToList();
        if (mode == "separate")
        {
            if (ids.Count != 1) { results.Add(new FamilyActionResult("separate", null, "error", "Pass exactly one combination id in formIds.")); return null; }
            if (document.GetElement(FamilyToolSupport.ElementIdFrom(ids[0])) is not GeomCombination combination)
            { results.Add(new FamilyActionResult("separate", ids[0].ToString(), "error", "The id is not a geometry combination.")); return null; }
            if (dryRun) { results.Add(new FamilyActionResult("separate", ids[0].ToString(), "would_apply", null)); return null; }
            var separated = new CombinableElementArray();
            foreach (var member in combination.AllMembers)
                if (member is CombinableElement memberElement) separated.Append(memberElement);
            document.SeparateElements(separated);
            results.Add(new FamilyActionResult("separate", ids[0].ToString(), "applied", null));
            return null;
        }
        if (mode != "combine") { results.Add(new FamilyActionResult(mode, null, "error", "mode must be combine or separate.")); return null; }
        if (ids.Count < 2) { results.Add(new FamilyActionResult("combine", null, "error", "formIds needs at least two forms.")); return null; }

        var members = new List<CombinableElement>();
        foreach (var id in ids)
        {
            if (document.GetElement(FamilyToolSupport.ElementIdFrom(id)) is not CombinableElement member)
            { results.Add(new FamilyActionResult("combine", id.ToString(), "error", "Form not found or cannot be combined.")); return null; }
            members.Add(member);
        }
        if (dryRun) { results.Add(new FamilyActionResult("combine", string.Join(",", ids), "would_apply", null)); return null; }

        var captured = new List<Modularis.Revit.Mcp.Core.Geometry.SurfaceTriangle>();
        var paintedFacesBefore = 0;
        if (preservePaint)
            foreach (var member in members) { captured.AddRange(FamilyPaintTransfer.Capture(document, member, out var n)); paintedFacesBefore += n; }
        var areaBefore = FamilyPaintTransfer.AreaByMaterial(captured);

        var set = new CombinableElementArray();
        foreach (var member in members) set.Append(member);
        var result = document.CombineElements(set);
        results.Add(new FamilyActionResult("combine", result.Id.ToString(), "applied", null));
        if (!preservePaint || captured.Count == 0)
            return new { combinationId = FamilyToolSupport.IdOf(result.Id), paintPreserved = false, paintedFacesBefore };

        var hosts = new List<Element> { result };
        hosts.AddRange(members.Where(m => m.IsValidObject));
        var report = FamilyPaintTransfer.Restore(document, hosts, captured);
        string Name(long id) => FamilyToolSupport.MaterialName(document, FamilyToolSupport.ElementIdFrom(id)) ?? id.ToString(CultureInfo.InvariantCulture);
        return new
        {
            combinationId = FamilyToolSupport.IdOf(result.Id),
            paintPreserved = report.Painted > 0,
            paintedFacesBefore,
            paintHostId = report.HostId,
            facesChecked = report.FacesChecked,
            facesPainted = report.Painted,
            facesUnmatched = report.Unmatched,
            facesMixed = report.Mixed,
            facesFailed = report.Failed,
            paintedAreaBeforeM2 = areaBefore.ToDictionary(p => Name(p.Key), p => Math.Round(p.Value * FamilyToolSupport.SqFeetToSqM, 4)),
            paintedAreaAfterM2 = report.PaintedAreaAfter.ToDictionary(p => Name(p.Key), p => Math.Round(p.Value * FamilyToolSupport.SqFeetToSqM, 4)),
            note = report.Painted == 0 ? "Paint could not be restored automatically; check the surface materials." : null
        };
    }

    // ---- paint ----
    private static void Paint(Document document, FamilyGeometryArguments args, bool dryRun, List<FamilyActionResult> results)
    {
        if (!args.FormId.HasValue || document.GetElement(FamilyToolSupport.ElementIdFrom(args.FormId.Value)) == null)
        { results.Add(new FamilyActionResult("paint", args.FormId?.ToString(), "error", "formId not found.")); return; }
        var element = document.GetElement(FamilyToolSupport.ElementIdFrom(args.FormId.Value));
        var remove = string.IsNullOrWhiteSpace(args.Material);
        var material = remove ? null : FindMaterial(document, args.Material);
        if (!remove && material == null) { results.Add(new FamilyActionResult("paint", args.FormId.ToString(), "error", $"No material named '{args.Material}' in the family.")); return; }
        var faces = FamilyGeometryHelper.Faces(element);
        var indexes = args.FaceIndexes is { Length: > 0 } ? args.FaceIndexes : Enumerable.Range(0, faces.Count).ToArray();
        foreach (var index in indexes)
        {
            if (index < 0 || index >= faces.Count) { results.Add(new FamilyActionResult("paint", index.ToString(), "error", $"Face index out of range (0..{faces.Count - 1}).")); continue; }
            if (dryRun) { results.Add(new FamilyActionResult(remove ? "remove_paint" : "paint", index.ToString(), "would_apply", null)); continue; }
            try
            {
                if (remove) document.RemovePaint(element.Id, faces[index]); else document.Paint(element.Id, faces[index], material!.Id);
                results.Add(new FamilyActionResult(remove ? "remove_paint" : "paint", index.ToString(), "applied", null));
            }
            catch (Exception exception) { results.Add(new FamilyActionResult("paint", index.ToString(), "error", exception.Message)); }
        }
    }

    // ---- reference planes ----
    private static object? Planes(Document document, FamilyGeometryArguments args, bool dryRun, List<FamilyActionResult> results)
    {
        foreach (var action in args.Planes ?? Array.Empty<FamilyPlaneAction>())
        {
            var verb = (action.Action ?? string.Empty).Trim().ToLowerInvariant();
            try
            {
                if (verb == "add")
                {
                    if (string.IsNullOrWhiteSpace(action.Name) || !action.OffsetMm.HasValue) { results.Add(new FamilyActionResult(verb, action.Name, "error", "name and offsetMm are required.")); continue; }
                    if (dryRun) { results.Add(new FamilyActionResult(verb, action.Name, "would_apply", null)); continue; }
                    var offset = action.OffsetMm.Value / FamilyToolSupport.FeetToMm;
                    var axis = (action.Axis ?? "x").Trim().ToLowerInvariant();
                    XYZ bubble, free, cut;
                    switch (axis)
                    {
                        case "y": bubble = new XYZ(-1, offset, 0); free = new XYZ(1, offset, 0); cut = XYZ.BasisZ; break;
                        case "z": bubble = new XYZ(-1, 0, offset); free = new XYZ(1, 0, offset); cut = XYZ.BasisY; break;
                        default: bubble = new XYZ(offset, -1, 0); free = new XYZ(offset, 1, 0); cut = XYZ.BasisZ; break;
                    }
                    var view = axis == "z" ? ViewFor(document, "z") : ViewFor(document, "x");
                    if (view == null) { results.Add(new FamilyActionResult(verb, action.Name, "error", axis == "z" ? "No elevation or section view in the family to host a horizontal reference plane." : "No plan view in the family to host the reference plane.")); continue; }
                    var plane = document.FamilyCreate.NewReferencePlane(bubble, free, cut, view);
                    plane.Name = action.Name!.Trim();
                    results.Add(new FamilyActionResult(verb, action.Name, "applied", null));
                }
                else if (verb == "delete")
                {
                    var plane = FamilyToolSupport.Collect<ReferencePlane>(document).FirstOrDefault(p => string.Equals(p.Name, action.Name?.Trim(), StringComparison.Ordinal));
                    if (plane == null) { results.Add(new FamilyActionResult(verb, action.Name, "error", "Reference plane not found.")); continue; }
                    if (!dryRun) document.Delete(plane.Id);
                    results.Add(new FamilyActionResult(verb, action.Name, dryRun ? "would_apply" : "applied", null));
                }
                else results.Add(new FamilyActionResult(verb, action.Name, "error", "Unknown action. Use add or delete (list is in details)."));
            }
            catch (Exception exception) { results.Add(new FamilyActionResult(verb, action.Name, "error", exception.Message)); }
        }
        return new
        {
            referencePlanes = FamilyToolSupport.Collect<ReferencePlane>(document).Take(200).Select(p => new { id = FamilyToolSupport.IdOf(p.Id), name = p.Name }).ToArray(),
            dimensions = FamilyToolSupport.Collect<Dimension>(document).Take(200).Select(d => new { id = FamilyToolSupport.IdOf(d.Id), value = d.Value.HasValue ? Math.Round(d.Value.Value * FamilyToolSupport.FeetToMm, 2) : (double?)null }).ToArray()
        };
    }

    // ---- annotations ----
    private static object? Annotations(Document document, FamilyGeometryArguments args, bool dryRun, List<FamilyActionResult> results)
    {
        foreach (var action in args.Annotations ?? Array.Empty<FamilyAnnotationAction>())
        {
            var verb = (action.Action ?? string.Empty).Trim().ToLowerInvariant();
            try
            {
                switch (verb)
                {
                    case "add_text":
                    {
                        var type = FamilyToolSupport.Collect<TextNoteType>(document).FirstOrDefault();
                        var view = FamilyToolSupport.Collect<View>(document).FirstOrDefault(v => !v.IsTemplate && v is ViewPlan);
                        if (type == null || view == null || string.IsNullOrEmpty(action.Text)) { results.Add(new FamilyActionResult(verb, null, "error", "text, a text type and a plan view are required.")); break; }
                        if (dryRun) { results.Add(new FamilyActionResult(verb, null, "would_apply", null)); break; }
                        var note = TextNote.Create(document, view.Id, new XYZ((action.XMm ?? 0) / FamilyToolSupport.FeetToMm, (action.YMm ?? 0) / FamilyToolSupport.FeetToMm, 0), action.Text!, type.Id);
                        results.Add(new FamilyActionResult(verb, note.Id.ToString(), "applied", null));
                        break;
                    }
                    case "add_detail_line":
                    {
                        var view = FamilyToolSupport.Collect<View>(document).FirstOrDefault(v => !v.IsTemplate && v is ViewPlan);
                        if (view == null || !action.X2Mm.HasValue || !action.Y2Mm.HasValue) { results.Add(new FamilyActionResult(verb, null, "error", "A plan view and x2Mm/y2Mm are required.")); break; }
                        if (dryRun) { results.Add(new FamilyActionResult(verb, null, "would_apply", null)); break; }
                        var a = new XYZ((action.XMm ?? 0) / FamilyToolSupport.FeetToMm, (action.YMm ?? 0) / FamilyToolSupport.FeetToMm, 0);
                        var b = new XYZ(action.X2Mm.Value / FamilyToolSupport.FeetToMm, action.Y2Mm.Value / FamilyToolSupport.FeetToMm, 0);
                        var line = document.FamilyCreate.NewDetailCurve(view, Line.CreateBound(a, b));
                        results.Add(new FamilyActionResult(verb, line.Id.ToString(), "applied", null));
                        break;
                    }
                    case "delete":
                    {
                        if (!action.ElementId.HasValue || document.GetElement(FamilyToolSupport.ElementIdFrom(action.ElementId.Value)) == null) { results.Add(new FamilyActionResult(verb, action.ElementId?.ToString(), "error", "Annotation not found.")); break; }
                        if (!dryRun) document.Delete(FamilyToolSupport.ElementIdFrom(action.ElementId.Value));
                        results.Add(new FamilyActionResult(verb, action.ElementId.ToString(), dryRun ? "would_apply" : "applied", null));
                        break;
                    }
                    case "list": break;
                    default: results.Add(new FamilyActionResult(verb, null, "error", "Unknown action. Use list, add_text, add_detail_line or delete.")); break;
                }
            }
            catch (Exception exception) { results.Add(new FamilyActionResult(verb, null, "error", exception.Message)); }
        }
        return new
        {
            textNotes = FamilyToolSupport.Collect<TextNote>(document).Take(200).Select(t => new { id = FamilyToolSupport.IdOf(t.Id), text = t.Text }).ToArray(),
            detailLines = FamilyToolSupport.Collect<DetailCurve>(document).Take(200).Select(c => new { id = FamilyToolSupport.IdOf(c.Id) }).ToArray()
        };
    }

    // ---- constraints: dimensions, alignments, parameter binding ----
    private static View? ViewFor(Document document, string axis)
    {
        var views = FamilyToolSupport.Collect<View>(document).Where(v => !v.IsTemplate).ToList();
        if (axis == "z") return views.FirstOrDefault(v => v.ViewType == ViewType.Elevation) ?? views.FirstOrDefault(v => v.ViewType == ViewType.Section);
        return views.FirstOrDefault(v => v is ViewPlan);
    }

    private static string AxisOf(ReferencePlane plane)
    {
        var n = plane.GetPlane().Normal;
        var ax = Math.Abs(n.X); var ay = Math.Abs(n.Y); var az = Math.Abs(n.Z);
        return ax >= ay && ax >= az ? "x" : ay >= az ? "y" : "z";
    }

    private static double PositionOf(ReferencePlane plane, string axis)
    {
        var o = plane.GetPlane().Origin;
        return axis == "x" ? o.X : axis == "y" ? o.Y : o.Z;
    }

    private static ReferencePlane? PlaneNamed(Document document, string? name) =>
        string.IsNullOrWhiteSpace(name) ? null : FamilyToolSupport.Collect<ReferencePlane>(document).FirstOrDefault(p => string.Equals(p.Name, name.Trim(), StringComparison.Ordinal));

    private static FamilyParameter? EnsureParameter(Document document, FamilyConstraintAction action, out string? error)
    {
        error = null;
        var manager = document.FamilyManager;
        var existing = FamilyEditSupport.FindParameter(manager, action.Parameter);
        if (existing != null) return existing;
        if (string.IsNullOrWhiteSpace(action.Parameter)) { error = "parameter is required."; return null; }
        var type = FamilyEditSupport.ParseDataType(action.DataType ?? "length");
        if (type == null) { error = "dataType is not recognized."; return null; }
        return manager.AddParameter(action.Parameter!.Trim(), GroupTypeId.Constraints, type, action.IsInstance);
    }

    private static object? Constrain(Document document, FamilyGeometryArguments args, bool dryRun, List<FamilyActionResult> results)
    {
        foreach (var action in args.Constraints ?? Array.Empty<FamilyConstraintAction>())
        {
            var verb = (action.Action ?? string.Empty).Trim().ToLowerInvariant();
            try
            {
                switch (verb)
                {
                    case "add_dimension":
                    {
                        var a = PlaneNamed(document, action.PlaneA); var b = PlaneNamed(document, action.PlaneB);
                        if (a == null || b == null) { results.Add(new FamilyActionResult(verb, action.Parameter, "error", "planeA and planeB must name existing reference planes.")); break; }
                        var axis = AxisOf(a);
                        if (axis != AxisOf(b)) { results.Add(new FamilyActionResult(verb, action.Parameter, "error", "The planes are not parallel.")); break; }
                        var pa = PositionOf(a, axis); var pb = PositionOf(b, axis);
                        if (Math.Abs(pa - pb) < 1e-6) { results.Add(new FamilyActionResult(verb, action.Parameter, "error", "The planes are at the same position.")); break; }
                        var view = ViewFor(document, axis);
                        if (view == null) { results.Add(new FamilyActionResult(verb, action.Parameter, "error", "No suitable view in the family.")); break; }
                        if (dryRun) { results.Add(new FamilyActionResult(verb, action.Parameter, "would_apply", null)); break; }
                        string? parameterError = null;
                        var parameter = string.IsNullOrWhiteSpace(action.Parameter) ? null : EnsureParameter(document, action, out parameterError);
                        if (parameter == null && !string.IsNullOrWhiteSpace(action.Parameter)) { results.Add(new FamilyActionResult(verb, action.Parameter, "error", parameterError)); break; }
                        var line = axis == "x" ? Line.CreateBound(new XYZ(pa, 0, 0), new XYZ(pb, 0, 0)) : axis == "y" ? Line.CreateBound(new XYZ(0, pa, 0), new XYZ(0, pb, 0)) : Line.CreateBound(new XYZ(0, 0, pa), new XYZ(0, 0, pb));
                        var references = new ReferenceArray(); references.Append(a.GetReference()); references.Append(b.GetReference());
                        var dimension = document.FamilyCreate.NewLinearDimension(view, line, references);
                        if (parameter != null) dimension.FamilyLabel = parameter;
                        results.Add(new FamilyActionResult(verb, dimension.Id.ToString(), "applied", parameter == null ? "Dimension created without a label." : null));
                        break;
                    }
                    case "align":
                    {
                        var plane = PlaneNamed(document, action.Plane);
                        var form = action.FormId.HasValue ? document.GetElement(FamilyToolSupport.ElementIdFrom(action.FormId.Value)) : null;
                        if (plane == null || form == null || !action.FaceIndex.HasValue) { results.Add(new FamilyActionResult(verb, action.Plane, "error", "plane, formId and faceIndex are required.")); break; }
                        var faces = FamilyGeometryHelper.Faces(form);
                        if (action.FaceIndex < 0 || action.FaceIndex >= faces.Count) { results.Add(new FamilyActionResult(verb, action.Plane, "error", $"faceIndex out of range (0..{faces.Count - 1}).")); break; }
                        var view = ViewFor(document, AxisOf(plane));
                        if (view == null) { results.Add(new FamilyActionResult(verb, action.Plane, "error", "No suitable view in the family.")); break; }
                        if (dryRun) { results.Add(new FamilyActionResult(verb, action.Plane, "would_apply", "The face must already lie on the plane; Revit does not move it.")); break; }
                        var alignment = document.FamilyCreate.NewAlignment(view, plane.GetReference(), faces[action.FaceIndex.Value].Reference);
                        results.Add(new FamilyActionResult(verb, alignment.Id.ToString(), "applied", "Locked alignment created."));
                        break;
                    }
                    case "bind_parameter":
                    {
                        var form = action.FormId.HasValue ? document.GetElement(FamilyToolSupport.ElementIdFrom(action.FormId.Value)) : null;
                        if (form == null || string.IsNullOrWhiteSpace(action.Property)) { results.Add(new FamilyActionResult(verb, action.Parameter, "error", "formId and property are required (depth, start_offset, top_offset, bottom_offset, material, visible, or an element parameter name).")); break; }
                        Parameter? target = (action.Property!.Trim().ToLowerInvariant()) switch
                        {
                            "depth" or "end_offset" => form.get_Parameter(BuiltInParameter.EXTRUSION_END_PARAM),
                            "start_offset" => form.get_Parameter(BuiltInParameter.EXTRUSION_START_PARAM),
                            "top_offset" => form.LookupParameter("Second End"),
                            "bottom_offset" => form.LookupParameter("First End"),
                            "material" => form.get_Parameter(BuiltInParameter.MATERIAL_ID_PARAM),
                            "visible" => form.get_Parameter(BuiltInParameter.IS_VISIBLE_PARAM),
                            _ => form.LookupParameter(action.Property.Trim())
                        };
                        if (target == null) { results.Add(new FamilyActionResult(verb, action.Property, "error", "This form has no such parameter.")); break; }
                        var manager = document.FamilyManager;
                        if (!manager.CanElementParameterBeAssociated(target)) { results.Add(new FamilyActionResult(verb, action.Property, "error", "This element parameter cannot be bound to a family parameter.")); break; }
                        if (dryRun) { results.Add(new FamilyActionResult(verb, action.Property, "would_apply", null)); break; }
                        var family = EnsureParameter(document, action, out var bindError);
                        if (family == null) { results.Add(new FamilyActionResult(verb, action.Property, "error", bindError)); break; }
                        manager.AssociateElementParameterToFamilyParameter(target, family);
                        results.Add(new FamilyActionResult(verb, action.Property, "applied", $"Bound to '{family.Definition.Name}'."));
                        break;
                    }
                    default: results.Add(new FamilyActionResult(verb, null, "error", "Unknown action. Use add_dimension, align or bind_parameter.")); break;
                }
            }
            catch (Exception exception) { results.Add(new FamilyActionResult(verb, action.Parameter ?? action.Plane, "error", exception.Message)); }
            if (results.Count > 0 && results[^1].Status == "error" && !args.ContinueOnError) break;
        }
        return null;
    }

    // ---- materials ----
    private static object MaterialList(Document document) =>
        FamilyToolSupport.Collect<Material>(document).OrderBy(m => m.Name, StringComparer.OrdinalIgnoreCase).Take(300).Select(m => new
        {
            id = FamilyToolSupport.IdOf(m.Id),
            name = m.Name,
            materialClass = m.MaterialClass,
            category = m.MaterialCategory,
            color = m.Color != null && m.Color.IsValid ? $"#{m.Color.Red:X2}{m.Color.Green:X2}{m.Color.Blue:X2}" : null,
            transparencyPercent = m.Transparency
        }).ToArray();

    private static bool TryParseColor(string? text, out Color color)
    {
        color = new Color(128, 128, 128);
        if (!Modularis.Revit.Mcp.Core.Families.ColorCode.TryParse(text, out var red, out var green, out var blue)) return false;
        color = new Color(red, green, blue);
        return true;
    }

    private static object Materials(UIApplication application, Document document, FamilyGeometryArguments args, bool dryRun, List<FamilyActionResult> results)
    {
        foreach (var action in args.Materials ?? Array.Empty<FamilyMaterialAction>())
        {
            var verb = (action.Action ?? string.Empty).Trim().ToLowerInvariant();
            var name = action.Name?.Trim();
            try
            {
                var existing = FindMaterial(document, name);
                switch (verb)
                {
                    case "list": break;
                    case "create":
                    {
                        if (string.IsNullOrWhiteSpace(name)) { results.Add(new FamilyActionResult(verb, name, "error", "name is required.")); break; }
                        if (existing != null) { results.Add(new FamilyActionResult(verb, name, "error", "A material with this name already exists.")); break; }
                        Color color = new Color(128, 128, 128);
                        if (!string.IsNullOrWhiteSpace(action.Color) && !TryParseColor(action.Color, out color)) { results.Add(new FamilyActionResult(verb, name, "error", "color must be #RRGGBB.")); break; }
                        if (action.TransparencyPercent is < 0 or > 100) { results.Add(new FamilyActionResult(verb, name, "error", "transparencyPercent must be 0 to 100.")); break; }
                        if (dryRun) { results.Add(new FamilyActionResult(verb, name, "would_apply", null)); break; }
                        var material = (Material)document.GetElement(Material.Create(document, name!));
                        material.Color = color;
                        if (action.TransparencyPercent.HasValue) material.Transparency = action.TransparencyPercent.Value;
                        if (!string.IsNullOrWhiteSpace(action.Category)) material.MaterialCategory = action.Category!.Trim();
                        results.Add(new FamilyActionResult(verb, material.Id.ToString(), "applied", "Created with shading color and transparency only; it has no appearance asset (texture) until one is assigned in Revit."));
                        break;
                    }
                    case "import":
                    {
                        if (string.IsNullOrWhiteSpace(name)) { results.Add(new FamilyActionResult(verb, name, "error", "name is required.")); break; }
                        if (existing != null) { results.Add(new FamilyActionResult(verb, name, "skipped", "The family already has a material with this name.")); break; }
                        Document? source = null;
                        if (!string.IsNullOrWhiteSpace(action.SourceSessionId))
                            source = FamilySessionStore.Find(action.SourceSessionId)?.Document;
                        else
                        {
                            var active = application.ActiveUIDocument?.Document;
                            if (active != null && !active.IsFamilyDocument) source = active;
                        }
                        if (source == null) { results.Add(new FamilyActionResult(verb, name, "error", "No source: pass sourceSessionId, or open a project as the active document.")); break; }
                        var sourceMaterial = FamilyToolSupport.Collect<Material>(source).FirstOrDefault(m => string.Equals(m.Name, name, StringComparison.Ordinal));
                        if (sourceMaterial == null) { results.Add(new FamilyActionResult(verb, name, "error", "The source has no material with this name.")); break; }
                        if (dryRun) { results.Add(new FamilyActionResult(verb, name, "would_apply", null)); break; }
                        var copied = ElementTransformUtils.CopyElements(source, new List<ElementId> { sourceMaterial.Id }, document, null, new CopyPasteOptions());
                        results.Add(new FamilyActionResult(verb, name, copied.Count > 0 ? "applied" : "error", copied.Count > 0 ? "Copied with its appearance and physical assets." : "Revit copied nothing."));
                        break;
                    }
                    case "rename":
                        if (existing == null) { results.Add(new FamilyActionResult(verb, name, "error", "Material not found.")); break; }
                        if (string.IsNullOrWhiteSpace(action.NewName)) { results.Add(new FamilyActionResult(verb, name, "error", "newName is required.")); break; }
                        if (FindMaterial(document, action.NewName) != null) { results.Add(new FamilyActionResult(verb, name, "error", "newName already exists.")); break; }
                        if (!dryRun) existing.Name = action.NewName!.Trim();
                        results.Add(new FamilyActionResult(verb, name, dryRun ? "would_apply" : "applied", null));
                        break;
                    case "delete":
                        if (existing == null) { results.Add(new FamilyActionResult(verb, name, "error", "Material not found.")); break; }
                        if (!dryRun) document.Delete(existing.Id);
                        results.Add(new FamilyActionResult(verb, name, dryRun ? "would_apply" : "applied", "Forms or parameters that used it fall back to the default material."));
                        break;
                    default: results.Add(new FamilyActionResult(verb, name, "error", "Unknown action. Use list, create, import, rename or delete.")); break;
                }
            }
            catch (Exception exception) { results.Add(new FamilyActionResult(verb, name, "error", exception.Message)); }
            if (results.Count > 0 && results[^1].Status == "error" && !args.ContinueOnError) break;
        }
        return new { materials = MaterialList(document) };
    }






}
