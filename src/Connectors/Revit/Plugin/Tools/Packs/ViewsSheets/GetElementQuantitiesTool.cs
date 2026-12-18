using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Compatibility;
using Modularis.Revit.Mcp.Contracts;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

public sealed class GetElementQuantitiesTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.GetElementQuantitiesToolId;
    public string Description => McpProtocol.GetElementQuantitiesDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var uidocument = application.ActiveUIDocument;
        if (uidocument == null) return RevitInspectionTools.NoDocument(Id);
        var document = uidocument.Document;
        if (document.IsFamilyDocument) return BridgeResponse.Failure(Id, "ACTIVE_DOCUMENT_IS_FAMILY", "This tool works on the active project.");
        var args = JsonSerializer.Deserialize<GetElementQuantitiesArguments>(string.IsNullOrWhiteSpace(request.ArgumentsJson) ? "{}" : request.ArgumentsJson, JsonOptions) ?? new GetElementQuantitiesArguments();
        var ids = (args.ElementIds ?? Array.Empty<long>()).Distinct().ToArray();
        if (ids.Length == 0) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "elementIds is required.");
        if (ids.Length > 200) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "At most 200 elements per call.");
        const double CubicFeetToCubicMeters = 0.0283168466;
        var totals = new Dictionary<string, (double Area, double Volume, double PaintArea)>(StringComparer.OrdinalIgnoreCase);
        var rows = new List<object>();
        var missing = new List<long>();
        foreach (var id in ids)
        {
            var element = document.GetElement(ElementIdCompat.FromInt64(id));
            if (element == null) { missing.Add(id); continue; }
            var perMaterial = new Dictionary<string, (double Area, double Volume, double PaintArea)>(StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (var materialId in element.GetMaterialIds(false))
                {
                    var name = document.GetElement(materialId) is Material m ? m.Name : "(no material)";
                    perMaterial.TryGetValue(name, out var c);
                    perMaterial[name] = (c.Area + element.GetMaterialArea(materialId, false), c.Volume + element.GetMaterialVolume(materialId), c.PaintArea);
                }
                foreach (var materialId in element.GetMaterialIds(true))
                {
                    var name = document.GetElement(materialId) is Material m ? m.Name : "(no material)";
                    perMaterial.TryGetValue(name, out var c);
                    perMaterial[name] = (c.Area, c.Volume, c.PaintArea + element.GetMaterialArea(materialId, true));
                }
            }
            catch (Exception exception) { rows.Add(new { elementId = id, error = exception.Message }); continue; }
            foreach (var (name, value) in perMaterial)
            {
                totals.TryGetValue(name, out var c);
                totals[name] = (c.Area + value.Area, c.Volume + value.Volume, c.PaintArea + value.PaintArea);
            }
            rows.Add(new
            {
                elementId = id,
                category = element.Category?.Name,
                name = element.Name,
                materials = perMaterial.OrderBy(p => p.Key).Select(p => new
                {
                    material = p.Key,
                    areaM2 = Math.Round(p.Value.Area * ViewToolHelpers.SquareFeetToSquareMeters, 4),
                    volumeM3 = Math.Round(p.Value.Volume * CubicFeetToCubicMeters, 6),
                    paintAreaM2 = Math.Round(p.Value.PaintArea * ViewToolHelpers.SquareFeetToSquareMeters, 4)
                }).ToArray()
            });
        }
        var materialTotals = totals.OrderBy(p => p.Key).Select(p => new
        {
            material = p.Key,
            areaM2 = Math.Round(p.Value.Area * ViewToolHelpers.SquareFeetToSquareMeters, 4),
            volumeM3 = Math.Round(p.Value.Volume * CubicFeetToCubicMeters, 6),
            paintAreaM2 = Math.Round(p.Value.PaintArea * ViewToolHelpers.SquareFeetToSquareMeters, 4)
        }).ToArray();
        var warnings = new List<string>();
        if (missing.Count > 0) warnings.Add($"{missing.Count} element(s) were not found.");
        warnings.Add("areaM2 and volumeM3 are quantities of the element's own materials; paintAreaM2 is the area of faces painted with a material (what a face-painted family reports in schedules).");
        return RevitInspectionTools.Success(Id, $"Quantities for {rows.Count} element(s).", new { elementCount = rows.Count, totals = materialTotals, elements = rows, missingElementIds = missing.Count == 0 ? null : missing.ToArray() }, warnings);
    }
}
