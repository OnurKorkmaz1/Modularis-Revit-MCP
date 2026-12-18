using Autodesk.Revit.DB;
using Modularis.Revit.Mcp.Compatibility;
using Modularis.Revit.Mcp.Contracts;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

internal static class FamilyToolSupport
{
    public const double FeetToMm = Modularis.Revit.Mcp.Core.Families.Units.FeetToMm;
    public const double SqFeetToSqM = Modularis.Revit.Mcp.Core.Families.Units.SqFeetToSqM;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static T Read<T>(BridgeRequest request) where T : new() =>
        JsonSerializer.Deserialize<T>(string.IsNullOrWhiteSpace(request.ArgumentsJson) ? "{}" : request.ArgumentsJson, Json) ?? new T();

    public static long IdOf(ElementId id) => ElementIdCompat.ToInt64(id);

    public static ElementId ElementIdFrom(long value) => ElementIdCompat.FromInt64(value);

    public static int Cap(int? value, int fallback, int max) => Math.Clamp(value ?? fallback, 1, max);

    public static BridgeResponse BadOperation(string tool, string? operation, params string[] valid) =>
        BridgeResponse.Failure(tool, "INVALID_OPERATION", $"operation '{operation}' is not supported. Use one of: {string.Join(", ", valid)}.");

    public static FamilySession? RequireSession(string tool, string? sessionId, out BridgeResponse? failure) =>
        RequireSession(tool, sessionId, allowOrphaned: false, out failure);

    public static FamilySession? RequireSession(string tool, string? sessionId, bool allowOrphaned, out BridgeResponse? failure)
    {
        failure = null;
        if (string.IsNullOrWhiteSpace(sessionId))
        {
            failure = BridgeResponse.Failure(tool, "INVALID_ARGUMENT", "familySessionId is required. Call family_session / open_family_session first.");
            return null;
        }
        var session = FamilySessionStore.Find(sessionId);
        if (session == null)
        {
            failure = BridgeResponse.Failure(tool, "FAMILY_SESSION_NOT_FOUND", $"Family session '{sessionId}' is not open (it may have been closed or Revit restarted). Open a new session.");
            return null;
        }
        if (session.OrphanReason != null && !allowOrphaned)
        {
            failure = BridgeResponse.Failure(tool, "FAMILY_SESSION_ORPHANED", $"{session.OrphanReason} Close this session with family_session close_family_session; its changes cannot be loaded back.");
            return null;
        }
        return session;
    }

    public static IEnumerable<T> Collect<T>(Document document) where T : Element =>
        new FilteredElementCollector(document).OfClass(typeof(T)).Cast<T>();

    public static int Count<T>(Document document) where T : Element =>
        new FilteredElementCollector(document).OfClass(typeof(T)).ToElementIds().Count;

    public static string? MaterialName(Document document, ElementId? id) =>
        id == null || id == ElementId.InvalidElementId ? null : (document.GetElement(id) as Material)?.Name;

    public static bool? ReadFlag(Element element, BuiltInParameter parameter)
    {
        var value = element.get_Parameter(parameter);
        return value == null ? (bool?)null : value.AsInteger() == 1;
    }

    public static string? DataType(FamilyParameter parameter)
    {
        try { return parameter.Definition.GetDataType().TypeId; }
        catch { return null; }
    }

    public static string? GroupType(FamilyParameter parameter)
    {
        try { return parameter.Definition.GetGroupTypeId().TypeId; }
        catch { return null; }
    }

    public static List<FamilyParameter> Parameters(Document familyDocument) =>
        familyDocument.FamilyManager.Parameters.Cast<FamilyParameter>()
            .Where(p => p.Definition != null)
            .OrderBy(p => p.Definition.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

    public static List<FamilyType> Types(Document familyDocument)
    {
        var list = new List<FamilyType>();
        foreach (FamilyType type in familyDocument.FamilyManager.Types) list.Add(type);
        return list;
    }

    /// <summary>Reads a type's value without touching FamilyManager.CurrentType.</summary>
    public static string? TypeValue(FamilyType type, FamilyParameter parameter)
    {
        try
        {
            switch (parameter.StorageType)
            {
                case StorageType.Double:
                    return type.AsValueString(parameter) ?? type.AsDouble(parameter)?.ToString("R", CultureInfo.InvariantCulture);
                case StorageType.Integer:
                    return type.AsValueString(parameter) ?? type.AsInteger(parameter)?.ToString(CultureInfo.InvariantCulture);
                case StorageType.String:
                    return type.AsString(parameter);
                case StorageType.ElementId:
                    return type.AsValueString(parameter) ?? (type.AsElementId(parameter) is { } id ? IdOf(id).ToString(CultureInfo.InvariantCulture) : null);
                default:
                    return null;
            }
        }
        catch
        {
            return null;
        }
    }

    public static object? BoxMm(BoundingBoxXYZ? box) => box == null ? null : new
    {
        min = new[] { Math.Round(box.Min.X * FeetToMm, 1), Math.Round(box.Min.Y * FeetToMm, 1), Math.Round(box.Min.Z * FeetToMm, 1) },
        max = new[] { Math.Round(box.Max.X * FeetToMm, 1), Math.Round(box.Max.Y * FeetToMm, 1), Math.Round(box.Max.Z * FeetToMm, 1) }
    };

    public static IEnumerable<Element> Forms(Document familyDocument) =>
        Collect<Extrusion>(familyDocument).Cast<Element>()
            .Concat(Collect<Blend>(familyDocument))
            .Concat(Collect<Revolution>(familyDocument))
            .Concat(Collect<Sweep>(familyDocument))
            .Concat(Collect<SweptBlend>(familyDocument))
            .Concat(Collect<FreeFormElement>(familyDocument))
            // Conceptual mass and adaptive component families hold their solids as Form elements.
            .Concat(Collect<Form>(familyDocument));

    public static object Describe(FamilySession session)
    {
        var document = session.Document;
        string? category = null;
        try { category = document.OwnerFamily?.FamilyCategory?.Name; } catch { }
        return new
        {
            familySessionId = session.Id,
            familyName = session.FamilyName,
            source = session.Source,
            familyId = session.FamilyId,
            path = session.Path,
            category,
            ownsDocument = session.OwnsDocument,
            familyRevision = session.FamilyRevision,
            openedUtc = session.OpenedUtc
        };
    }
}
