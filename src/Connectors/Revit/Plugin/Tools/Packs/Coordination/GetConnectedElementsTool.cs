using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

public sealed class GetConnectedElementsTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.GetConnectedElementsToolId;
    public string Description => McpProtocol.GetConnectedElementsDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = RevitInspectionTools.GetDocument(application, Id);
        if (document == null) return RevitInspectionTools.NoDocument(Id);
        var arguments = JsonSerializer.Deserialize<GetConnectedElementsArguments>(request.ArgumentsJson, JsonOptions) ?? new GetConnectedElementsArguments();
        var ids = arguments.ElementIds ?? Array.Empty<long>();
        if (ids.Length == 0) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "Provide at least one element ID.");

        var results = new List<object>();
        foreach (var element in RevitInspectionTools.ElementsByIds(document, ids.Take(200).ToArray()))
        {
            var joined = new List<object>();
            try
            {
                foreach (var joinedId in JoinGeometryUtils.GetJoinedElements(document, element))
                {
                    var other = document.GetElement(joinedId);
                    if (other != null) joined.Add(RevitModelToolHelpers.DescribeElement(document, other));
                }
            }
            catch (Exception)
            {
                // Elements that cannot be joined have no joined set.
            }

            var connections = new List<object>();
            foreach (var manager in Managers(element))
            {
                foreach (Connector connector in manager.Connectors)
                {
                    if (!connector.IsConnected) continue;
                    foreach (Connector reference in connector.AllRefs)
                    {
                        var owner = reference.Owner;
                        if (owner == null || owner.Id == element.Id || owner is MEPSystem) continue;
                        connections.Add(new
                        {
                            connectorIndex = connector.Id,
                            domain = connector.Domain.ToString(),
                            connectedElement = RevitModelToolHelpers.DescribeElement(document, owner)
                        });
                    }
                }
            }

            results.Add(new
            {
                elementId = ElementIdCompat.ToInt64(element.Id),
                joinedCount = joined.Count,
                joined,
                connectionCount = connections.Count,
                connections
            });
        }
        return RevitInspectionTools.Success(Id, $"Returned connections for {results.Count} element(s).", new { count = results.Count, elements = results });
    }

    private static IEnumerable<ConnectorManager> Managers(Element element)
    {
        if (element is MEPCurve curve && curve.ConnectorManager != null) yield return curve.ConnectorManager;
        else if (element is FamilyInstance instance && instance.MEPModel?.ConnectorManager != null) yield return instance.MEPModel.ConnectorManager;
    }
}
