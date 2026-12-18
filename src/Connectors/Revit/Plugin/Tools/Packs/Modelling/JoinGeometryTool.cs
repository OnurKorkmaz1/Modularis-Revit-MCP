using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

/// <summary>Joins, unjoins or switches the join order of two elements with JoinGeometryUtils. 'check' only reports the state.</summary>
public sealed class JoinGeometryTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.JoinGeometryToolId;
    public string Description => McpProtocol.JoinGeometryDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = RevitInspectionTools.GetDocument(application, Id);
        if (document == null) return RevitInspectionTools.NoDocument(Id);
        var a = JsonSerializer.Deserialize<JoinGeometryArguments>(request.ArgumentsJson, JsonOptions) ?? new JoinGeometryArguments();
        var operation = (a.Operation ?? "check").Trim().ToLowerInvariant();
        if (operation is not ("check" or "join" or "unjoin" or "switch_order"))
            return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "operation must be check, join, unjoin or switch_order.");

        var first = a.ElementIdA > 0 ? document.GetElement(ElementIdCompat.FromInt64(a.ElementIdA)) : null;
        var second = a.ElementIdB > 0 ? document.GetElement(ElementIdCompat.FromInt64(a.ElementIdB)) : null;
        if (first == null) return BridgeResponse.Failure(Id, "ELEMENT_NOT_FOUND", $"Element {a.ElementIdA} was not found.");
        if (second == null) return BridgeResponse.Failure(Id, "ELEMENT_NOT_FOUND", $"Element {a.ElementIdB} was not found.");

        var joined = JoinGeometryUtils.AreElementsJoined(document, first, second);
        bool? firstCutsSecond = joined ? JoinGeometryUtils.IsCuttingElementInJoin(document, first, second) : (bool?)null;

        if (operation == "check")
            return RevitInspectionTools.Success(Id, joined ? "The elements are joined." : "The elements are not joined.", State(a, joined, firstCutsSecond, "check"));

        // Preconditions are checked before anything changes, so a refusal never leaves a half-done edit.
        if (operation == "join" && joined) return RevitInspectionTools.Success(Id, "The elements are already joined; nothing to do.", State(a, true, firstCutsSecond, "unchanged"));
        if (operation is "unjoin" or "switch_order" && !joined)
            return BridgeResponse.Failure(Id, "NOT_JOINED", "The elements are not joined, so there is nothing to " + (operation == "unjoin" ? "unjoin." : "reorder."));
        if (a.DryRun) return RevitInspectionTools.Success(Id, $"Would {operation} the two elements.", State(a, joined, firstCutsSecond, "dryRun"));

        using var transaction = new Transaction(document, "Modularis MCP - Join Geometry");
        transaction.Start();
        try
        {
            switch (operation)
            {
                case "join": JoinGeometryUtils.JoinGeometry(document, first, second); break;
                case "unjoin": JoinGeometryUtils.UnjoinGeometry(document, first, second); break;
                default: JoinGeometryUtils.SwitchJoinOrder(document, first, second); break;
            }
            transaction.Commit();
        }
        catch (Exception exception)
        {
            transaction.RollBack();
            return BridgeResponse.Failure(Id, "JOIN_FAILED", $"Revit refused to {operation} these elements: {exception.Message}");
        }

        var nowJoined = JoinGeometryUtils.AreElementsJoined(document, first, second);
        bool? nowCuts = nowJoined ? JoinGeometryUtils.IsCuttingElementInJoin(document, first, second) : (bool?)null;
        return RevitInspectionTools.Success(Id, $"Done: {operation}.", State(a, nowJoined, nowCuts, "applied"));
    }

    private static object State(JoinGeometryArguments a, bool joined, bool? firstCutsSecond, string outcome) =>
        new { operation = a.Operation, outcome, elementIdA = a.ElementIdA, elementIdB = a.ElementIdB, joined, aCutsB = firstCutsSecond };
}
