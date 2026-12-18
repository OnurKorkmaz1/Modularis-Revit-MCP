using Autodesk.Revit.DB;
using Modularis.Revit.Mcp.Compatibility;
using Modularis.Revit.Mcp.Contracts;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Modularis.Revit.Mcp.Tools;

internal sealed record FamilyActionResult(string Action, string? Name, string Status, string? Message);

/// <summary>Helpers shared by the family editing tools (family_parameters, family_types).</summary>
internal static class FamilyEditSupport
{
    public static bool IsDryRun(BridgeRequest request) => request.Execution.DryRun;

    /// <summary>
    /// Edits inside a family session do not touch the project, so the project guard does not apply.
    /// The session has its own revision: when the caller passes expectedFamilyRevision it must match.
    /// </summary>
    public static BridgeResponse? CheckRevision(string tool, FamilySession session, long? expected) =>
        expected.HasValue && expected.Value != session.FamilyRevision
            ? BridgeResponse.Failure(tool, "STALE_FAMILY_SESSION", $"familyRevision is {session.FamilyRevision} but expectedFamilyRevision is {expected.Value}; re-read the family before editing.")
            : null;

    public static FamilyParameter? FindParameter(FamilyManager manager, string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        var wanted = name.Trim();
        return manager.Parameters.Cast<FamilyParameter>()
            .FirstOrDefault(p => p.Definition != null && string.Equals(p.Definition.Name, wanted, StringComparison.Ordinal));
    }

    public static FamilyType? FindType(FamilyManager manager, string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        var wanted = name.Trim();
        foreach (FamilyType type in manager.Types)
            if (string.Equals(type.Name, wanted, StringComparison.Ordinal)) return type;
        return null;
    }

    /// <summary>
    /// Makes a type current. FamilyManager.CurrentType can throw (SEHException) in some Revit 2025 builds,
    /// so failure is reported instead of crashing the operation.
    /// </summary>
    public static bool TryUseType(FamilyManager manager, FamilyType type, out string? error)
    {
        error = null;
        try
        {
            if (manager.CurrentType != null && string.Equals(manager.CurrentType.Name, type.Name, StringComparison.Ordinal)) return true;
            manager.CurrentType = type;
            return true;
        }
        catch (Exception exception)
        {
            error = $"Could not make type '{type.Name}' current: {exception.Message} (FamilyManager.CurrentType is unreliable in some Revit 2025 builds).";
            return false;
        }
    }

    public static bool TrySetValue(Document familyDocument, FamilyParameter parameter, string? value, out string? error)
    {
        error = null;
        var manager = familyDocument.FamilyManager;
        try
        {
            switch (parameter.StorageType)
            {
                case StorageType.Double:
                    if (string.IsNullOrWhiteSpace(value)) { error = "A value is required."; return false; }
                    manager.SetValueString(parameter, value!);
                    return true;
                case StorageType.Integer:
                    if (TryParseBool(value, out var flag)) { manager.Set(parameter, flag ? 1 : 0); return true; }
                    if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number)) { manager.Set(parameter, number); return true; }
                    error = $"'{value}' is not an integer or yes/no value.";
                    return false;
                case StorageType.String:
                    manager.Set(parameter, value ?? string.Empty);
                    return true;
                case StorageType.ElementId:
                    if (string.IsNullOrWhiteSpace(value)) { manager.Set(parameter, ElementId.InvalidElementId); return true; }
                    if (long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var id)) { manager.Set(parameter, ElementIdCompat.FromInt64(id)); return true; }
                    var material = FamilyToolSupport.Collect<Material>(familyDocument)
                        .FirstOrDefault(m => string.Equals(m.Name, value!.Trim(), StringComparison.Ordinal));
                    if (material == null) { error = $"No material named '{value}' in the family; use its element ID or load the material first."; return false; }
                    manager.Set(parameter, material.Id);
                    return true;
                default:
                    error = $"Storage type {parameter.StorageType} is not supported.";
                    return false;
            }
        }
        catch (Exception exception)
        {
            error = exception.Message;
            return false;
        }
    }

    public static bool TryParseBool(string? value, out bool result)
    {
        result = false;
        switch ((value ?? string.Empty).Trim().ToLowerInvariant())
        {
            case "yes": case "true": result = true; return true;
            case "no": case "false": result = false; return true;
            default: return false;
        }
    }

    /// <summary>Copies type parameter values with their exact stored values (no display rounding).</summary>
    public static void CopyTypeValues(FamilyManager manager, FamilyType source, IEnumerable<FamilyParameter> parameters)
    {
        foreach (var parameter in parameters.Where(p => !p.IsInstance && !p.IsDeterminedByFormula && !p.IsReporting))
        {
            try
            {
                switch (parameter.StorageType)
                {
                    case StorageType.Double: { var v = source.AsDouble(parameter); if (v.HasValue) manager.Set(parameter, v.Value); break; }
                    case StorageType.Integer: { var v = source.AsInteger(parameter); if (v.HasValue) manager.Set(parameter, v.Value); break; }
                    case StorageType.String: { var v = source.AsString(parameter); if (v != null) manager.Set(parameter, v); break; }
                    case StorageType.ElementId: { var v = source.AsElementId(parameter); if (v != null) manager.Set(parameter, v); break; }
                }
            }
            catch
            {
                // A value that cannot be copied is left at its default; the caller reports the new type as created.
            }
        }
    }

    public static ForgeTypeId? ParseDataType(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var text = value.Trim();
        switch (text.ToLowerInvariant())
        {
            case "length": return SpecTypeId.Length;
            case "area": return SpecTypeId.Area;
            case "volume": return SpecTypeId.Volume;
            case "angle": return SpecTypeId.Angle;
            case "number": return SpecTypeId.Number;
            case "integer": return SpecTypeId.Int.Integer;
            case "text": return SpecTypeId.String.Text;
            case "url": return SpecTypeId.String.Url;
            case "yesno": return SpecTypeId.Boolean.YesNo;
            case "material": return SpecTypeId.Reference.Material;
        }
        return text.Contains(':') ? new ForgeTypeId(text) : null;
    }

    public static ForgeTypeId ParseGroup(string? value)
    {
        switch ((value ?? string.Empty).Trim().ToLowerInvariant())
        {
            case "identity": return GroupTypeId.IdentityData;
            case "dimensions": return GroupTypeId.Geometry;
            case "constraints": return GroupTypeId.Constraints;
            case "materials": return GroupTypeId.Materials;
            case "visibility": return GroupTypeId.Visibility;
            case "text": return GroupTypeId.Text;
            default: return GroupTypeId.Data;
        }
    }

    public static object Summarize(IEnumerable<FamilyActionResult> results) =>
        results.Select(r => new { action = r.Action, name = r.Name, status = r.Status, message = r.Message }).ToArray();
}
