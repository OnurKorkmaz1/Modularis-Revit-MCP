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

public sealed class CreateTextStyleTool : IMcpRevitTool, IMcpRevitSemanticValidator
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.CreateTextStyleToolId; public string Description => McpProtocol.CreateTextStyleDescription;
    public BridgeResponse Execute(UIApplication app, BridgeRequest request)
    {
        var doc = app.ActiveUIDocument?.Document;
        if (doc == null) return RevitInspectionTools.NoDocument(Id);
        var a = JsonSerializer.Deserialize<CreateTextStyleArguments>(request.ArgumentsJson, Options) ?? new CreateTextStyleArguments();
        if (string.IsNullOrWhiteSpace(a.Name)) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "name is required.");
        var baseType = a.BaseTypeId.HasValue ? doc.GetElement(ElementIdCompat.FromInt64(a.BaseTypeId.Value)) as TextNoteType : new FilteredElementCollector(doc).OfClass(typeof(TextNoteType)).Cast<TextNoteType>().FirstOrDefault();
        if (baseType == null) return BridgeResponse.Failure(Id, "TYPE_NOT_FOUND", "No base text note type was found.");
        using var transaction = new Transaction(doc, "Modularis MCP - Create Text Style");
        transaction.Start();
        var created = baseType.Duplicate(a.Name) as TextNoteType;
        if (created == null) { transaction.RollBack(); return BridgeResponse.Failure(Id, "CREATE_FAILED", "The text note type could not be duplicated."); }
        SetDouble(created, "Text Size", a.SizeMm, 304.8);
        SetString(created, "Text Font", a.Font);
        transaction.Commit();
        return RevitInspectionTools.Success(Id, $"Text style '{created.Name}' created.", new { id = ElementIdCompat.ToInt64(created.Id), name = created.Name });
    }
    private static void SetDouble(Element element, string name, double? millimetres, double divisor) { if (millimetres.HasValue) element.LookupParameter(name)?.Set(millimetres.Value / divisor); }
    private static void SetString(Element element, string name, string? value) { if (!string.IsNullOrWhiteSpace(value)) element.LookupParameter(name)?.Set(value); }
    public IReadOnlyList<ValidationCheckResult> Validate(UIApplication app, BridgeRequest request, BridgeResponse response) { var a = JsonSerializer.Deserialize<CreateTextStyleArguments>(request.ArgumentsJson, Options) ?? new CreateTextStyleArguments(); return RevitElementPostconditions.CreatedElements(app.ActiveUIDocument?.Document, response, typeof(TextNoteType), expectedName: a.Name); }
}
