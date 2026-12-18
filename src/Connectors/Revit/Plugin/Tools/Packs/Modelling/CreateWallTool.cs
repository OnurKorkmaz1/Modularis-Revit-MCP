using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

/// <summary>Creates straight or curved walls from segments (millimetres) on a level with a given wall type.</summary>
public sealed class CreateWallTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.CreateWallToolId;
    public string Description => McpProtocol.CreateWallDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = RevitInspectionTools.GetDocument(application, Id);
        if (document == null) return RevitInspectionTools.NoDocument(Id);
        var a = JsonSerializer.Deserialize<CreateWallArguments>(request.ArgumentsJson, JsonOptions) ?? new CreateWallArguments();
        if (a.Segments == null || a.Segments.Count == 0)
            return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "segments must contain at least one line.");
        if (a.Segments.Count > 500)
            return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "At most 500 segments per call.");

        var level = a.LevelId.HasValue
            ? document.GetElement(ElementIdCompat.FromInt64(a.LevelId.Value)) as Level
            : new FilteredElementCollector(document).OfClass(typeof(Level)).Cast<Level>()
                .FirstOrDefault(l => !string.IsNullOrWhiteSpace(a.LevelName) && string.Equals(l.Name, a.LevelName, StringComparison.OrdinalIgnoreCase));
        if (level == null) return BridgeResponse.Failure(Id, "LEVEL_NOT_FOUND", "Provide a valid levelId or levelName.");

        var wallTypes = new FilteredElementCollector(document).OfClass(typeof(WallType)).Cast<WallType>().ToList();
        var wallType = a.WallTypeId.HasValue
            ? document.GetElement(ElementIdCompat.FromInt64(a.WallTypeId.Value)) as WallType
            : wallTypes.FirstOrDefault(t => !string.IsNullOrWhiteSpace(a.WallTypeName) && string.Equals(t.Name, a.WallTypeName, StringComparison.OrdinalIgnoreCase));
        if (wallType == null)
            return BridgeResponse.Failure(Id, "TYPE_NOT_FOUND", "Provide a valid wallTypeId or wallTypeName. Available: " + string.Join(", ", wallTypes.Select(t => t.Name).Take(30)));

        var lines = new List<Curve>();
        foreach (var s in a.Segments)
        {
            var start = new XYZ(Mm(s.StartXMm), Mm(s.StartYMm), 0);
            var end = new XYZ(Mm(s.EndXMm), Mm(s.EndYMm), 0);
            if (start.DistanceTo(end) < document.Application.ShortCurveTolerance)
                return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "A segment is shorter than Revit's short curve tolerance.");
            if (s.MidXMm.HasValue && s.MidYMm.HasValue)
            {
                var mid = new XYZ(Mm(s.MidXMm.Value), Mm(s.MidYMm.Value), 0);
                try { lines.Add(Arc.Create(start, end, mid)); }
                catch (Exception exception)
                {
                    return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "A curved segment is invalid (start, mid and end must not be collinear): " + exception.Message);
                }
            }
            else lines.Add(Line.CreateBound(start, end));
        }

        var height = Mm(a.HeightMm > 0 ? a.HeightMm : 3000);
        var offset = Mm(a.BaseOffsetMm);
        if (a.DryRun)
            return RevitInspectionTools.Success(Id, $"Would create {lines.Count} wall(s) of type '{wallType.Name}' on level '{level.Name}'.",
                new { count = lines.Count, wallType = wallType.Name, level = level.Name, heightMm = height * 304.8 });

        var created = new List<long>();
        using var transaction = new Transaction(document, "Modularis MCP - Create Wall");
        transaction.Start();
        try
        {
            foreach (var line in lines)
            {
                var wall = Wall.Create(document, line, wallType.Id, level.Id, height, offset, a.Flip, a.Structural);
                created.Add(ElementIdCompat.ToInt64(wall.Id));
            }
            transaction.Commit();
        }
        catch (Exception exception)
        {
            transaction.RollBack();
            return BridgeResponse.Failure(Id, "CREATE_FAILED", "Revit could not create the walls: " + exception.Message);
        }
        return RevitInspectionTools.Success(Id, $"Created {created.Count} wall(s).", new { count = created.Count, elementIds = created, wallType = wallType.Name, level = level.Name });
    }

    private static double Mm(double value) => UnitCompat.FromMillimetersToInternalLength(value);
}
