using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Compatibility;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Execution;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

/// <summary>
/// delete_elements: generic element delete with a mandatory preview. The preview performs the delete inside a
/// transaction that is rolled back, so it reports exactly which elements (including dependents) would go.
/// A real delete must repeat that count in confirmDeleteCount and is refused when dependents would also be removed
/// unless allowDependents is set.
/// </summary>
public sealed class DeleteElementsTool : IMcpRevitTool, IMcpRevitApprovalDescriber
{
    private const int MaxElements = 50;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string Id => McpProtocol.DeleteElementsToolId;
    public string Description => McpProtocol.DeleteElementsDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = application.ActiveUIDocument?.Document;
        if (document == null) return RevitInspectionTools.NoDocument(Id);
        if (document.IsFamilyDocument) return BridgeResponse.Failure(Id, "ACTIVE_DOCUMENT_IS_FAMILY", "delete_elements works on the active project.");
        var args = JsonSerializer.Deserialize<DeleteElementsArguments>(string.IsNullOrWhiteSpace(request.ArgumentsJson) ? "{}" : request.ArgumentsJson, JsonOptions) ?? new DeleteElementsArguments();
        var ids = (args.ElementIds ?? Array.Empty<long>()).Distinct().ToArray();
        if (ids.Length == 0) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "elementIds is required.");
        if (ids.Length > MaxElements) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", $"At most {MaxElements} elements per call.");

        var requested = new List<Element>();
        var missing = new List<long>();
        foreach (var id in ids)
        {
            var element = document.GetElement(ElementIdCompat.FromInt64(id));
            if (element == null) missing.Add(id); else requested.Add(element);
        }
        if (requested.Count == 0) return BridgeResponse.Failure(Id, "ELEMENT_NOT_FOUND", "None of the elements exists.");

        var blocked = requested.Where(IsProtected).Select(e => new { id = ElementIdCompat.ToInt64(e.Id), category = e.Category?.Name, name = e.Name }).ToArray();
        if (blocked.Length > 0)
        {
            var response = BridgeResponse.Failure(Id, "PROTECTED_ELEMENT", "Levels, grids, views, sheets, project information and element types are not deleted by this tool.");
            response.Data = new { blocked };
            return response;
        }

        // Everything read from the requested elements is captured before the preview, because Delete invalidates the Element objects.
        var requestedIdList = requested.Select(e => e.Id).ToList();
        var requestedIds = new HashSet<long>(requestedIdList.Select(ElementIdCompat.ToInt64));
        var requestedDescriptions = requested.Select(e => RevitModelToolHelpers.DescribeElement(document, e)).ToArray();

        // Preview: delete, read the full set that goes, roll back.
        List<ElementId> all;
        using (var preview = new Transaction(document, "Modularis MCP - Delete preview"))
        {
            preview.Start();
            try { all = document.Delete(requestedIdList).ToList(); }
            catch (Exception exception)
            {
                preview.RollBack();
                return BridgeResponse.Failure(Id, "DELETE_NOT_POSSIBLE", exception.Message);
            }
            preview.RollBack();
        }
        var dependents = all.Where(id => !requestedIds.Contains(ElementIdCompat.ToInt64(id)))
            .Select(id => document.GetElement(id)).Where(e => e != null).ToList();
        var total = all.Count;

        var summary = new
        {
            requestedCount = requestedIdList.Count,
            totalDeleteCount = total,
            dependentCount = dependents.Count,
            missingElementIds = missing.Count == 0 ? null : missing.ToArray(),
            requested = requestedDescriptions,
            dependentsByCategory = dependents.GroupBy(e => e.Category?.Name ?? "(none)").OrderByDescending(g => g.Count()).Select(g => new { category = g.Key, count = g.Count() }).ToArray(),
            dependents = dependents.Take(50).Select(e => RevitModelToolHelpers.DescribeElement(document, e)).ToArray()
        };

        if (request.Execution.DryRun)
        {
            var warnings = new List<string> { $"A real delete needs confirmDeleteCount = {total}." };
            if (dependents.Count > 0) warnings.Add($"{dependents.Count} dependent element(s) would also be deleted; set allowDependents=true to accept that.");
            return RevitInspectionTools.Success(Id, $"Would delete {total} element(s), {requestedIdList.Count} requested.", new { dryRun = true, summary }, warnings);
        }

        if (args.ConfirmDeleteCount != total)
        {
            var response = BridgeResponse.Failure(Id, "CONFIRMATION_REQUIRED", $"confirmDeleteCount must equal the total delete count ({total}). Run dryRun first.");
            response.Data = new { summary };
            return response;
        }
        if (dependents.Count > 0 && !args.AllowDependents)
        {
            var response = BridgeResponse.Failure(Id, "DEPENDENTS_NOT_ALLOWED", $"{dependents.Count} dependent element(s) would also be deleted. Review the preview and set allowDependents=true to proceed.");
            response.Data = new { summary };
            return response;
        }

        using var transaction = new Transaction(document, "Modularis MCP - Delete elements");
        transaction.Start();
        ICollection<ElementId> deleted;
        try { deleted = document.Delete(requestedIdList); }
        catch (Exception exception)
        {
            transaction.RollBack();
            return BridgeResponse.Failure(Id, "DELETE_FAILED", exception.Message);
        }
        if (deleted.Count != total)
        {
            transaction.RollBack();
            return BridgeResponse.Failure(Id, "DELETE_MISMATCH", $"The delete removed {deleted.Count} element(s) but the preview reported {total}; nothing was changed.");
        }
        transaction.Commit();
        return RevitInspectionTools.Success(Id, $"Deleted {deleted.Count} element(s).", new { dryRun = false, deletedCount = deleted.Count, deletedIds = deleted.Take(500).Select(ElementIdCompat.ToInt64).ToArray(), summary });
    }

    public string DescribeForApproval(UIApplication application, BridgeRequest request)
    {
        var document = application.ActiveUIDocument?.Document;
        if (document == null) return "No active document.";
        var args = JsonSerializer.Deserialize<DeleteElementsArguments>(string.IsNullOrWhiteSpace(request.ArgumentsJson) ? "{}" : request.ArgumentsJson, JsonOptions) ?? new DeleteElementsArguments();
        var requested = (args.ElementIds ?? Array.Empty<long>()).Distinct()
            .Select(id => document.GetElement(ElementIdCompat.FromInt64(id))).Where(e => e != null).ToList();
        if (requested.Count == 0) return "None of the requested elements exists.";
        var requestedIds = requested.Select(e => e.Id).ToList();
        var requestedSet = new HashSet<long>(requestedIds.Select(ElementIdCompat.ToInt64));

        var byCategory = requested.GroupBy(e => e.Category?.Name ?? "(none)").OrderByDescending(g => g.Count()).Select(g => $"{g.Key} x{g.Count()}").ToList();

        // Delete invalidates Element objects, so only IDs are kept inside the rolled-back transaction and resolved afterwards.
        List<ElementId> all;
        using (var preview = new Transaction(document, "Modularis MCP - Approval preview"))
        {
            preview.Start();
            try { all = document.Delete(requestedIds).ToList(); }
            catch (Exception exception) { preview.RollBack(); return $"Delete is not possible: {exception.Message}"; }
            preview.RollBack();
        }
        var other = all.Where(id => !requestedSet.Contains(ElementIdCompat.ToInt64(id))).Select(id => document.GetElement(id)).Where(e => e != null).ToList();
        var dependents = other.Count;
        var dependentCategories = other.GroupBy(e => e.Category?.Name ?? "(none)").OrderByDescending(g => g.Count()).Take(6).Select(g => $"{g.Key} x{g.Count()}").ToList();
        var text = $"Delete {requested.Count} element(s): {string.Join(", ", byCategory)}.";
        text += dependents == 0
            ? "\nNo dependent elements are affected."
            : $"\n{dependents} dependent element(s) will also be deleted: {string.Join(", ", dependentCategories)}.";
        return text + "\n\nThis can be undone with Ctrl+Z in Revit.";
    }

    private static bool IsProtected(Element element) =>
        element is ElementType or Level or Grid or View or ProjectInfo;
}
