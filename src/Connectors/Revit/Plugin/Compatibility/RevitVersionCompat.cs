namespace Modularis.Revit.Mcp.Compatibility;

public static class RevitVersionCompat
{
#if REVIT2027
    public const int MajorVersion = 2027;
#elif REVIT2026
    public const int MajorVersion = 2026;
#elif REVIT2025
    public const int MajorVersion = 2025;
#else
    public const int MajorVersion = 0;
#endif
}
