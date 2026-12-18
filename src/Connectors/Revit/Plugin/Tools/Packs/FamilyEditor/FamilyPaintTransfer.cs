using Autodesk.Revit.DB;
using System;
using System.Collections.Generic;
using System.Linq;
using Modularis.Revit.Mcp.Core.Geometry;

namespace Modularis.Revit.Mcp.Tools;

internal static class FamilyGeometryHelper
{
    /// <summary>Same options and iteration order as family_inspect get_family_geometry, so face indexes agree.</summary>
    public static Options FaceOptions() => new() { ComputeReferences = true, DetailLevel = ViewDetailLevel.Fine, IncludeNonVisibleObjects = false };

    public static List<Face> Faces(Element element)
    {
        var faces = new List<Face>();
        GeometryElement? geometry = null;
        try { geometry = element.get_Geometry(FaceOptions()); } catch { }
        if (geometry == null) return faces;
        foreach (var geometryObject in geometry)
        {
            if (geometryObject is not Solid solid || solid.Volume <= 1e-9) continue;
            foreach (Face face in solid.Faces) faces.Add(face);
        }
        return faces;
    }
}

internal sealed class PaintRestoreReport
{
    public long? HostId { get; set; }
    public int FacesChecked { get; set; }
    public int Painted { get; set; }
    public int Unmatched { get; set; }
    public int Mixed { get; set; }
    public int Failed { get; set; }
    public Dictionary<long, double> PaintedAreaAfter { get; } = new();
}

/// <summary>
/// Revit side of paint preservation: reads faces and paint from Revit, converts them to Core triangles, and lets
/// <see cref="PaintMatcher"/> (Revit-free, unit-tested) decide which material each new face gets.
/// </summary>
internal static class FamilyPaintTransfer
{
    public const double ToleranceFeet = PaintMatcher.DefaultToleranceMm / FamilyToolSupport.FeetToMm;

    public static List<SurfaceTriangle> Capture(Document document, Element element, out int paintedFaces)
    {
        var triangles = new List<SurfaceTriangle>();
        paintedFaces = 0;
        foreach (var face in FamilyGeometryHelper.Faces(element))
        {
            long? material = null;
            try { if (document.IsPainted(element.Id, face)) material = FamilyToolSupport.IdOf(document.GetPaintedMaterial(element.Id, face)); } catch { }
            if (material == null) continue;
            paintedFaces++;
            triangles.AddRange(Triangles(face, material.Value));
        }
        return triangles;
    }

    public static Dictionary<long, double> AreaByMaterial(IEnumerable<SurfaceTriangle> triangles) => PaintMatcher.AreaByMaterial(triangles);

    /// <summary>Paints the faces of the first host that accepts paint. Hosts are tried in order.</summary>
    public static PaintRestoreReport Restore(Document document, IReadOnlyList<Element> hosts, List<SurfaceTriangle> old)
    {
        var report = new PaintRestoreReport();
        foreach (var host in hosts)
        {
            var faces = FamilyGeometryHelper.Faces(host);
            if (faces.Count == 0) continue;
            var attempt = new PaintRestoreReport { HostId = FamilyToolSupport.IdOf(host.Id), FacesChecked = faces.Count };
            foreach (var face in faces)
            {
                var match = PaintMatcher.Classify(Triangles(face, 0), old, ToleranceFeet);
                if (match == null) { attempt.Unmatched++; continue; }
                if (match.Mixed) attempt.Mixed++;
                try { document.Paint(host.Id, face, FamilyToolSupport.ElementIdFrom(match.MaterialId)); attempt.Painted++; }
                catch { attempt.Failed++; }
            }
            if (attempt.Painted > 0)
            {
                foreach (var face in FamilyGeometryHelper.Faces(host))
                {
                    try
                    {
                        if (!document.IsPainted(host.Id, face)) continue;
                        var id = FamilyToolSupport.IdOf(document.GetPaintedMaterial(host.Id, face));
                        attempt.PaintedAreaAfter[id] = (attempt.PaintedAreaAfter.TryGetValue(id, out var a) ? a : 0) + face.Area;
                    }
                    catch { }
                }
                return attempt;
            }
            report = attempt; // nothing painted on this host; remember it for reporting and try the next one
        }
        return report;
    }

    private static Vec3 V(XYZ point) => new(point.X, point.Y, point.Z);

    private static List<SurfaceTriangle> Triangles(Face face, long material)
    {
        var triangles = new List<SurfaceTriangle>();
        Mesh? mesh = null;
        try { mesh = face.Triangulate(); } catch { }
        if (mesh == null) return triangles;
        for (var i = 0; i < mesh.NumTriangles; i++)
        {
            var triangle = mesh.get_Triangle(i);
            var created = SurfaceTriangle.Create(V(triangle.get_Vertex(0)), V(triangle.get_Vertex(1)), V(triangle.get_Vertex(2)), material);
            if (created != null) triangles.Add(created);
        }
        return triangles;
    }
}
