using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

/// <summary>
/// Read-only geometry check: surface kinds with real parameters (cylinder radius and axis, hermite control points),
/// micro faces, micro edges and open edges. Self-intersection is not tested.
/// </summary>
public sealed class GeometryHealthCheckTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.GeometryHealthCheckToolId;
    public string Description => McpProtocol.GeometryHealthCheckDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = RevitInspectionTools.GetDocument(application, Id);
        if (document == null) return RevitInspectionTools.NoDocument(Id);
        var arguments = JsonSerializer.Deserialize<GeometryHealthCheckArguments>(request.ArgumentsJson, JsonOptions) ?? new GeometryHealthCheckArguments();
        var element = arguments.ElementId > 0 ? document.GetElement(ElementIdCompat.FromInt64(arguments.ElementId)) : null;
        if (element == null) return BridgeResponse.Failure(Id, "ELEMENT_NOT_FOUND", $"Element {arguments.ElementId} was not found.");

        var minFaceFeet2 = Math.Max(arguments.MinFaceAreaCm2 ?? 1.0, 0) / 929.0304;
        var minEdgeFeet = Math.Max(arguments.MinEdgeLengthMm ?? 1.0, 0) / RevitGeometryHelper.FeetToMillimeters;
        var maxItems = Math.Clamp(arguments.MaxItems ?? 30, 1, 200);
        var warnings = new List<string>();

        var geometry = RevitGeometryHelper.Read(element, ViewDetailLevel.Fine);
        if (geometry.Solids.Count == 0) warnings.Add("The element has no readable solid at fine detail.");

        var solidReports = new List<object>();
        var index = 0;
        foreach (var solid in geometry.Solids)
        {
            var kinds = new Dictionary<string, int>();
            var cylinders = new List<object>();
            var hermites = new List<object>();
            var microFaces = new List<object>();
            var microFaceCount = 0;
            foreach (Face face in solid.Faces)
            {
                var kind = face.GetType().Name;
                kinds[kind] = kinds.GetValueOrDefault(kind) + 1;

                if (face.Area < minFaceFeet2)
                {
                    microFaceCount++;
                    if (microFaces.Count < maxItems)
                        microFaces.Add(new { kind, areaCm2 = face.Area * 929.0304, at = SafeCenter(face) });
                }

                if (kind == "CylindricalFace" && cylinders.Count < maxItems)
                {
                    var radius = Prop<XYZ>(face, "Radius");
                    var axis = Prop<XYZ>(face, "Axis");
                    var origin = Prop<XYZ>(face, "Origin");
                    cylinders.Add(new
                    {
                        areaM2 = face.Area * RevitGeometryHelper.SquareFeetToSquareMeters,
                        radiusMm = radius == null ? (double?)null : radius.GetLength() * RevitGeometryHelper.FeetToMillimeters,
                        axis = axis == null ? null : new { x = axis.X, y = axis.Y, z = axis.Z },
                        origin = origin == null ? null : RevitGeometryHelper.Point(origin)
                    });
                }
                else if (kind == "HermiteFace" && hermites.Count < maxItems)
                {
                    var points = Prop<IEnumerable<XYZ>>(face, "Points")?.Take(12).Select(RevitGeometryHelper.Point).ToList();
                    hermites.Add(new { areaM2 = face.Area * RevitGeometryHelper.SquareFeetToSquareMeters, controlPoints = points });
                }
            }

            var microEdges = new List<object>();
            var microEdgeCount = 0;
            var openEdgeCount = 0;
            foreach (Edge edge in solid.Edges)
            {
                var length = edge.ApproximateLength;
                if (length < minEdgeFeet)
                {
                    microEdgeCount++;
                    if (microEdges.Count < maxItems)
                    {
                        object? at = null;
                        try { at = RevitGeometryHelper.Point(edge.Evaluate(0.5)); } catch (Exception) { }
                        microEdges.Add(new { lengthMm = length * RevitGeometryHelper.FeetToMillimeters, at });
                    }
                }
                try
                {
                    if (edge.GetFace(0) == null || edge.GetFace(1) == null) openEdgeCount++;
                }
                catch (Exception)
                {
                    openEdgeCount++;
                }
            }

            solidReports.Add(new
            {
                index = index++,
                volumeM3 = solid.Volume * RevitGeometryHelper.CubicFeetToCubicMeters,
                faceCount = solid.Faces.Size,
                edgeCount = solid.Edges.Size,
                faceKinds = kinds,
                cylinders,
                hermiteFaces = hermites,
                microFaceCount,
                microFaces,
                microEdgeCount,
                microEdges,
                openEdgeCount,
                closed = openEdgeCount == 0
            });
        }

        warnings.Add("Self-intersecting faces are not tested by this tool.");
        var data = new
        {
            elementId = arguments.ElementId,
            solidCount = geometry.Solids.Count,
            thresholds = new { minFaceAreaCm2 = minFaceFeet2 * 929.0304, minEdgeLengthMm = minEdgeFeet * RevitGeometryHelper.FeetToMillimeters },
            solids = solidReports
        };
        return RevitInspectionTools.Success(Id, $"Geometry health of element {arguments.ElementId}: {geometry.Solids.Count} solid(s).", data, warnings);
    }

    private static T? Prop<T>(object target, string name) where T : class
    {
        try { return target.GetType().GetProperty(name)?.GetValue(target) as T; }
        catch (Exception) { return null; }
    }

    private static object? SafeCenter(Face face)
    {
        try
        {
            var box = face.GetBoundingBox();
            return RevitGeometryHelper.Point(face.Evaluate(new UV((box.Min.U + box.Max.U) / 2, (box.Min.V + box.Max.V) / 2)));
        }
        catch (Exception)
        {
            return null;
        }
    }
}
