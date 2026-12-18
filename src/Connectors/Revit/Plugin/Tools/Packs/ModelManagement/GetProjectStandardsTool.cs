using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using Modularis.Revit.Mcp.Context;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

public sealed class GetProjectStandardsTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.GetProjectStandardsToolId;
    public string Description => McpProtocol.GetProjectStandardsDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = application.ActiveUIDocument?.Document;
        if (document == null) return RevitInspectionTools.NoDocument(Id);
        var arguments = JsonSerializer.Deserialize<GetProjectStandardsArguments>(request.ArgumentsJson, JsonOptions) ?? new GetProjectStandardsArguments();
        var limit = Math.Clamp(arguments.LimitPerSection, 0, 500);

        var viewTemplates = new FilteredElementCollector(document).OfClass(typeof(View)).Cast<View>()
            .Where(view => view.IsTemplate).OrderBy(view => view.Name).Take(limit)
            .Select(view => new { id = ElementIdCompat.ToInt64(view.Id), view.Name, viewType = view.ViewType.ToString() }).ToArray();

        var textStyles = new FilteredElementCollector(document).OfClass(typeof(TextNoteType)).Cast<TextNoteType>()
            .OrderBy(type => type.Name).Take(limit)
            .Select(type => new { id = ElementIdCompat.ToInt64(type.Id), type.Name, familyName = type.FamilyName }).ToArray();

        var dimensionStyles = new FilteredElementCollector(document).OfClass(typeof(DimensionType)).Cast<DimensionType>()
            .OrderBy(type => type.Name).Take(limit)
            .Select(type => new { id = ElementIdCompat.ToInt64(type.Id), type.Name, familyName = type.FamilyName, styleType = type.StyleType.ToString() }).ToArray();

        var lineParent = Category.GetCategory(document, BuiltInCategory.OST_Lines);
        var lineStyles = lineParent?.SubCategories.Cast<Category>().OrderBy(category => category.Name).Take(limit)
            .Select(category => new LineStyleInfo(ElementIdCompat.ToInt64(category.Id), category.Name)).ToArray()
            ?? Array.Empty<LineStyleInfo>();

        var bindings = ReadParameterBindings(document, limit);
        var titleBlocks = new FilteredElementCollector(document).OfCategory(BuiltInCategory.OST_TitleBlocks)
            .WhereElementIsElementType().OfType<FamilySymbol>().OrderBy(symbol => symbol.FamilyName).ThenBy(symbol => symbol.Name).Take(limit)
            .Select(symbol => new { id = ElementIdCompat.ToInt64(symbol.Id), family = symbol.FamilyName, type = symbol.Name }).ToArray();

        var filters = new FilteredElementCollector(document).OfClass(typeof(ParameterFilterElement)).Cast<ParameterFilterElement>()
            .OrderBy(filter => filter.Name).Take(limit)
            .Select(filter => new { id = ElementIdCompat.ToInt64(filter.Id), filter.Name, categoryIds = filter.GetCategories().Select(ElementIdCompat.ToInt64).ToArray() }).ToArray();

        var familyUsage = arguments.IncludeFamilyUsage
            ? new FilteredElementCollector(document).OfClass(typeof(FamilyInstance)).Cast<FamilyInstance>()
                .Where(instance => instance.Symbol != null)
                .GroupBy(instance => new { category = instance.Category?.Name ?? string.Empty, family = instance.Symbol.FamilyName, type = instance.Symbol.Name })
                .Select(group => new FamilyUsage(group.Key.category, group.Key.family, group.Key.type, group.Count()))
                .OrderByDescending(item => item.Count).ThenBy(item => item.Family).Take(limit).ToArray()
            : Array.Empty<FamilyUsage>();

        var revision = McpContextRevisionTracker.Current.GetRevision(document);
        var data = new
        {
            schemaVersion = 1,
            capturedUtc = DateTime.UtcNow,
            modelRevision = revision,
            project = new { document.Title, document.IsFamilyDocument, document.IsWorkshared },
            limits = new { perSection = limit },
            counts = new
            {
                viewTemplates = viewTemplates.Length,
                textStyles = textStyles.Length,
                dimensionStyles = dimensionStyles.Length,
                lineStyles = lineStyles.Length,
                parameterBindings = bindings.Length,
                titleBlocks = titleBlocks.Length,
                filters = filters.Length,
                familyUsage = familyUsage.Length
            },
            viewTemplates,
            annotationStyles = new { text = textStyles, dimensions = dimensionStyles },
            lineStyles,
            parameterBindings = bindings,
            titleBlocks,
            filters,
            familyUsage
        };

        return RevitInspectionTools.Success(Id, "Captured project standards context.", data);
    }

    private static ParameterBindingInfo[] ReadParameterBindings(Document document, int limit)
    {
        var items = new List<ParameterBindingInfo>();
        var iterator = document.ParameterBindings.ForwardIterator();
        iterator.Reset();
        while (iterator.MoveNext() && items.Count < limit)
        {
            if (iterator.Key is not Definition definition || iterator.Current is not ElementBinding binding) continue;
            var source = definition is ExternalDefinition ? "Shared" : "Project";
            var categories = binding.Categories.Cast<Category>().Select(category => category.Name).OrderBy(name => name).ToArray();
            items.Add(new ParameterBindingInfo(definition.Name, source, binding is InstanceBinding ? "Instance" : "Type", categories));
        }
        return items.OrderBy(item => item.Name).ToArray();
    }


    private sealed record ParameterBindingInfo(string Name, string Source, string Binding, string[] Categories);
    private sealed record FamilyUsage(string Category, string Family, string Type, int Count);
    private sealed record LineStyleInfo(long Id, string Name);
}
