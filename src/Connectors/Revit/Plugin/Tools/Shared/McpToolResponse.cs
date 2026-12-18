using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using Modularis.Revit.Mcp.Bridge;
using System.Globalization;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

internal static class McpToolResponse
{
    public static BridgeResponse Success(string tool, string summary, object data) => new() { Success = true, Tool = tool, Summary = summary, Data = data };
}
