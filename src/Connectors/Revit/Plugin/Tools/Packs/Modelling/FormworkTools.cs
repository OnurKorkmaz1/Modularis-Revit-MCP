using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

internal static class FormworkSupport
{
    public sealed class FaceInfo
    {
        public Element Source = null!;
        public int Index;
        public PlanarFace Face = null!;
        public double AreaM2;
    }

    private const double SqFtToM2 = 0.09290304;

    public static List<Solid> Solids(Element element)
    {
        var result = new List<Solid>();
        var geometry = element.get_Geometry(new Options { DetailLevel = ViewDetailLevel.Fine, ComputeReferences = false });
        if (geometry != null) Collect(geometry, result);
        return result;
    }

    private static void Collect(GeometryElement geometry, List<Solid> into)
    {
        foreach (var item in geometry)
        {
            if (item is Solid solid && solid.Volume > 1e-9 && solid.Faces.Size > 0) into.Add(solid);
            else if (item is GeometryInstance instance) Collect(instance.GetInstanceGeometry(), into);
        }
    }

    public static List<FaceInfo> Find(Document document, IList<Element> sources, double minAreaM2, bool skipTop, bool skipCovered)
    {
        var infos = new List<FaceInfo>();
        var neighbourCache = new Dictionary<long, List<Solid>>();
        foreach (var source in sources)
        {
            var box = source.get_BoundingBox(null);
            List<(long Id, List<Solid> Solids)> neighbours = new();
            if (skipCovered && box != null)
            {
                var pad = ToolUtil.Mm(50);
                var outline = new Outline(box.Min - new XYZ(pad, pad, pad), box.Max + new XYZ(pad, pad, pad));
                foreach (var other in new FilteredElementCollector(document).WhereElementIsNotElementType()
                             .WherePasses(new BoundingBoxIntersectsFilter(outline)).ToElements())
                {
                    if (other.Id == source.Id || other.Category == null || other.Category.CategoryType != CategoryType.Model) continue;
                    var key = ToolUtil.L(other.Id);
                    if (!neighbourCache.TryGetValue(key, out var solids)) neighbourCache[key] = solids = Solids(other);
                    if (solids.Count > 0) neighbours.Add((key, solids));
                }
            }
            var index = 0;
            foreach (var solid in Solids(source))
                foreach (Face face in solid.Faces)
                {
                    index++;
                    if (face is not PlanarFace planar) continue;
                    var area = planar.Area * SqFtToM2;
                    if (area < minAreaM2) continue;
                    if (skipTop && planar.FaceNormal.Z > 0.99) continue;
                    if (skipCovered && IsCovered(planar, neighbours.SelectMany(n => n.Solids))) continue;
                    infos.Add(new FaceInfo { Source = source, Index = index, Face = planar, AreaM2 = area });
                }
        }
        return infos;
    }

    private static XYZ? Probe(PlanarFace face)
    {
        var bb = face.GetBoundingBox();
        var mid = new UV((bb.Min.U + bb.Max.U) / 2, (bb.Min.V + bb.Max.V) / 2);
        if (face.IsInside(mid)) return face.Evaluate(mid);
        var mesh = face.Triangulate();
        if (mesh.NumTriangles == 0) return null;
        var t = mesh.get_Triangle(0);
        return (t.get_Vertex(0) + t.get_Vertex(1) + t.get_Vertex(2)) / 3.0;
    }

    private static bool IsCovered(PlanarFace face, IEnumerable<Solid> neighbours)
    {
        var centre = Probe(face);
        if (centre == null) return false;
        var n = face.FaceNormal;
        var line = Line.CreateBound(centre + n * ToolUtil.Mm(0.5), centre + n * ToolUtil.Mm(2.5));
        foreach (var solid in neighbours)
        {
            try
            {
                var hit = solid.IntersectWithCurve(line, new SolidCurveIntersectionOptions());
                if (hit != null && hit.SegmentCount > 0) return true;
            }
            catch { /* a broken neighbour solid never decides coverage */ }
        }
        return false;
    }
}

/// <summary>Lists the faces of concrete elements that need formwork (not on top, not covered by other elements).</summary>
public sealed class FindFormworkFacesTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.FindFormworkFacesToolId;
    public string Description => McpProtocol.FindFormworkFacesDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = RevitInspectionTools.GetDocument(application, Id);
        if (document == null) return RevitInspectionTools.NoDocument(Id);
        var a = JsonSerializer.Deserialize<FindFormworkFacesArguments>(request.ArgumentsJson, JsonOptions) ?? new FindFormworkFacesArguments();
        try
        {
            var sources = ToolUtil.Elements(document, a.ElementIds, 500);
            var faces = FormworkSupport.Find(document, sources, a.MinAreaM2, a.SkipTopFaces, a.SkipCoveredFaces);
            var perElement = faces.GroupBy(f => ToolUtil.L(f.Source.Id)).Select(g => new { elementId = g.Key, faceCount = g.Count(), areaM2 = Math.Round(g.Sum(f => f.AreaM2), 4) }).ToList();
            var listed = faces.Take(Math.Max(1, a.Limit)).Select(f => new
            {
                elementId = ToolUtil.L(f.Source.Id), faceIndex = f.Index, areaM2 = Math.Round(f.AreaM2, 4),
                normal = new[] { Math.Round(f.Face.FaceNormal.X, 3), Math.Round(f.Face.FaceNormal.Y, 3), Math.Round(f.Face.FaceNormal.Z, 3) }
            }).ToList();
            return RevitInspectionTools.Success(Id, $"{faces.Count} formwork face(s), {Math.Round(faces.Sum(f => f.AreaM2), 3)} m2.",
                new { totalFaces = faces.Count, totalAreaM2 = Math.Round(faces.Sum(f => f.AreaM2), 4), perElement, faces = listed, truncated = faces.Count > listed.Count });
        }
        catch (ToolException exception) { return BridgeResponse.Failure(Id, exception.Code, exception.Message); }
    }
}

/// <summary>Creates a thin DirectShape layer on every formwork face of the given elements.</summary>
public sealed class CreateFormworkLayersTool : WriteToolBase<CreateFormworkLayersArguments>
{
    public override string Id => McpProtocol.CreateFormworkLayersToolId;
    public override string Description => McpProtocol.CreateFormworkLayersDescription;
    protected override string Summary => "Formwork layers created.";

    protected override object Apply(Document document, CreateFormworkLayersArguments a)
    {
        if (a.ThicknessMm <= 0) throw new ToolException("INVALID_ARGUMENT", "thicknessMm must be greater than 0.");
        var sources = ToolUtil.Elements(document, a.ElementIds, 500);
        var faces = FormworkSupport.Find(document, sources, a.MinAreaM2, a.SkipTopFaces, a.SkipCoveredFaces);
        if (faces.Count > 2000) throw new ToolException("TOO_MANY_FACES", $"{faces.Count} faces found; narrow the element list (limit 2000).");
        var category = ElementIdCompat.FromBuiltInCategory(string.IsNullOrWhiteSpace(a.Category) ? BuiltInCategory.OST_GenericModel : ToolUtil.Category(a.Category));
        var prefix = string.IsNullOrWhiteSpace(a.NamePrefix) ? "Kalip" : a.NamePrefix!;
        var thickness = ToolUtil.Mm(a.ThicknessMm);
        var created = new List<long>();
        var failed = new List<object>();
        double area = 0;
        foreach (var info in faces)
        {
            try
            {
                var solid = GeometryCreationUtilities.CreateExtrusionGeometry(info.Face.GetEdgesAsCurveLoops(), info.Face.FaceNormal, thickness);
                var shape = DirectShape.CreateElement(document, category);
                shape.SetShape(new List<GeometryObject> { solid });
                shape.ApplicationId = "Modularis.Formwork";
                shape.ApplicationDataId = $"{ToolUtil.L(info.Source.Id)}:{info.Index}";
                shape.Name = $"{prefix}_{ToolUtil.L(info.Source.Id)}_{info.Index}";
                shape.get_Parameter(BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS)?.Set($"formwork source={ToolUtil.L(info.Source.Id)} face={info.Index} area_m2={info.AreaM2:0.####} t_mm={a.ThicknessMm}");
                created.Add(ToolUtil.L(shape.Id));
                area += info.AreaM2;
            }
            catch (Exception exception)
            {
                failed.Add(new { elementId = ToolUtil.L(info.Source.Id), faceIndex = info.Index, error = exception.Message });
            }
        }
        return new { createdCount = created.Count, totalAreaM2 = Math.Round(area, 4), elementIds = created, failedCount = failed.Count, failed = failed.Take(50) };
    }
}
