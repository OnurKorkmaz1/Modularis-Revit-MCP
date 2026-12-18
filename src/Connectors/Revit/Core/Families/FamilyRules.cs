using System;
using System.Globalization;

namespace Modularis.Revit.Mcp.Core.Families;

public static class Units
{
    public const double FeetToMm = 304.8;
    public const double SqFeetToSqM = 0.09290304;

    public static double MmToFeet(double mm) => mm / FeetToMm;
    public static double FeetToMillimetres(double feet) => feet * FeetToMm;
}

/// <summary>Name rules Revit applies to families, types and materials.</summary>
public static class FamilyNameRules
{
    public const string InvalidCharacters = "\\:{}[]|;<>?`~";

    /// <summary>Null when the name is acceptable; otherwise the reason it is not.</summary>
    public static string? Validate(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "A name is required.";
        if (name!.Trim().Length != name.Length) return "The name must not start or end with spaces.";
        if (name.IndexOfAny(InvalidCharacters.ToCharArray()) >= 0) return $"The name contains a character Revit does not allow ({InvalidCharacters}).";
        return null;
    }
}

/// <summary>Hex colour codes (#RRGGBB) used by the material and line-style tools.</summary>
public static class ColorCode
{
    public static bool TryParse(string? text, out byte red, out byte green, out byte blue)
    {
        red = green = blue = 0;
        var value = (text ?? string.Empty).Trim().TrimStart('#');
        if (value.Length != 6 || !int.TryParse(value, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var rgb)) return false;
        red = (byte)((rgb >> 16) & 0xFF);
        green = (byte)((rgb >> 8) & 0xFF);
        blue = (byte)(rgb & 0xFF);
        return true;
    }
}

/// <summary>Limits and argument rules of batch_process_families, kept here so they can be tested without Revit.</summary>
public static class FamilyBatchRules
{
    public const int MaxFamilies = 50;

    public static string? ValidateThen(string? then)
    {
        var value = (then ?? "none").Trim().ToLowerInvariant();
        return value is "none" or "save" ? null : "then must be none or save (load into the project is a separate family_library call).";
    }

    public static string? ValidateCount(int families) =>
        families == 0 ? "Provide paths (.rfa files) and/or familySessionIds." :
        families > MaxFamilies ? $"At most {MaxFamilies} families per batch." : null;
}
