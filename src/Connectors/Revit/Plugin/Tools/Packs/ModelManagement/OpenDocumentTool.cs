using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Context;
using System;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

/// <summary>Opens (or activates) a .rvt project by path. Central models are refused: a local copy must be opened.</summary>
public sealed class OpenDocumentTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.OpenDocumentToolId;
    public string Description => McpProtocol.OpenDocumentDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var arguments = JsonSerializer.Deserialize<OpenDocumentArguments>(request.ArgumentsJson, JsonOptions) ?? new OpenDocumentArguments();
        var path = (arguments.Path ?? string.Empty).Trim().Trim('"');
        if (path.Length == 0 || !Path.IsPathRooted(path))
            return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "Give the full path of a .rvt file.");
        if (!string.Equals(Path.GetExtension(path), ".rvt", StringComparison.OrdinalIgnoreCase))
            return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "Only Revit project files (.rvt) can be opened with this tool.");
        if (!File.Exists(path))
            return BridgeResponse.Failure(Id, "FILE_NOT_FOUND", $"The file '{path}' was not found on the Revit computer.");

        var alreadyOpen = application.Application.Documents.Cast<Document>()
            .FirstOrDefault(d => !d.IsFamilyDocument && string.Equals(d.PathName, path, StringComparison.OrdinalIgnoreCase));
        if (alreadyOpen == null)
        {
            try
            {
                var info = BasicFileInfo.Extract(path);
                if (info.IsWorkshared && info.IsCentral)
                    return BridgeResponse.Failure(Id, "CENTRAL_MODEL", "This is a central model. Open a local copy instead; the central file is not opened directly.");
            }
            catch (Exception exception)
            {
                return BridgeResponse.Failure(Id, "FILE_UNREADABLE", "Revit could not read the file header: " + exception.Message);
            }
        }

        var options = new OpenOptions { Audit = arguments.Audit };
        var uidocument = application.OpenAndActivateDocument(ModelPathUtils.ConvertUserVisiblePathToModelPath(path), options, false);
        var document = uidocument?.Document;
        if (document == null)
            return BridgeResponse.Failure(Id, "OPEN_FAILED", "Revit did not open the document.");
        return RevitInspectionTools.Success(Id, alreadyOpen != null ? $"Activated '{document.Title}', which was already open." : $"Opened '{document.Title}'.", new
        {
            documentId = McpDocumentIdentity.Create(document),
            title = document.Title,
            path = document.PathName,
            alreadyOpen = alreadyOpen != null,
            isWorkshared = document.IsWorkshared,
            isReadOnly = document.IsReadOnly
        });
    }
}
