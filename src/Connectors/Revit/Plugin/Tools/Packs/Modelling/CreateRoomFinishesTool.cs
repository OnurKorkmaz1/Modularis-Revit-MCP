using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Compatibility;
using Modularis.Revit.Mcp.Contracts;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

/// <summary>Models thin wall finish layers along a room's inner boundary and optionally joins them to host walls.</summary>
public sealed class CreateRoomFinishesTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.CreateRoomFinishesToolId;
    public string Description => McpProtocol.CreateRoomFinishesDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var doc = RevitInspectionTools.GetDocument(application, Id);
        if (doc == null) return RevitInspectionTools.NoDocument(Id);

        var a = JsonSerializer.Deserialize<CreateRoomFinishesArguments>(request.ArgumentsJson, JsonOptions) ?? new CreateRoomFinishesArguments();
        if (doc.GetElement(ElementIdCompat.FromInt64(a.RoomId)) is not Room room)
            return BridgeResponse.Failure(Id, "ROOM_NOT_FOUND", "Provide a valid placed roomId.");

        var level = room.LevelId != ElementId.InvalidElementId ? doc.GetElement(room.LevelId) as Level : null;
        if (level == null)
            return BridgeResponse.Failure(Id, "LEVEL_NOT_FOUND", "The room has no valid level.");

        var thicknessMm = a.ThicknessMm > 0 ? a.ThicknessMm : 20.0;
        if (thicknessMm is < 1 or > 200)
            return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "thicknessMm must be between 1 and 200 mm.");

        var thicknessFeet = UnitCompat.FromMillimetersToInternalLength(thicknessMm);
        var heightMm = a.HeightMm.HasValue && a.HeightMm.Value > 0
            ? a.HeightMm.Value
            : (room.UnboundedHeight > 0.1 ? room.UnboundedHeight * 304.8 : 3000.0);
        var heightFeet = UnitCompat.FromMillimetersToInternalLength(heightMm);

        var boundaryOptions = new SpatialElementBoundaryOptions
        {
            SpatialElementBoundaryLocation = SpatialElementBoundaryLocation.Finish
        };
        var loops = room.GetBoundarySegments(boundaryOptions);
        if (loops == null || loops.Count == 0)
            return BridgeResponse.Failure(Id, "NO_BOUNDARY", "The room has no enclosed boundary segments.");

        var segments = new List<(Curve Curve, ElementId HostId)>();
        var totalLengthFeet = 0.0;
        foreach (var loop in loops)
        {
            foreach (var seg in loop)
            {
                var rawCurve = seg.GetCurve();
                if (rawCurve == null || rawCurve.Length < doc.Application.ShortCurveTolerance) continue;
                var offsetCurve = OffsetInward(rawCurve, room, thicknessFeet * 0.5, doc.Application.ShortCurveTolerance);
                if (offsetCurve == null) continue;
                segments.Add((offsetCurve, seg.ElementId));
                totalLengthFeet += rawCurve.Length;
            }
        }

        if (segments.Count == 0)
            return BridgeResponse.Failure(Id, "NO_BOUNDARY", "No valid wall-finish curves could be built from the room boundary.");

        var typeName = !string.IsNullOrWhiteSpace(a.FinishName)
            ? a.FinishName!.Trim()
            : $"Modularis Finish {Math.Round(thicknessMm, 1).ToString(CultureInfo.InvariantCulture)}mm";

        var joinHost = a.JoinToHostWalls ?? true;
        var areaM2 = Math.Round((totalLengthFeet * heightFeet) * 0.09290304, 2);

        if (a.DryRun)
        {
            return RevitInspectionTools.Success(Id,
                $"Would create {segments.Count} finish wall segment(s) ({thicknessMm} mm, ~{areaM2} m²) for room {a.RoomId}.",
                new
                {
                    roomId = a.RoomId,
                    roomName = room.Name,
                    wallType = typeName,
                    thicknessMm,
                    heightMm = Math.Round(heightMm, 1),
                    segmentCount = segments.Count,
                    grossAreaM2 = areaM2,
                    joinToHostWalls = joinHost,
                    dryRun = true
                });
        }

        var createdIds = new List<long>();
        var joinedCount = 0;

        using var tx = new Transaction(doc, "Modularis MCP - Create Room Finishes");
        tx.Start();
        try
        {
            var wallType = FindOrCreateFinishWallType(doc, typeName, thicknessFeet, a.MaterialName);
            if (wallType == null)
            {
                tx.RollBack();
                return BridgeResponse.Failure(Id, "WALL_TYPE_FAILED", "Could not find a basic wall type to duplicate for finishes.");
            }

            foreach (var (curve, hostId) in segments)
            {
                var wall = Wall.Create(doc, curve, wallType.Id, level.Id, heightFeet, 0, false, false);
                var rb = wall.get_Parameter(BuiltInParameter.WALL_ATTR_ROOM_BOUNDING);
                if (rb != null && !rb.IsReadOnly) rb.Set(0);
                createdIds.Add(ElementIdCompat.ToInt64(wall.Id));

                if (joinHost && hostId != ElementId.InvalidElementId && doc.GetElement(hostId) is Wall hostWall)
                {
                    try
                    {
                        if (!JoinGeometryUtils.AreElementsJoined(doc, wall, hostWall))
                        {
                            JoinGeometryUtils.JoinGeometry(doc, wall, hostWall);
                            joinedCount++;
                        }
                    }
                    catch
                    {
                        // Some curved or non-overlapping host walls cannot join cleanly; keep the finish wall.
                    }
                }
            }

            tx.Commit();
        }
        catch (Exception ex)
        {
            tx.RollBack();
            return BridgeResponse.Failure(Id, "CREATE_FAILED", "Revit could not create room finishes: " + ex.Message);
        }

        return RevitInspectionTools.Success(Id,
            $"Created {createdIds.Count} finish wall segment(s) ({thicknessMm} mm) for room {a.RoomId}.",
            new
            {
                roomId = a.RoomId,
                wallType = typeName,
                thicknessMm,
                heightMm = Math.Round(heightMm, 1),
                createdWallCount = createdIds.Count,
                targetModifiedCount = createdIds.Count,
                joinedCount,
                elementIds = createdIds,
                dryRun = false
            });
    }

    private static Curve? OffsetInward(Curve curve, Room room, double halfThickness, double minLength)
    {
        try
        {
            var plus = curve.CreateOffset(halfThickness, XYZ.BasisZ);
            if (plus != null && plus.Length >= minLength && room.IsPointInRoom(plus.Evaluate(0.5, true)))
                return plus;
        }
        catch { }

        try
        {
            var minus = curve.CreateOffset(-halfThickness, XYZ.BasisZ);
            if (minus != null && minus.Length >= minLength && room.IsPointInRoom(minus.Evaluate(0.5, true)))
                return minus;
        }
        catch { }

        return curve.Length >= minLength ? curve : null;
    }

    private static WallType? FindOrCreateFinishWallType(Document doc, string typeName, double thicknessFeet, string? materialName)
    {
        var existing = new FilteredElementCollector(doc)
            .OfClass(typeof(WallType))
            .Cast<WallType>()
            .FirstOrDefault(w => w.Kind == WallKind.Basic && string.Equals(w.Name, typeName, StringComparison.OrdinalIgnoreCase));
        if (existing != null) return existing;

        var template = new FilteredElementCollector(doc)
            .OfClass(typeof(WallType))
            .Cast<WallType>()
            .FirstOrDefault(w => w.Kind == WallKind.Basic);
        if (template == null) return null;

        if (template.Duplicate(typeName) is not WallType finishType) return null;

        var matId = ElementId.InvalidElementId;
        if (!string.IsNullOrWhiteSpace(materialName))
        {
            var mat = new FilteredElementCollector(doc)
                .OfClass(typeof(Material))
                .Cast<Material>()
                .FirstOrDefault(m => string.Equals(m.Name, materialName.Trim(), StringComparison.OrdinalIgnoreCase))
                ?? new FilteredElementCollector(doc)
                    .OfClass(typeof(Material))
                    .Cast<Material>()
                    .FirstOrDefault(m => m.Name.IndexOf(materialName.Trim(), StringComparison.OrdinalIgnoreCase) >= 0);
            if (mat != null) matId = mat.Id;
        }

        var cs = CompoundStructure.CreateSimpleCompoundStructure(new List<CompoundStructureLayer>
        {
            new(thicknessFeet, MaterialFunctionAssignment.Finish1, matId)
        });
        finishType.SetCompoundStructure(cs);
        return finishType;
    }
}
