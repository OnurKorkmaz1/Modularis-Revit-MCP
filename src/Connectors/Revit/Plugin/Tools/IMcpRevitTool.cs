using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Tools.Packs;

namespace Modularis.Revit.Mcp.Tools;

public enum McpToolRisk
{
    ReadOnly,
    UIAction,
    ModelModify,
    /// <summary>Edits a background family document only; the project is not touched, so the project write guard does not apply.</summary>
    FamilyModify,
    Destructive
}

/// <summary>Marks a tool whose real run may leave the model unchanged (for example a script that only reads).</summary>
public interface IMcpRevitOptionalChange { }

/// <summary>
/// A Revit tool. Pack, risk, dry-run, transaction and approval are not declared on the tool class:
/// they come from <see cref="McpToolMetadataTable"/>, so the catalogue, the panel and the engine cannot disagree.
/// </summary>
public interface IMcpRevitTool
{
    string Id { get; }
    string Description { get; }
    BridgeResponse Execute(UIApplication application, BridgeRequest request);

    McpToolMetadata Metadata => McpToolMetadataTable.Get(Id);
    string Pack => Metadata.Pack;
    McpToolRisk Risk => Metadata.Risk switch
    {
        McpToolRiskClass.ReadOnly => McpToolRisk.ReadOnly,
        McpToolRiskClass.UIAction => McpToolRisk.UIAction,
        McpToolRiskClass.ModelModify => McpToolRisk.ModelModify,
        McpToolRiskClass.FamilyModify => McpToolRisk.FamilyModify,
        _ => McpToolRisk.Destructive
    };
    bool RequiresTransaction => Metadata.RequiresTransaction;
    bool RequiresApproval => Metadata.RequiresApproval;
    bool SupportsDryRun => Metadata.SupportsDryRun;
}
