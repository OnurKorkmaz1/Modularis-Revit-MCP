using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using Modularis.Revit.Mcp.Bridge;
using System.Globalization;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

public sealed class GetAnnotationsTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.GetAnnotationsToolId;
    public string Description => McpProtocol.GetAnnotationsDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var uidocument = application.ActiveUIDocument;
        var document = uidocument?.Document;
        if (document == null || uidocument == null) return RevitInspectionTools.NoDocument(Id);
        var arguments = JsonSerializer.Deserialize<GetAnnotationsArguments>(request.ArgumentsJson, JsonOptions) ?? new GetAnnotationsArguments();
        var view = arguments.ViewId.HasValue ? document.GetElement(ElementIdCompat.FromInt64(arguments.ViewId.Value)) as View : uidocument.ActiveView;
        if (view == null) return BridgeResponse.Failure(Id, "VIEW_NOT_FOUND", "The requested view was not found.");
        var annotations = new FilteredElementCollector(document, view.Id).WhereElementIsNotElementType().Where(element => element is Dimension or IndependentTag or TextNote).Take(Math.Clamp(arguments.Limit ?? 500, 1, 2000)).Select(element => new
        {
            element = RevitModelToolHelpers.DescribeElement(document, element),
            kind = element switch { Dimension => "Dimension", IndependentTag => "Tag", TextNote => "TextNote", _ => "Annotation" },
            text = GetAnnotationText(element)
        }).ToArray();
        return McpToolResponse.Success(Id, $"Returned {annotations.Length} annotation(s).", new { viewId = ElementIdCompat.ToInt64(view.Id), count = annotations.Length, annotations });
    }


    private static string? GetAnnotationText(Element element) => element switch
    {
        Dimension dimension => dimension.ValueString,
        IndependentTag tag => tag.TagText,
        TextNote note => note.Text,
        _ => null
    };
}
