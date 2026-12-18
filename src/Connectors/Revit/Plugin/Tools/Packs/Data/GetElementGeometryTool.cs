using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

public sealed class GetElementGeometryTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.GetElementGeometryToolId;
    public string Description => McpProtocol.GetElementGeometryDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = RevitInspectionTools.GetDocument(application, Id);
        if (document == null) return RevitInspectionTools.NoDocument(Id);
        var arguments = JsonSerializer.Deserialize<GetElementGeometryArguments>(request.ArgumentsJson, JsonOptions) ?? new GetElementGeometryArguments();
        var element = arguments.ElementId > 0 ? document.GetElement(ElementIdCompat.FromInt64(arguments.ElementId)) : null;
        if (element == null) return BridgeResponse.Failure(Id, "ELEMENT_NOT_FOUND", $"Element {arguments.ElementId} was not found.");

        var geometry = RevitGeometryHelper.Read(element);
        var solids = geometry.Solids;
        var warnings = new List<string>();
        if (solids.Count == 0 && geometry.Curves.Count == 0) warnings.Add("The element has no readable geometry at medium detail.");

        var volume = solids.Sum(solid => solid.Volume);
        var area = solids.Sum(solid => solid.SurfaceArea);
        XYZ? centroid = null;
        if (volume > 1e-9)
        {
            double x = 0, y = 0, z = 0;
            foreach (var solid in solids)
            {
                var c = solid.ComputeCentroid();
                x += c.X * solid.Volume; y += c.Y * solid.Volume; z += c.Z * solid.Volume;
            }
            centroid = new XYZ(x / volume, y / volume, z / volume);
        }

        var wantFaces = string.Equals(arguments.Detail, "faces", StringComparison.OrdinalIgnoreCase);
        var maxFaces = Math.Clamp(arguments.MaxFaces ?? 50, 1, 500);
        var faces = new List<object>();
        if (wantFaces)
        {
            foreach (var solid in solids)
            {
                foreach (Face face in solid.Faces)
                {
                    if (faces.Count >= maxFaces) break;
                    var planar = face as PlanarFace;
                    faces.Add(new
                    {
                        kind = face.GetType().Name,
                        areaM2 = face.Area * RevitGeometryHelper.SquareFeetToSquareMeters,
                        material = RevitGeometryHelper.MaterialName(document, face.MaterialElementId),
                        normal = planar == null ? null : new { x = planar.FaceNormal.X, y = planar.FaceNormal.Y, z = planar.FaceNormal.Z },
                        origin = planar == null ? null : RevitGeometryHelper.Point(planar.Origin)
                    });
                }
            }
        }

        var box = element.get_BoundingBox(null);
        var data = new
        {
            elementId = arguments.ElementId,
            category = element.Category?.Name,
            solidCount = solids.Count,
            volumeM3 = volume * RevitGeometryHelper.CubicFeetToCubicMeters,
            surfaceAreaM2 = area * RevitGeometryHelper.SquareFeetToSquareMeters,
            faceCount = solids.Sum(solid => solid.Faces.Size),
            edgeCount = solids.Sum(solid => solid.Edges.Size),
            centroid = centroid == null ? null : RevitGeometryHelper.Point(centroid),
            curveCount = geometry.Curves.Count,
            curveLengthMm = geometry.Curves.Sum(curve => curve.Length) * RevitGeometryHelper.FeetToMillimeters,
            boundingBox = box == null ? null : new { min = RevitGeometryHelper.Point(box.Min), max = RevitGeometryHelper.Point(box.Max) },
            faces = wantFaces ? faces : null,
            facesTruncated = wantFaces && solids.Sum(solid => solid.Faces.Size) > faces.Count
        };
        return RevitInspectionTools.Success(Id, $"Read geometry of element {arguments.ElementId}: {solids.Count} solid(s).", data, warnings);
    }
}
