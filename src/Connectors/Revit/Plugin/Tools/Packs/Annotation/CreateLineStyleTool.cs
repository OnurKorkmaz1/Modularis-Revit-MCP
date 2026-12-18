using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Modularis.MCP.Validation;
using Modularis.Revit.Mcp.Validation;

namespace Modularis.Revit.Mcp.Tools;

public sealed class CreateLineStyleTool : IMcpRevitTool, IMcpRevitSemanticValidator
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.CreateLineStyleToolId; public string Description => McpProtocol.CreateLineStyleDescription;
    public BridgeResponse Execute(UIApplication app, BridgeRequest request)
    {
        var doc = app.ActiveUIDocument?.Document;
        if (doc == null) return RevitInspectionTools.NoDocument(Id);
        var a = JsonSerializer.Deserialize<CreateLineStyleArguments>(request.ArgumentsJson, Options) ?? new CreateLineStyleArguments();
        if (string.IsNullOrWhiteSpace(a.Name)) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "name is required.");
        var parent = Category.GetCategory(doc, BuiltInCategory.OST_Lines);
        var style = parent?.SubCategories.Cast<Category>().FirstOrDefault(x => string.Equals(x.Name, a.Name, StringComparison.OrdinalIgnoreCase));
        using var transaction = new Transaction(doc, "Modularis MCP - Create Line Style");
        transaction.Start();
        if (style == null) style = doc.Settings.Categories.NewSubcategory(parent!, a.Name);
        style.LineColor = ParseColor(a.Color);
        style.SetLineWeight(Math.Clamp(a.Weight, 1, 16), GraphicsStyleType.Projection);
        if (!string.IsNullOrWhiteSpace(a.Pattern))
        {
            var pattern = new FilteredElementCollector(doc).OfClass(typeof(LinePatternElement)).Cast<LinePatternElement>().FirstOrDefault(x => string.Equals(x.Name, a.Pattern, StringComparison.OrdinalIgnoreCase));
            if (pattern != null) style.SetLinePatternId(pattern.Id, GraphicsStyleType.Projection);
        }
        transaction.Commit();
        var graphics = style.GetGraphicsStyle(GraphicsStyleType.Projection);
        return RevitInspectionTools.Success(Id, $"Line style '{style.Name}' created or updated.", new { id = ElementIdCompat.ToInt64(graphics.Id), name = style.Name });
    }
    private static Color ParseColor(string value)
    {
        var hex = value.Trim().TrimStart('#');
        if (hex.Length != 6 || !int.TryParse(hex, System.Globalization.NumberStyles.HexNumber, null, out var rgb)) return new Color(0, 0, 0);
        return new Color((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
    }
    public IReadOnlyList<ValidationCheckResult> Validate(UIApplication app, BridgeRequest request, BridgeResponse response) { var a = JsonSerializer.Deserialize<CreateLineStyleArguments>(request.ArgumentsJson, Options) ?? new CreateLineStyleArguments(); return RevitElementPostconditions.CreatedElements(app.ActiveUIDocument?.Document, response, typeof(GraphicsStyle), expectedName: a.Name); }
}
