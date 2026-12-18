using System;
using System.Collections.Generic;
using System.Linq;

namespace Modularis.Revit.Mcp.Core.Geometry;

/// <summary>A triangle of a face, with its unit normal, area and the material painted on the face (0 = none).</summary>
public sealed class SurfaceTriangle
{
    private SurfaceTriangle(Vec3 a, Vec3 b, Vec3 c, Vec3 normal, double area, long materialId)
    {
        A = a; B = b; C = c; Normal = normal; Area = area; MaterialId = materialId;
    }

    public Vec3 A { get; }
    public Vec3 B { get; }
    public Vec3 C { get; }
    public Vec3 Normal { get; }
    public double Area { get; }
    public long MaterialId { get; }
    public Vec3 Centroid => (A + B + C) / 3.0;

    /// <summary>Builds a triangle; returns null for a degenerate one (zero area), which carries no surface.</summary>
    public static SurfaceTriangle? Create(Vec3 a, Vec3 b, Vec3 c, long materialId)
    {
        var cross = (b - a).Cross(c - a);
        var length = cross.Length;
        return length < 1e-12 ? null : new SurfaceTriangle(a, b, c, cross / length, length / 2.0, materialId);
    }
}

/// <summary>The material chosen for a new face, and whether the face overlapped more than one old material.</summary>
public sealed class PaintMatch
{
    public PaintMatch(long materialId, bool mixed, double matchedShare) { MaterialId = materialId; Mixed = mixed; MatchedShare = matchedShare; }

    public long MaterialId { get; }
    public bool Mixed { get; }
    /// <summary>Share of the face's area (0..1) that lies on old painted triangles.</summary>
    public double MatchedShare { get; }
}

/// <summary>
/// Carries face paint across a geometry change: each new face is compared with the painted triangles captured before
/// the change. Matching is by distance and normal, because the old and new triangulations differ on curved surfaces.
/// </summary>
public static class PaintMatcher
{
    public const double DefaultToleranceMm = 2.0;
    public const double DefaultMinNormalDot = 0.97;
    public const double DefaultMinMatchedShare = 0.5;
    /// <summary>Upper bound on triangle comparisons per face, so a dense mesh cannot stall Revit.</summary>
    public const double MaxComparisons = 5e7;

    /// <summary>
    /// Material for a new face, or null when less than <paramref name="minMatchedShare"/> of its area lies on old paint,
    /// when there is nothing to compare, or when the comparison would be too large.
    /// </summary>
    public static PaintMatch? Classify(IReadOnlyList<SurfaceTriangle> face, IReadOnlyList<SurfaceTriangle> old,
        double toleranceFeet, double minNormalDot = DefaultMinNormalDot, double minMatchedShare = DefaultMinMatchedShare)
    {
        if (face.Count == 0 || old.Count == 0) return null;
        if ((double)face.Count * old.Count > MaxComparisons) return null;

        var matched = new Dictionary<long, double>();
        double matchedArea = 0, totalArea = 0;
        foreach (var candidate in face)
        {
            totalArea += candidate.Area;
            var centroid = candidate.Centroid;
            long? best = null;
            var bestDistance = toleranceFeet;
            foreach (var source in old)
            {
                if (candidate.Normal.Dot(source.Normal) < minNormalDot) continue;
                var distance = DistanceToTriangle(centroid, source);
                if (distance <= bestDistance) { bestDistance = distance; best = source.MaterialId; }
            }
            if (best == null) continue;
            matchedArea += candidate.Area;
            matched[best.Value] = (matched.TryGetValue(best.Value, out var area) ? area : 0) + candidate.Area;
        }

        if (matched.Count == 0 || totalArea <= 0) return null;
        var share = matchedArea / totalArea;
        if (share < minMatchedShare) return null;
        var winner = matched.OrderByDescending(pair => pair.Value).ThenBy(pair => pair.Key).First().Key;
        return new PaintMatch(winner, matched.Count > 1, share);
    }

    public static Dictionary<long, double> AreaByMaterial(IEnumerable<SurfaceTriangle> triangles)
    {
        var areas = new Dictionary<long, double>();
        foreach (var triangle in triangles)
            areas[triangle.MaterialId] = (areas.TryGetValue(triangle.MaterialId, out var area) ? area : 0) + triangle.Area;
        return areas;
    }

    /// <summary>Distance from a point to the closest point of a triangle (Ericson, Real-Time Collision Detection 5.1.5).</summary>
    public static double DistanceToTriangle(Vec3 p, SurfaceTriangle t)
    {
        var a = t.A; var b = t.B; var c = t.C;
        var ab = b - a; var ac = c - a; var ap = p - a;
        var d1 = ab.Dot(ap); var d2 = ac.Dot(ap);
        if (d1 <= 0 && d2 <= 0) return ap.Length;
        var bp = p - b;
        var d3 = ab.Dot(bp); var d4 = ac.Dot(bp);
        if (d3 >= 0 && d4 <= d3) return bp.Length;
        var vc = d1 * d4 - d3 * d2;
        if (vc <= 0 && d1 >= 0 && d3 <= 0) { var v = d1 / (d1 - d3); return (p - (a + ab * v)).Length; }
        var cp = p - c;
        var d5 = ab.Dot(cp); var d6 = ac.Dot(cp);
        if (d6 >= 0 && d5 <= d6) return cp.Length;
        var vb = d5 * d2 - d1 * d6;
        if (vb <= 0 && d2 >= 0 && d6 <= 0) { var w = d2 / (d2 - d6); return (p - (a + ac * w)).Length; }
        var va = d3 * d6 - d5 * d4;
        if (va <= 0 && d4 - d3 >= 0 && d5 - d6 >= 0) { var w = (d4 - d3) / ((d4 - d3) + (d5 - d6)); return (p - (b + (c - b) * w)).Length; }
        var denominator = 1.0 / (va + vb + vc);
        var s = vb * denominator; var u = vc * denominator;
        return (p - (a + ab * s + ac * u)).Length;
    }
}
