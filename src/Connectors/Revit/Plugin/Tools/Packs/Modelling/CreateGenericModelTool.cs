using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

/// <summary>Creates a DirectShape (Generic Models by default) by extruding a closed plan polygon (millimetres) upwards.</summary>
public sealed class CreateGenericModelTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.CreateGenericModelToolId;
    public string Description => McpProtocol.CreateGenericModelDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = RevitInspectionTools.GetDocument(application, Id);
        if (document == null) return RevitInspectionTools.NoDocument(Id);
        var a = JsonSerializer.Deserialize<CreateGenericModelArguments>(request.ArgumentsJson, JsonOptions) ?? new CreateGenericModelArguments();
        if (a.Profile == null || a.Profile.Count < 3)
            return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "profile needs at least 3 points (closed automatically).");
        if (a.HeightMm <= 0) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "heightMm must be greater than 0.");

        var category = ElementIdCompat.FromBuiltInCategory(BuiltInCategory.OST_GenericModel);
        if (!string.IsNullOrWhiteSpace(a.Category) && Enum.TryParse<BuiltInCategory>(a.Category, true, out var bic)) category = ElementIdCompat.FromBuiltInCategory(bic);

        var z = Mm(a.BaseZMm);
        var points = a.Profile.Select(p => new XYZ(Mm(p.XMm), Mm(p.YMm), z)).ToList();
        var loop = new CurveLoop();
        try
        {
            for (var i = 0; i < points.Count; i++)
                loop.Append(Line.CreateBound(points[i], points[(i + 1) % points.Count]));
        }
        catch (Exception exception)
        {
            return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "The profile is not a valid closed polygon: " + exception.Message);
        }

        Solid solid;
        try { solid = GeometryCreationUtilities.CreateExtrusionGeometry(new List<CurveLoop> { loop }, XYZ.BasisZ, Mm(a.HeightMm)); }
        catch (Exception exception) { return BridgeResponse.Failure(Id, "GEOMETRY_FAILED", "Could not extrude the profile: " + exception.Message); }

        if (a.DryRun)
            return RevitInspectionTools.Success(Id, "Would create one DirectShape.", new { volumeM3 = solid.Volume * 0.0283168466, points = points.Count });

        using var transaction = new Transaction(document, "Modularis MCP - Create Generic Model");
        transaction.Start();
        try
        {
            var shape = DirectShape.CreateElement(document, category);
            shape.SetShape(new List<GeometryObject> { solid });
            if (!string.IsNullOrWhiteSpace(a.Name)) shape.Name = a.Name;
            transaction.Commit();
            return RevitInspectionTools.Success(Id, "Created a DirectShape.", new { elementId = ElementIdCompat.ToInt64(shape.Id), name = shape.Name, volumeM3 = solid.Volume * 0.0283168466 });
        }
        catch (Exception exception)
        {
            transaction.RollBack();
            return BridgeResponse.Failure(Id, "CREATE_FAILED", "Revit could not create the shape: " + exception.Message);
        }
    }

    private static double Mm(double value) => UnitCompat.FromMillimetersToInternalLength(value);
}
