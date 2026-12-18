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

public sealed class CreateLinePatternTool : IMcpRevitTool, IMcpRevitSemanticValidator
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.CreateLinePatternToolId; public string Description => McpProtocol.CreateLinePatternDescription;
    public BridgeResponse Execute(UIApplication app, BridgeRequest request)
    {
        var doc = app.ActiveUIDocument?.Document;
        if (doc == null) return RevitInspectionTools.NoDocument(Id);
        var a = JsonSerializer.Deserialize<CreateLinePatternArguments>(request.ArgumentsJson, Options) ?? new CreateLinePatternArguments();
        if (string.IsNullOrWhiteSpace(a.Name) || a.Segments.Length == 0) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "name and at least one segment are required.");
        var existing = new FilteredElementCollector(doc).OfClass(typeof(LinePatternElement)).Cast<LinePatternElement>().FirstOrDefault(x => string.Equals(x.Name, a.Name, StringComparison.OrdinalIgnoreCase));
        if (existing != null && !a.Overwrite) return BridgeResponse.Failure(Id, "ALREADY_EXISTS", $"Line pattern '{a.Name}' already exists.");
        using var transaction = new Transaction(doc, "Modularis MCP - Create Line Pattern");
        transaction.Start();
        if (existing != null) doc.Delete(existing.Id);
        var pattern = new LinePattern(a.Name);
        pattern.SetSegments(a.Segments.Select(s => new LinePatternSegment(ParseSegmentType(s.Type), s.LengthMm / 304.8)).ToList());
        var created = LinePatternElement.Create(doc, pattern);
        transaction.Commit();
        return RevitInspectionTools.Success(Id, $"Line pattern '{created.Name}' created.", new { id = ElementIdCompat.ToInt64(created.Id), name = created.Name, segmentCount = a.Segments.Length });
    }
    private static Autodesk.Revit.DB.LinePatternSegmentType ParseSegmentType(string value) => value.Equals("Dot", StringComparison.OrdinalIgnoreCase) ? Autodesk.Revit.DB.LinePatternSegmentType.Dot : value.Equals("Space", StringComparison.OrdinalIgnoreCase) ? Autodesk.Revit.DB.LinePatternSegmentType.Space : Autodesk.Revit.DB.LinePatternSegmentType.Dash;
    public IReadOnlyList<ValidationCheckResult> Validate(UIApplication app, BridgeRequest request, BridgeResponse response) { var a = JsonSerializer.Deserialize<CreateLinePatternArguments>(request.ArgumentsJson, Options) ?? new CreateLinePatternArguments(); return RevitElementPostconditions.CreatedElements(app.ActiveUIDocument?.Document, response, typeof(LinePatternElement), expectedName: a.Name); }
}
