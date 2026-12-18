using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Context;

namespace Modularis.Revit.Mcp.Tools;

/// <summary>
/// Saves the active project to its current file. It is a model write for the execution engine, so the write guard
/// checks expectedDocumentId/expectedRevision first and the model saved is the one the caller inspected.
/// Workshared models are saved locally; synchronize with central is a separate, team-facing step and is not done here.
/// </summary>
public sealed class SaveDocumentTool : IMcpRevitTool, IMcpRevitOptionalChange
{
    public string Id => McpProtocol.SaveDocumentToolId;
    public string Description => McpProtocol.SaveDocumentDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = application.ActiveUIDocument?.Document;
        if (document == null) return RevitInspectionTools.NoDocument(Id);
        if (document.IsFamilyDocument)
            return BridgeResponse.Failure(Id, "INVALID_DOCUMENT", "The active document is a family; save it through the family tools.");
        if (string.IsNullOrWhiteSpace(document.PathName))
            return BridgeResponse.Failure(Id, "NOT_SAVED_YET", "This model has never been saved; Save As is needed and is not done automatically.");
        if (document.IsReadOnly)
            return BridgeResponse.Failure(Id, "READ_ONLY", "The model is open read-only and cannot be saved.");
        if (document.IsModifiable)
            return BridgeResponse.Failure(Id, "DOCUMENT_BUSY", "The Revit document is in the middle of a change; try again when it is idle.");

        var data = new
        {
            documentId = McpDocumentIdentity.Create(document),
            title = document.Title,
            path = document.PathName,
            isWorkshared = document.IsWorkshared,
            synchronizedWithCentral = false
        };
        if (!document.IsModified)
            return RevitInspectionTools.Success(Id, $"'{document.Title}' has no unsaved changes; nothing to save.", new { data.documentId, data.title, data.path, data.isWorkshared, data.synchronizedWithCentral, saved = false });

        document.Save(new SaveOptions());
        return RevitInspectionTools.Success(Id, document.IsWorkshared ? $"Saved '{document.Title}' locally (not synchronized with central)." : $"Saved '{document.Title}'.",
            new { data.documentId, data.title, data.path, data.isWorkshared, data.synchronizedWithCentral, saved = true });
    }
}
