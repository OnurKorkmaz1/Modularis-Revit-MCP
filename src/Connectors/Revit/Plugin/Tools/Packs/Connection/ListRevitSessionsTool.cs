using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Linq;
using System.Diagnostics;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

public sealed class ListRevitSessionsTool : IMcpRevitTool
{
    public string Id => McpProtocol.ListRevitSessionsToolId; public string Description => McpProtocol.ListRevitSessionsDescription;
    public BridgeResponse Execute(UIApplication app, BridgeRequest request)
    {
        var current = Process.GetCurrentProcess();
        var sessions = Process.GetProcessesByName("Revit").Select(process =>
        {
            try { return new { processId = process.Id, isCurrent = process.Id == current.Id, title = process.MainWindowTitle, startedUtc = process.StartTime.ToUniversalTime() }; }
            catch { return new { processId = process.Id, isCurrent = process.Id == current.Id, title = string.Empty, startedUtc = DateTime.MinValue }; }
        }).OrderBy(session => session.processId).ToArray();
        return RevitInspectionTools.Success(Id, $"Found {sessions.Length} Revit session(s).", new { count = sessions.Length, currentProcessId = current.Id, activeDocument = app.ActiveUIDocument?.Document?.Title, sessions });
    }
}
