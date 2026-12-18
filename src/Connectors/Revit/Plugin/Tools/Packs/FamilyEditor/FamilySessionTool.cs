using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Compatibility;
using Modularis.Revit.Mcp.Context;
using Modularis.Revit.Mcp.Contracts;
using System;
using System.IO;
using System.Linq;

namespace Modularis.Revit.Mcp.Tools;

/// <summary>family_session: open_family_session, close_family_session.</summary>
public sealed class FamilySessionTool : IMcpRevitTool
{
    public string Id => McpProtocol.FamilySessionToolId;
    public string Description => McpProtocol.FamilySessionDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var args = FamilyToolSupport.Read<FamilySessionArguments>(request);
        return (args.Operation ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "open_family_session" => Open(application, args),
            "close_family_session" => Close(args),
            _ => FamilyToolSupport.BadOperation(Id, args.Operation, "open_family_session", "close_family_session")
        };
    }

    private BridgeResponse Open(UIApplication application, FamilySessionArguments args)
    {
        FamilySession session;
        var warnings = new System.Collections.Generic.List<string>();

        if (args.FamilyId.HasValue)
        {
            var project = application.ActiveUIDocument?.Document;
            if (project == null) return RevitInspectionTools.NoDocument(Id);
            if (project.IsFamilyDocument)
                return BridgeResponse.Failure(Id, "ACTIVE_DOCUMENT_IS_FAMILY", "The active document is a family. Activate the project that contains the family, or open an .rfa file with 'path'.");

            var family = project.GetElement(ElementIdCompat.FromInt64(args.FamilyId.Value)) as Family;
            if (family == null) return BridgeResponse.Failure(Id, "FAMILY_NOT_FOUND", "The requested family was not found in the active project.");
            if (!family.IsEditable) return BridgeResponse.Failure(Id, "FAMILY_NOT_EDITABLE", "This family cannot be opened for editing through the Revit API (in-place or system family).");

            var projectDocumentId = McpDocumentIdentity.Create(project);
            var existing = FamilySessionStore.FindByFamily(projectDocumentId, args.FamilyId.Value);
            if (existing != null) return Respond(existing, "Family session already open; reusing it.", warnings, reused: true);
            if (project.IsModifiable) return BridgeResponse.Failure(Id, "DOCUMENT_BUSY", "The project is in a modifiable state; EditFamily cannot run now.");

            Document familyDocument;
            try { familyDocument = project.EditFamily(family); }
            catch (Exception exception) { return BridgeResponse.Failure(Id, "EDIT_FAMILY_FAILED", exception.Message); }
            session = FamilySessionStore.Add(familyDocument, "project-family", args.FamilyId.Value, family.Name, null, true, projectDocumentId);
        }
        else if (!string.IsNullOrWhiteSpace(args.Path))
        {
            var path = args.Path.Trim();
            if (!path.EndsWith(".rfa", StringComparison.OrdinalIgnoreCase)) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "path must point to an .rfa file.");
            if (!File.Exists(path)) return BridgeResponse.Failure(Id, "FILE_NOT_FOUND", "The .rfa file does not exist at the given path.");

            var existing = FamilySessionStore.FindByPath(path);
            if (existing != null) return Respond(existing, "Family session already open; reusing it.", warnings, reused: true);

            Document? opened = null;
            var owns = true;
            foreach (Document candidate in application.Application.Documents)
            {
                if (candidate.IsFamilyDocument && string.Equals(candidate.PathName, path, StringComparison.OrdinalIgnoreCase))
                {
                    opened = candidate;
                    owns = false;
                    warnings.Add("The file was already open in Revit; closing this session will leave it open.");
                    break;
                }
            }
            try { opened ??= application.Application.OpenDocumentFile(path); }
            catch (Exception exception) { return BridgeResponse.Failure(Id, "OPEN_FAMILY_FAILED", exception.Message); }
            if (!opened.IsFamilyDocument)
            {
                if (owns) { try { opened.Close(false); } catch { } }
                return BridgeResponse.Failure(Id, "NOT_A_FAMILY", "The file opened, but it is not a family document.");
            }
            session = FamilySessionStore.Add(opened, "file", null, Path.GetFileNameWithoutExtension(path), path, owns, string.Empty);
        }
        else
        {
            return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "Provide familyId (a family in the active project) or path (an .rfa file).");
        }

        return Respond(session, $"Opened family session for '{session.FamilyName}'.", warnings, reused: false);
    }

    private BridgeResponse Respond(FamilySession session, string summary, System.Collections.Generic.List<string> warnings, bool reused)
    {
        var open = FamilySessionStore.List().Select(FamilyToolSupport.Describe).ToArray();
        return RevitInspectionTools.Success(Id, summary, new { session = FamilyToolSupport.Describe(session), reused, openSessions = open }, warnings);
    }

    private BridgeResponse Close(FamilySessionArguments args)
    {
        var targets = args.All
            ? FamilySessionStore.List().ToArray()
            : new[] { FamilyToolSupport.RequireSession(Id, args.FamilySessionId, allowOrphaned: true, out var failure) ?? null! };
        if (!args.All && targets[0] == null) return BridgeResponse.Failure(Id, "FAMILY_SESSION_NOT_FOUND", $"Family session '{args.FamilySessionId}' is not open.");

        var closed = new System.Collections.Generic.List<object>();
        var warnings = new System.Collections.Generic.List<string>();
        foreach (var session in targets)
        {
            var modified = false;
            try { modified = session.Document.IsModified; } catch { }
            try
            {
                if (session.OwnsDocument) session.Document.Close(false);
                FamilySessionStore.Remove(session.Id);
                closed.Add(new { familySessionId = session.Id, familyName = session.FamilyName, discardedUnsavedChanges = modified });
                if (modified) warnings.Add($"Session '{session.Id}' had unsaved in-memory changes that were discarded.");
            }
            catch (Exception exception)
            {
                warnings.Add($"Session '{session.Id}' could not be closed: {exception.Message}");
            }
        }
        return RevitInspectionTools.Success(Id, $"Closed {closed.Count} family session(s).", new { closed, openSessions = FamilySessionStore.List().Select(FamilyToolSupport.Describe).ToArray() }, warnings);
    }

}
