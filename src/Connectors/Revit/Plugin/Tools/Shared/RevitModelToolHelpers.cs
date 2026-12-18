using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;
using Autodesk.Revit.DB.Mechanical;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Modularis.Revit.Mcp.Tools;

internal static class RevitModelToolHelpers
{
    public static object DescribeElement(Document document, Element element)
    {
        var type = element.GetTypeId() is var typeId && typeId != ElementId.InvalidElementId
            ? document.GetElement(typeId)
            : null;
        var taggedIds = GetTaggedElementIds(element);
        var taggedElement = taggedIds.Length == 1 ? document.GetElement(ElementIdCompat.FromInt64(taggedIds[0])) : null;

        return new
        {
            id = ElementIdCompat.ToInt64(element.Id),
            uniqueId = element.UniqueId,
            category = element.Category?.Name,
            name = element.Name,
            familyName = GetFamilyName(element),
            typeName = type?.Name,
            typeId = type == null ? (long?)null : ElementIdCompat.ToInt64(type.Id),
            levelId = GetLevelId(element),
            taggedElementIds = taggedIds.Length > 0 ? taggedIds : null,
            taggedElementName = taggedElement?.Name
        };
    }

    private static long[] GetTaggedElementIds(Element element)
    {
        try
        {
            if (element is RoomTag rt && rt.Room != null) return new[] { ElementIdCompat.ToInt64(rt.Room.Id) };
            if (element is AreaTag at && at.Area != null) return new[] { ElementIdCompat.ToInt64(at.Area.Id) };
            if (element is SpaceTag st && st.Space != null) return new[] { ElementIdCompat.ToInt64(st.Space.Id) };
            if (element is IndependentTag it) return it.GetTaggedLocalElementIds().Select(ElementIdCompat.ToInt64).ToArray();
        }
        catch
        {
        }
        return Array.Empty<long>();
    }

    public static string? GetFamilyName(Element element)
    {
        if (element is FamilyInstance familyInstance)
            return familyInstance.Symbol?.FamilyName;

        return element.get_Parameter(BuiltInParameter.ELEM_FAMILY_PARAM)?.AsValueString();
    }

    public static long? GetLevelId(Element element)
    {
        try
        {
            var levelId = element.LevelId;
            return levelId == ElementId.InvalidElementId ? null : ElementIdCompat.ToInt64(levelId);
        }
        catch
        {
            return null;
        }
    }

    public static object DescribeParameter(Parameter parameter)
    {
        var value = parameter.StorageType switch
        {
            StorageType.String => (object?)parameter.AsString(),
            StorageType.Integer => parameter.AsInteger(),
            StorageType.Double => parameter.AsDouble(),
            StorageType.ElementId => ElementIdCompat.ToInt64(parameter.AsElementId()),
            _ => null
        };

        return new
        {
            name = parameter.Definition?.Name,
            storageType = parameter.StorageType.ToString(),
            isReadOnly = parameter.IsReadOnly,
            value,
            displayValue = parameter.AsValueString()
        };
    }

    public static string? GetParameterDisplayValue(Element element, string parameterName)
    {
        foreach (Parameter parameter in element.Parameters)
        {
            if (string.Equals(parameter.Definition?.Name, parameterName, StringComparison.OrdinalIgnoreCase))
                return parameter.AsValueString() ?? parameter.AsString();
        }

        return null;
    }

    public static bool Matches(Element element, string? category, string? family, string? type,
        string? parameterName, string? parameterValue, string? name)
    {
        if (!string.IsNullOrWhiteSpace(category) &&
            !string.Equals(element.Category?.Name, category, StringComparison.OrdinalIgnoreCase))
            return false;

        var familyName = GetFamilyName(element);
        var typeElement = element.Document.GetElement(element.GetTypeId());
        if (!string.IsNullOrWhiteSpace(family) && !Contains(familyName, family)) return false;
        if (!string.IsNullOrWhiteSpace(type) && !Contains(typeElement?.Name, type)) return false;
        if (!string.IsNullOrWhiteSpace(name) && !Contains(element.Name, name)) return false;

        if (!string.IsNullOrWhiteSpace(parameterName))
        {
            var parameterText = GetParameterDisplayValue(element, parameterName);
            if (parameterText == null ||
                (!string.IsNullOrWhiteSpace(parameterValue) && !Contains(parameterText, parameterValue)))
                return false;
        }

        return true;
    }

    public static long[] GetElementIds(System.Collections.Generic.IEnumerable<long>? ids) =>
        (ids ?? Array.Empty<long>()).Distinct().ToArray();

    private static bool Contains(string? value, string search) =>
        value?.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;
}
