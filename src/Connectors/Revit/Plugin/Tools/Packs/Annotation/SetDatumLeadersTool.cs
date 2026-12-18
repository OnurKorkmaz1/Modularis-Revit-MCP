using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Modularis.MCP.Validation;
using Modularis.Revit.Mcp.Validation;

namespace Modularis.Revit.Mcp.Tools;

public sealed class SetDatumLeadersTool : IMcpRevitTool, IMcpRevitSemanticValidator
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.SetDatumLeadersToolId; public string Description => McpProtocol.SetDatumLeadersDescription;
    public BridgeResponse Execute(UIApplication app, BridgeRequest request)
    {
        var doc = app.ActiveUIDocument?.Document; var uidoc = app.ActiveUIDocument; if (doc == null || uidoc == null) return RevitInspectionTools.NoDocument(Id); var a = JsonSerializer.Deserialize<SetDatumLeadersArguments>(request.ArgumentsJson, Options) ?? new SetDatumLeadersArguments(); var view = AnnotationRemainingSupport.GetView(doc, uidoc, a.ViewId); if (view == null) return AnnotationRemainingSupport.NoView(Id);
        var datums = (a.ElementIds.Length == 0 ? new FilteredElementCollector(doc, view.Id).WhereElementIsNotElementType().Where(e => e is Grid or Level).OfType<DatumPlane>() : a.ElementIds.Select(x => doc.GetElement(ElementIdCompat.FromInt64(x))).OfType<DatumPlane>()).ToArray(); var ends = a.Side.Equals("end1", StringComparison.OrdinalIgnoreCase) ? new[] { DatumEnds.End1 } : a.Side.Equals("end0", StringComparison.OrdinalIgnoreCase) ? new[] { DatumEnds.End0 } : new[] { DatumEnds.End0, DatumEnds.End1 };
        if (a.State.Equals("hide", StringComparison.OrdinalIgnoreCase)) return BridgeResponse.Failure(Id, "UNSUPPORTED_OPERATION", "The supported Revit API can add datum leaders but cannot remove them.");
        if (!a.State.Equals("show", StringComparison.OrdinalIgnoreCase)) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "state must be 'show'.");
        using var transaction = new Transaction(doc, "Modularis MCP - Set Datum Leaders"); transaction.Start(); var changed = 0; foreach (var datum in datums) foreach (var end in ends) { Leader? leader = null; try { leader = datum.GetLeader(end, view); } catch (InvalidOperationException) { } if (leader == null) { datum.AddLeader(end, view); changed++; } } transaction.Commit(); return RevitInspectionTools.Success(Id, $"Updated {changed} datum leader(s).", new { changed, datumCount = datums.Length, state = a.State });
    }
    public IReadOnlyList<ValidationCheckResult> Validate(UIApplication app, BridgeRequest request, BridgeResponse response) { var doc = app.ActiveUIDocument?.Document; var uidoc = app.ActiveUIDocument; var a = JsonSerializer.Deserialize<SetDatumLeadersArguments>(request.ArgumentsJson, Options) ?? new SetDatumLeadersArguments(); var view = doc == null || uidoc == null ? null : AnnotationRemainingSupport.GetView(doc, uidoc, a.ViewId); var datums = doc == null || view == null ? Array.Empty<DatumPlane>() : (a.ElementIds.Length == 0 ? new FilteredElementCollector(doc, view.Id).WhereElementIsNotElementType().Where(element => element is Grid or Level).OfType<DatumPlane>() : a.ElementIds.Select(id => doc.GetElement(ElementIdCompat.FromInt64(id))).OfType<DatumPlane>()).ToArray(); var ends = a.Side.Equals("end1", StringComparison.OrdinalIgnoreCase) ? new[] { DatumEnds.End1 } : a.Side.Equals("end0", StringComparison.OrdinalIgnoreCase) ? new[] { DatumEnds.End0 } : new[] { DatumEnds.End0, DatumEnds.End1 }; var passed = datums.Length > 0 && view != null && datums.All(datum => ends.All(end => HasLeader(datum, end, view))); return new[] { new ValidationCheckResult { Code = "datum_leader_state_matches", Status = passed ? ValidationStatuses.Passed : ValidationStatuses.Failed, Message = passed ? "All requested datum leaders exist." : "One or more requested datum leaders do not exist, or no datums were found." } }; }
    private static bool HasLeader(DatumPlane datum, DatumEnds end, View view) { try { return datum.GetLeader(end, view) != null; } catch (InvalidOperationException) { return false; } }
}
