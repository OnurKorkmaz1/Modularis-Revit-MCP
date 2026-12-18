using Autodesk.Revit.DB;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Modularis.Revit.Mcp.Tools;

/// <summary>Read-only geometry helpers shared by the Faz 3 geometry tools. Internal units are feet.</summary>
internal static class RevitGeometryHelper
{
    public const double FeetToMillimeters = 304.8;
    public const double CubicFeetToCubicMeters = 0.0283168466;
    public const double SquareFeetToSquareMeters = 0.09290304;

    public sealed class GeometryData
    {
        public List<Solid> Solids { get; } = new();
        public List<Curve> Curves { get; } = new();
    }

    public static GeometryData Read(Element element, ViewDetailLevel detail = ViewDetailLevel.Medium)
    {
        var data = new GeometryData();
        var options = new Options { DetailLevel = detail, ComputeReferences = false, IncludeNonVisibleObjects = false };
        var geometry = element.get_Geometry(options);
        if (geometry != null) Collect(geometry, data);
        return data;
    }

    private static void Collect(IEnumerable<GeometryObject> objects, GeometryData data)
    {
        foreach (var item in objects)
        {
            switch (item)
            {
                case Solid solid when solid.Faces.Size > 0 && solid.Volume > 1e-9:
                    data.Solids.Add(solid);
                    break;
                case GeometryInstance instance:
                    var instanceGeometry = instance.GetInstanceGeometry();
                    if (instanceGeometry != null) Collect(instanceGeometry, data);
                    break;
                case Curve curve:
                    data.Curves.Add(curve);
                    break;
            }
        }
    }

    public static string? MaterialName(Document document, ElementId materialId)
    {
        if (materialId == null || materialId == ElementId.InvalidElementId) return null;
        return document.GetElement(materialId)?.Name;
    }

    public static object Point(XYZ point) => new { xMm = point.X * FeetToMillimeters, yMm = point.Y * FeetToMillimeters, zMm = point.Z * FeetToMillimeters };

    public static double IntersectionVolume(IEnumerable<Solid> first, IEnumerable<Solid> second)
    {
        double total = 0;
        var secondList = second.ToList();
        foreach (var a in first)
        {
            foreach (var b in secondList)
            {
                try
                {
                    var result = BooleanOperationsUtils.ExecuteBooleanOperation(a, b, BooleanOperationsType.Intersect);
                    if (result != null) total += result.Volume;
                }
                catch (Exception)
                {
                    // Boolean operations fail on degenerate pairs; skip them.
                }
            }
        }
        return total;
    }

    /// <summary>Axis-aligned bounds of solids in the coordinate system the solids are expressed in (feet).</summary>
    public static (XYZ Min, XYZ Max)? Bounds(IEnumerable<Solid> solids)
    {
        double minX = double.MaxValue, minY = double.MaxValue, minZ = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue, maxZ = double.MinValue;
        var any = false;
        foreach (var solid in solids)
        {
            var box = solid.GetBoundingBox();
            if (box == null) continue;
            foreach (var x in new[] { box.Min.X, box.Max.X })
                foreach (var y in new[] { box.Min.Y, box.Max.Y })
                    foreach (var z in new[] { box.Min.Z, box.Max.Z })
                    {
                        var p = box.Transform.OfPoint(new XYZ(x, y, z));
                        minX = Math.Min(minX, p.X); minY = Math.Min(minY, p.Y); minZ = Math.Min(minZ, p.Z);
                        maxX = Math.Max(maxX, p.X); maxY = Math.Max(maxY, p.Y); maxZ = Math.Max(maxZ, p.Z);
                        any = true;
                    }
        }
        return any ? (new XYZ(minX, minY, minZ), new XYZ(maxX, maxY, maxZ)) : null;
    }

    public static Category? FindCategory(Document document, string name) =>
        document.Settings.Categories.Cast<Category>().FirstOrDefault(category => string.Equals(category.Name, name, StringComparison.OrdinalIgnoreCase));
}
