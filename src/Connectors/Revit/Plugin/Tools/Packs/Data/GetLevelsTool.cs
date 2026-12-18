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

public sealed class GetLevelsTool : IMcpRevitTool
{
    public string Id => McpProtocol.GetLevelsToolId;
    public string Description => McpProtocol.GetLevelsDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = application.ActiveUIDocument?.Document;
        if (document == null) return BridgeResponse.Failure(Id, "NO_ACTIVE_DOCUMENT", "There is no active Revit document.");

        var levels = new FilteredElementCollector(document)
            .OfClass(typeof(Level))
            .Cast<Level>()
            .OrderBy(level => level.Elevation)
            .Select(level => new
            {
                id = ElementIdCompat.ToInt64(level.Id),
                uniqueId = level.UniqueId,
                name = level.Name,
                elevationInternalFeet = level.Elevation,
                elevationMillimeters = level.Elevation * 304.8
            })
            .ToArray();

        return new BridgeResponse { Success = true, Tool = Id, Summary = $"Returned {levels.Length} level(s).", Data = new { count = levels.Length, levels } };
    }
}
