using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.MCP.Validation;
using System.Collections.Generic;

namespace Modularis.Revit.Mcp.Validation;

public interface IMcpRevitSemanticValidator
{
    IReadOnlyList<ValidationCheckResult> Validate(
        UIApplication application,
        BridgeRequest request,
        BridgeResponse response);
}

public interface IMcpRevitStatefulSemanticValidator
{
    object? CaptureBefore(UIApplication application, BridgeRequest request);
    IReadOnlyList<ValidationCheckResult> ValidateAfter(
        UIApplication application,
        BridgeRequest request,
        BridgeResponse response,
        object? beforeState);
}
