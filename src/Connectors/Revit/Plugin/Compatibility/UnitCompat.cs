using Autodesk.Revit.DB;

namespace Modularis.Revit.Mcp.Compatibility;

public static class UnitCompat
{
    public static double FromInternalLengthToMillimeters(double internalLength)
    {
        return UnitUtils.ConvertFromInternalUnits(internalLength, UnitTypeId.Millimeters);
    }

    public static double FromMillimetersToInternalLength(double millimeters)
    {
        return UnitUtils.ConvertToInternalUnits(millimeters, UnitTypeId.Millimeters);
    }
}
