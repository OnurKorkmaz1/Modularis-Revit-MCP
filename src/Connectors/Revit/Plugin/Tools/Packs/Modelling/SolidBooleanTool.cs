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
/// Boolean operation between the solids of two groups of elements. The result is written as a DirectShape.
/// A failed operation is reported as a failure, never as zero volume. Fallbacks: tiny nudges of operand B.
/// </summary>
public sealed class SolidBooleanTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private const double VolumeTolerance = 0.005;

    // Offsets in feet (0.06 mm, 0.3 mm, 0.9 mm): enough to resolve coincident faces, small enough for modelling work.
    private static readonly XYZ[] Nudges =
    {
        new(0.0002, 0.0001, 0.00015),
        new(-0.001, 0.0007, 0.0005),
        new(0.003, -0.002, 0.0015)
    };

    public string Id => McpProtocol.SolidBooleanToolId;
    public string Description => McpProtocol.SolidBooleanDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = RevitInspectionTools.GetDocument(application, Id);
        if (document == null) return RevitInspectionTools.NoDocument(Id);
        var a = JsonSerializer.Deserialize<SolidBooleanArguments>(request.ArgumentsJson, JsonOptions) ?? new SolidBooleanArguments();

        BooleanOperationsType type;
        switch ((a.Operation ?? string.Empty).Trim().ToLowerInvariant())
        {
            case "union": type = BooleanOperationsType.Union; break;
            case "difference": type = BooleanOperationsType.Difference; break;
            case "intersect": type = BooleanOperationsType.Intersect; break;
            default: return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "operation must be union, difference or intersect.");
        }
        if (a.ElementIdsA.Length == 0 || a.ElementIdsB.Length == 0)
            return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "elementIdsA and elementIdsB are both required.");

        var solidsA = new List<Solid>();
        var solidsB = new List<Solid>();
        foreach (var (ids, target) in new[] { (a.ElementIdsA, solidsA), (a.ElementIdsB, solidsB) })
        {
            foreach (var id in ids.Distinct())
            {
                var element = document.GetElement(ElementIdCompat.FromInt64(id));
                if (element == null) return BridgeResponse.Failure(Id, "ELEMENT_NOT_FOUND", $"Element {id} was not found.");
                target.AddRange(RevitGeometryHelper.Read(element, ViewDetailLevel.Fine).Solids);
            }
        }
        if (solidsA.Count == 0 || solidsB.Count == 0)
            return BridgeResponse.Failure(Id, "NO_SOLIDS", "One of the operands has no readable solid.");

        var volumeA = solidsA.Sum(s => s.Volume);
        var volumeB = solidsB.Sum(s => s.Volume);
        var boxesOverlap = BoxesOverlap(solidsA, solidsB);

        var attempts = new List<object>();
        Solid? result = null;
        string? appliedNudge = null;
        for (var attempt = 0; attempt <= Nudges.Length && result == null; attempt++)
        {
            var nudge = attempt == 0 ? null : Nudges[attempt - 1];
            string outcome;
            try
            {
                var operandA = Fold(solidsA, null);
                var operandB = Fold(solidsB, nudge);
                var candidate = BooleanOperationsUtils.ExecuteBooleanOperation(operandA, operandB, type);
                if (candidate == null || candidate.Faces.Size == 0 || candidate.Volume <= 1e-9)
                {
                    outcome = type == BooleanOperationsType.Intersect && !boxesOverlap ? "empty (bounding boxes do not overlap)" : "empty result";
                    if (type == BooleanOperationsType.Intersect && !boxesOverlap)
                    {
                        attempts.Add(new { attempt, nudgeMm = NudgeMm(nudge), outcome });
                        return RevitInspectionTools.Success(Id, "No overlap: the operands' bounding boxes do not intersect.",
                            new { status = "empty", verified = true, operation = a.Operation, volumeAM3 = volumeA * RevitGeometryHelper.CubicFeetToCubicMeters, volumeBM3 = volumeB * RevitGeometryHelper.CubicFeetToCubicMeters, attempts });
                    }
                }
                else if (!VolumeIsPlausible(type, candidate.Volume, operandA.Volume, operandB.Volume))
                {
                    outcome = $"rejected: volume {candidate.Volume * RevitGeometryHelper.CubicFeetToCubicMeters:0.###} m3 is not plausible for {a.Operation}";
                }
                else
                {
                    result = candidate;
                    appliedNudge = nudge == null ? null : $"{NudgeMm(nudge):0.##} mm";
                    outcome = "ok";
                }
            }
            catch (Exception exception)
            {
                outcome = "exception: " + exception.Message;
            }
            attempts.Add(new { attempt, nudgeMm = NudgeMm(nudge), outcome });
        }

        if (result == null)
        {
            var summary = string.Join("; ", attempts.Select(x => JsonSerializer.Serialize(x, JsonOptions)));
            return BridgeResponse.Failure(Id, "BOOLEAN_FAILED",
                "failed: the boolean operation did not produce a valid solid (this is not 'no overlap'). Attempts: " + summary +
                ". Slicing fallback is not implemented; run geometry_health_check on both operands to look for micro faces.");
        }

        var warnings = new List<string>();
        if (appliedNudge != null) warnings.Add($"Operand B was shifted by {appliedNudge} to make the operation succeed.");

        var resultVolume = result.Volume;
        long? shapeId = null;
        if (!a.DryRun && !string.Equals(a.Output, "none", StringComparison.OrdinalIgnoreCase))
        {
            var category = RevitGeometryHelper.FindCategory(document, a.OutputCategory ?? "Generic Models");
            if (category == null) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", $"Category '{a.OutputCategory}' was not found.");
            using var transaction = new Transaction(document, "Modularis MCP - Solid Boolean");
            transaction.Start();
            var shape = DirectShape.CreateElement(document, category.Id);
            shape.SetShape(new List<GeometryObject> { result });
            if (!string.IsNullOrWhiteSpace(a.Name)) shape.Name = a.Name!;
            if (a.DeleteInputs)
            {
                var deletable = a.ElementIdsA.Concat(a.ElementIdsB).Distinct().Select(ElementIdCompat.FromInt64).ToList();
                document.Delete(deletable);
            }
            transaction.Commit();
            shapeId = ElementIdCompat.ToInt64(shape.Id);
        }

        var data = new
        {
            status = "ok",
            operation = a.Operation,
            dryRun = a.DryRun,
            directShapeId = shapeId,
            inputsDeleted = !a.DryRun && a.DeleteInputs && shapeId != null,
            volumeAM3 = volumeA * RevitGeometryHelper.CubicFeetToCubicMeters,
            volumeBM3 = volumeB * RevitGeometryHelper.CubicFeetToCubicMeters,
            resultVolumeM3 = resultVolume * RevitGeometryHelper.CubicFeetToCubicMeters,
            resultFaceCount = result.Faces.Size,
            attempts
        };
        return RevitInspectionTools.Success(Id, a.DryRun ? "Boolean operation previewed." : $"Boolean {a.Operation} produced a solid.", data, warnings);
    }

    private static Solid Fold(IReadOnlyList<Solid> solids, XYZ? nudge)
    {
        Solid? total = null;
        foreach (var solid in solids)
        {
            var current = nudge == null ? solid : SolidUtils.CreateTransformed(solid, Transform.CreateTranslation(nudge));
            total = total == null ? current : BooleanOperationsUtils.ExecuteBooleanOperation(total, current, BooleanOperationsType.Union);
            if (total == null) throw new InvalidOperationException("Union of operand solids returned no solid.");
        }
        return total!;
    }

    private static bool VolumeIsPlausible(BooleanOperationsType type, double result, double a, double b)
    {
        return type switch
        {
            BooleanOperationsType.Union => result >= Math.Max(a, b) * (1 - VolumeTolerance) && result <= (a + b) * (1 + VolumeTolerance),
            BooleanOperationsType.Difference => result <= a * (1 + VolumeTolerance),
            _ => result <= Math.Min(a, b) * (1 + VolumeTolerance)
        };
    }

    private static bool BoxesOverlap(IEnumerable<Solid> first, IEnumerable<Solid> second)
    {
        var boxA = RevitGeometryHelper.Bounds(first);
        var boxB = RevitGeometryHelper.Bounds(second);
        if (boxA == null || boxB == null) return true;
        return boxA.Value.Min.X <= boxB.Value.Max.X && boxA.Value.Max.X >= boxB.Value.Min.X
            && boxA.Value.Min.Y <= boxB.Value.Max.Y && boxA.Value.Max.Y >= boxB.Value.Min.Y
            && boxA.Value.Min.Z <= boxB.Value.Max.Z && boxA.Value.Max.Z >= boxB.Value.Min.Z;
    }

    private static double NudgeMm(XYZ? nudge) => nudge == null ? 0 : nudge.GetLength() * RevitGeometryHelper.FeetToMillimeters;
}
