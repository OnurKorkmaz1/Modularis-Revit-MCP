using Autodesk.Revit.UI;
using System;

namespace Modularis.Revit.Mcp.Agent;

internal static class AgentPaneIds
{
    public const string Title = "TEKFEN Agent";
    public static readonly DockablePaneId PaneId = new(new Guid("B3E0C2A4-7D51-4F0A-9C63-5E2D81A4F7B9"));
}
