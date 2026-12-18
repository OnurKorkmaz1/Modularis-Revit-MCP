using Autodesk.Revit.DB;

namespace Modularis.Revit.Mcp.Compatibility;

public static class ElementIdCompat
{
    public static long ToInt64(ElementId elementId)
    {
#if REVIT2025_OR_GREATER
        return elementId.Value;
#else
#pragma warning disable CS0618
        return elementId.IntegerValue;
#pragma warning restore CS0618
#endif
    }

    public static int ToInt32(ElementId elementId)
    {
        return checked((int)ToInt64(elementId));
    }

    public static ElementId FromInt64(long value)
    {
#if REVIT2025_OR_GREATER
        return new ElementId(value);
#else
#pragma warning disable CS0618
        return new ElementId(checked((int)value));
#pragma warning restore CS0618
#endif
    }

    public static ElementId FromInt32(int value)
    {
        return FromInt64(value);
    }

    public static ElementId FromBuiltInCategory(BuiltInCategory builtInCategory)
    {
        return FromInt64((int)builtInCategory);
    }

    public static bool HasSameValue(ElementId first, ElementId second)
    {
        return ToInt64(first) == ToInt64(second);
    }
}
