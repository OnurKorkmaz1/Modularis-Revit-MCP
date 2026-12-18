using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using Modularis.Revit.Mcp.Context;
using System;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

public sealed class GetProjectContextTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.GetProjectContextToolId;
    public string Description => McpProtocol.GetProjectContextDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var uidocument = application.ActiveUIDocument;
        var document = uidocument?.Document;
        if (uidocument == null || document == null) return RevitInspectionTools.NoDocument(Id);

        var arguments = JsonSerializer.Deserialize<GetProjectContextArguments>(request.ArgumentsJson, JsonOptions) ?? new GetProjectContextArguments();
        var selectionLimit = Math.Clamp(arguments.SelectionLimit, 0, 200);
        var categoryLimit = Math.Clamp(arguments.CategoryLimit, 0, 100);
        var capturedUtc = DateTime.UtcNow;
        var modelRevision = McpContextRevisionTracker.Current.GetRevision(document);
        var documentId = McpDocumentIdentity.Create(document);
        var activeView = uidocument.ActiveView;
        var selectedIds = uidocument.Selection.GetElementIds().OrderBy(ElementIdCompat.ToInt64).ToArray();
        var selected = selectedIds.Take(selectionLimit)
            .Select(id => document.GetElement(id))
            .Where(element => element != null)
            .Select(element => RevitModelToolHelpers.DescribeElement(document, element!))
            .ToArray();

        var levels = new FilteredElementCollector(document).OfClass(typeof(Level)).Cast<Level>()
            .OrderBy(level => level.Elevation)
            .Select(level => new
            {
                id = ElementIdCompat.ToInt64(level.Id),
                level.Name,
                elevationInternal = level.Elevation
            }).ToArray();

        var links = new FilteredElementCollector(document).OfClass(typeof(RevitLinkInstance)).Cast<RevitLinkInstance>()
            .Select(link => new
            {
                id = ElementIdCompat.ToInt64(link.Id),
                link.Name,
                isLoaded = link.GetLinkDocument() != null,
                linkedDocument = link.GetLinkDocument()?.Title
            }).ToArray();

        CategorySummary[] categorySummary = Array.Empty<CategorySummary>();
        var instanceCount = 0;
        if (arguments.IncludeModelSummary)
        {
            var instances = new FilteredElementCollector(document).WhereElementIsNotElementType()
                .Where(element => element.Category != null).ToArray();
            instanceCount = instances.Length;
            categorySummary = instances.GroupBy(element => new
                {
                    id = ElementIdCompat.ToInt64(element.Category!.Id),
                    element.Category.Name
                })
                .Select(group => new CategorySummary(group.Key.id, group.Key.Name, group.Count()))
                .OrderByDescending(item => item.Count)
                .Take(categoryLimit)
                .ToArray();
        }

        var warnings = document.GetWarnings();
        var contextVersion = CreateVersion(document, activeView, selectedIds, modelRevision);
        var projectKey = CreateProjectKey(document);
        var data = new
        {
            schemaVersion = 1,
            snapshotId = Guid.NewGuid().ToString("N"),
            contextVersion,
            capturedUtc,
            freshness = new
            {
                source = "live-revit-session",
                processId = System.Diagnostics.Process.GetCurrentProcess().Id,
                documentIsModified = document.IsModified,
                modelRevision,
                documentId
            },
            application = new
            {
                revitVersion = application.Application.VersionNumber,
                revitBuild = application.Application.VersionBuild
            },
            project = new
            {
                projectKey,
                document.Title,
                path = document.PathName,
                document.IsFamilyDocument,
                document.IsWorkshared,
                document.IsModified,
                projectName = document.ProjectInformation?.Name,
                projectNumber = document.ProjectInformation?.Number,
                projectStatus = document.ProjectInformation?.Status,
                projectAddress = document.ProjectInformation?.Address
            },
            activeView = activeView == null ? null : new
            {
                id = ElementIdCompat.ToInt64(activeView.Id),
                activeView.Name,
                viewType = activeView.ViewType.ToString(),
                activeView.Scale,
                isTemplate = activeView.IsTemplate
            },
            selection = new
            {
                count = selectedIds.Length,
                returnedCount = selected.Length,
                truncated = selectedIds.Length > selected.Length,
                elements = selected
            },
            levels,
            links,
            worksharing = new
            {
                isWorkshared = document.IsWorkshared,
                centralPath = document.IsWorkshared ? document.GetWorksharingCentralModelPath()?.ToString() : null
            },
            health = new { warningCount = warnings.Count },
            modelSummary = new
            {
                included = arguments.IncludeModelSummary,
                instanceCount,
                categoryCount = categorySummary.Length,
                categories = categorySummary
            }
        };

        return McpToolResponse.Success(Id, $"Captured project context '{contextVersion}'.", data);
    }

    private static string CreateVersion(Document document, View? activeView, ElementId[] selectedIds, long modelRevision)
    {
        var identity = string.Join("|",
            document.Title,
            document.PathName,
            document.IsModified.ToString(CultureInfo.InvariantCulture),
            activeView == null ? string.Empty : ElementIdCompat.ToInt64(activeView.Id).ToString(CultureInfo.InvariantCulture),
            string.Join(",", selectedIds.Select(ElementIdCompat.ToInt64)),
            modelRevision.ToString(CultureInfo.InvariantCulture));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity)))[..16].ToLowerInvariant();
    }

    private static string CreateProjectKey(Document document)
    {
        var identity = string.IsNullOrWhiteSpace(document.PathName) ? document.Title : document.PathName;
        return "revit-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity)))[..16].ToLowerInvariant();
    }


    private sealed record CategorySummary(long Id, string Name, int Count);
}
