using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

public sealed class GetProjectInfoTool : IMcpRevitTool
{
    public string Id => McpProtocol.GetProjectInfoToolId;
    public string Description => McpProtocol.GetProjectInfoDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = application.ActiveUIDocument?.Document;
        if (document == null) return BridgeResponse.Failure(Id, "NO_ACTIVE_DOCUMENT", "There is no active Revit document.");

        var info = document.ProjectInformation;
        string? centralPath = null;
        if (document.IsWorkshared)
        {
            try { centralPath = document.GetWorksharingCentralModelPath()?.ToString(); } catch { }
        }

        return Success(Id, "Project information returned.", new
        {
            title = document.Title,
            path = document.PathName,
            isWorkshared = document.IsWorkshared,
            centralPath,
            projectInformation = new
            {
                name = info.Name,
                number = info.Number,
                status = info.Status,
                clientName = info.ClientName,
                address = info.Address,
                buildingName = info.BuildingName,
                author = info.Author
            }
        });
    }

    private static BridgeResponse Success(string tool, string summary, object data) => new() { Success = true, Tool = tool, Summary = summary, Data = data };
}
