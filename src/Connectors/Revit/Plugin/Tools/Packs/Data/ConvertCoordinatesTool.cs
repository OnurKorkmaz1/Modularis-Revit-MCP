using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

public sealed class ConvertCoordinatesTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private const double Mm = 304.8;
    public string Id => McpProtocol.ConvertCoordinatesToolId;
    public string Description => McpProtocol.ConvertCoordinatesDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = RevitInspectionTools.GetDocument(application, Id);
        if (document == null) return RevitInspectionTools.NoDocument(Id);
        var arguments = JsonSerializer.Deserialize<ConvertCoordinatesArguments>(request.ArgumentsJson, JsonOptions) ?? new ConvertCoordinatesArguments();
        var points = arguments.Points ?? Array.Empty<CoordinatePointArguments>();
        if (points.Length == 0) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "Provide at least one point.");
        if (points.Length > 1000) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "At most 1000 points per call.");

        var mode = (arguments.Mode ?? "").Trim().ToLowerInvariant();
        var warnings = new List<string>();
        Func<XYZ, XYZ> convert;
        switch (mode)
        {
            case "internal_to_shared":
                convert = point =>
                {
                    var position = document.ActiveProjectLocation.GetProjectPosition(point);
                    return new XYZ(position.EastWest, position.NorthSouth, position.Elevation);
                };
                break;
            case "shared_to_internal":
                var toShared = ResolveInternalToShared(document);
                if (toShared == null)
                {
                    return BridgeResponse.Failure(Id, "UNSUPPORTED", "The project location transform could not be resolved reliably for shared_to_internal.");
                }
                var inverse = toShared.Inverse;
                convert = point => inverse.OfPoint(point);
                break;
            case "link_to_host":
            case "host_to_link":
                if (!arguments.LinkInstanceId.HasValue) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "linkInstanceId is required for link modes.");
                if (document.GetElement(ElementIdCompat.FromInt64(arguments.LinkInstanceId.Value)) is not RevitLinkInstance link)
                    return BridgeResponse.Failure(Id, "ELEMENT_NOT_FOUND", $"Link instance {arguments.LinkInstanceId.Value} was not found.");
                var linkTransform = link.GetTotalTransform();
                if (mode == "link_to_host") convert = point => linkTransform.OfPoint(point);
                else
                {
                    var linkInverse = linkTransform.Inverse;
                    convert = point => linkInverse.OfPoint(point);
                }
                break;
            default:
                return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "mode must be internal_to_shared, shared_to_internal, link_to_host or host_to_link.");
        }

        var results = points.Select(p =>
        {
            var input = new XYZ(p.XMm / Mm, p.YMm / Mm, p.ZMm / Mm);
            var output = convert(input);
            return new { input = new { xMm = p.XMm, yMm = p.YMm, zMm = p.ZMm }, output = new { xMm = output.X * Mm, yMm = output.Y * Mm, zMm = output.Z * Mm } };
        }).ToArray();

        object? reference = null;
        try
        {
            var projectBase = BasePoint.GetProjectBasePoint(document);
            var survey = BasePoint.GetSurveyPoint(document);
            reference = new
            {
                projectBasePointMm = projectBase == null ? null : new { x = projectBase.Position.X * Mm, y = projectBase.Position.Y * Mm, z = projectBase.Position.Z * Mm },
                surveyPointMm = survey == null ? null : new { x = survey.Position.X * Mm, y = survey.Position.Y * Mm, z = survey.Position.Z * Mm }
            };
        }
        catch (Exception)
        {
            warnings.Add("Project base point and survey point could not be read.");
        }

        var data = new { mode, count = results.Length, points = results, reference };
        return RevitInspectionTools.Success(Id, $"Converted {results.Length} point(s) with {mode}.", data, warnings);
    }

    /// <summary>
    /// Picks the orientation of the project location transform by checking it against GetProjectPosition,
    /// which is documented to return shared coordinates for an internal point.
    /// </summary>
    private static Transform? ResolveInternalToShared(Document document)
    {
        var location = document.ActiveProjectLocation;
        var candidate = location.GetTotalTransform();
        var tests = new[] { XYZ.Zero, new XYZ(100, 0, 0), new XYZ(0, 100, 0), new XYZ(0, 0, 100) };
        foreach (var transform in new[] { candidate, candidate.Inverse })
        {
            var matches = true;
            foreach (var test in tests)
            {
                var position = location.GetProjectPosition(test);
                var expected = new XYZ(position.EastWest, position.NorthSouth, position.Elevation);
                if (transform.OfPoint(test).DistanceTo(expected) > 1e-4) { matches = false; break; }
            }
            if (matches) return transform;
        }
        return null;
    }
}
