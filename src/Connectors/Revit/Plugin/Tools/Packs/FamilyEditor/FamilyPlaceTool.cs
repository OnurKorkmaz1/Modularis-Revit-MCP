using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Structure;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Compatibility;
using Modularis.Revit.Mcp.Contracts;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Modularis.Revit.Mcp.Tools;

/// <summary>family_place: place_family_instances, replace_families. Both change the active project.</summary>
public sealed class FamilyPlaceTool : IMcpRevitTool
{
    private const int MaxItems = 500;

    public string Id => McpProtocol.FamilyPlaceToolId;
    public string Description => McpProtocol.FamilyPlaceDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var args = FamilyToolSupport.Read<FamilyPlaceArguments>(request);
        var project = application.ActiveUIDocument?.Document;
        if (project == null) return RevitInspectionTools.NoDocument(Id);
        if (project.IsFamilyDocument)
            return BridgeResponse.Failure(Id, "ACTIVE_DOCUMENT_IS_FAMILY", "The active document is a family; family_place works on the active project.");
        try
        {
            return (args.Operation ?? string.Empty).Trim().ToLowerInvariant() switch
            {
                "place_family_instances" => Place(project, args, request),
                "replace_families" => Replace(project, args, request),
                _ => FamilyToolSupport.BadOperation(Id, args.Operation, "place_family_instances", "replace_families")
            };
        }
        catch (Exception exception)
        {
            return BridgeResponse.Failure(Id, "FAMILY_PLACE_FAILED", exception.Message);
        }
    }

    // ---- place_family_instances ---------------------------------------------------------------

    private BridgeResponse Place(Document project, FamilyPlaceArguments args, BridgeRequest request)
    {
        if (args.Placements == null || args.Placements.Length == 0)
            return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "placements is required: [{ xMm, yMm, zMm, levelId?, hostId?, rotationDeg?, parameters? }].");
        if (args.Placements.Length > MaxItems) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", $"At most {MaxItems} placements per call.");

        var symbol = ResolveSymbol(project, args, out var symbolError);
        if (symbol == null) return BridgeResponse.Failure(Id, "TYPE_NOT_FOUND", symbolError!);
        View? view = null;
        if (args.ViewId.HasValue)
        {
            view = project.GetElement(ElementIdCompat.FromInt64(args.ViewId.Value)) as View;
            if (view == null) return BridgeResponse.Failure(Id, "VIEW_NOT_FOUND", "viewId is not a view in the active project.");
        }
        var levels = FamilyToolSupport.Collect<Level>(project).OrderBy(l => l.Elevation).ToList();

        var plan = new List<PlacementPlan>();
        foreach (var placement in args.Placements)
        {
            var item = new PlacementPlan { Placement = placement, Point = new XYZ(placement.XMm / FamilyToolSupport.FeetToMm, placement.YMm / FamilyToolSupport.FeetToMm, placement.ZMm / FamilyToolSupport.FeetToMm) };
            if (view == null)
            {
                if (placement.LevelId.HasValue)
                {
                    item.Level = project.GetElement(ElementIdCompat.FromInt64(placement.LevelId.Value)) as Level;
                    if (item.Level == null) item.Error = "levelId is not a level.";
                }
                else if (levels.Count == 0) item.Error = "The project has no levels.";
                else item.Level = levels.OrderBy(l => Math.Abs(l.Elevation - item.Point.Z)).First();
            }
            if (item.Error == null && placement.HostId.HasValue)
            {
                item.Host = project.GetElement(ElementIdCompat.FromInt64(placement.HostId.Value));
                if (item.Host == null) item.Error = "hostId is not an element.";
            }
            if (item.Error == null && placement.Parameters != null)
            {
                var missing = placement.Parameters.Keys.Where(name => !symbol.Parameters.Cast<Parameter>().Any(p => p.Definition?.Name == name)).ToArray();
                // Instance parameters are only known after placement; type parameters can be checked now. Unknown names are reported per item after placement.
                item.UnverifiedParameters = missing;
            }
            plan.Add(item);
        }

        if (request.Execution.DryRun)
            return RevitInspectionTools.Success(Id, $"{plan.Count(p => p.Error == null)} of {plan.Count} placement(s) look valid.", new
            {
                dryRun = true,
                type = new { typeId = FamilyToolSupport.IdOf(symbol.Id), familyName = symbol.FamilyName, typeName = symbol.Name, category = symbol.Category?.Name, isActive = symbol.IsActive },
                items = plan.Select((p, index) => new { index, levelId = p.Level == null ? (long?)null : FamilyToolSupport.IdOf(p.Level.Id), levelName = p.Level?.Name, hostId = p.Host == null ? (long?)null : FamilyToolSupport.IdOf(p.Host.Id), error = p.Error }).ToArray()
            });

        var created = new List<object>();
        var failures = new List<object>();
        using var transaction = new Transaction(project, "Modularis MCP - Place family instances");
        transaction.Start();
        if (!symbol.IsActive) { symbol.Activate(); project.Regenerate(); }

        for (var index = 0; index < plan.Count; index++)
        {
            var item = plan[index];
            if (item.Error != null) { failures.Add(new { index, message = item.Error }); continue; }
            try
            {
                FamilyInstance instance;
                if (view != null) instance = project.Create.NewFamilyInstance(item.Point, symbol, view);
                else if (item.Host != null) instance = project.Create.NewFamilyInstance(item.Point, symbol, item.Host, item.Level, StructuralType.NonStructural);
                else instance = project.Create.NewFamilyInstance(item.Point, symbol, item.Level, StructuralType.NonStructural);

                if (Math.Abs(item.Placement.RotationDeg) > 1e-9)
                {
                    var axis = Line.CreateBound(item.Point, item.Point + XYZ.BasisZ);
                    ElementTransformUtils.RotateElement(project, instance.Id, axis, item.Placement.RotationDeg * Math.PI / 180.0);
                }

                var parameterProblems = new List<string>();
                if (item.Placement.Parameters != null)
                {
                    foreach (var pair in item.Placement.Parameters)
                    {
                        var parameter = instance.Parameters.Cast<Parameter>().FirstOrDefault(p => p.Definition?.Name == pair.Key);
                        if (parameter == null) parameterProblems.Add($"{pair.Key}: not found");
                        else if (parameter.IsReadOnly) parameterProblems.Add($"{pair.Key}: read-only");
                        else if (!SetParameterTool.Set(parameter, pair.Value)) parameterProblems.Add($"{pair.Key}: value not accepted");
                    }
                }
                created.Add(new { index, elementId = FamilyToolSupport.IdOf(instance.Id), parameterProblems = parameterProblems.Count == 0 ? null : parameterProblems });
            }
            catch (Exception exception)
            {
                failures.Add(new { index, message = exception.Message });
            }
        }

        if (created.Count == 0)
        {
            transaction.RollBack();
            var response = BridgeResponse.Failure(Id, "PLACEMENT_FAILED", "No instance could be placed; nothing was changed.");
            response.Data = new { failures };
            return response;
        }
        transaction.Commit();
        return RevitInspectionTools.Success(Id, $"Placed {created.Count} of {plan.Count} instance(s) of '{symbol.FamilyName}: {symbol.Name}'.", new { dryRun = false, created, failures });
    }

    private static FamilySymbol? ResolveSymbol(Document project, FamilyPlaceArguments args, out string? error)
    {
        error = null;
        if (args.TypeId.HasValue)
        {
            var symbol = project.GetElement(ElementIdCompat.FromInt64(args.TypeId.Value)) as FamilySymbol;
            if (symbol == null) error = "typeId is not a family type in the active project.";
            return symbol;
        }
        if (args.FamilyId.HasValue && !string.IsNullOrWhiteSpace(args.TypeName))
        {
            var family = project.GetElement(ElementIdCompat.FromInt64(args.FamilyId.Value)) as Family;
            var match = family?.GetFamilySymbolIds().Select(id => project.GetElement(id)).OfType<FamilySymbol>()
                .FirstOrDefault(s => string.Equals(s.Name, args.TypeName!.Trim(), StringComparison.OrdinalIgnoreCase));
            if (match == null) error = "No type with that name in the family.";
            return match;
        }
        error = "Provide typeId, or familyId together with typeName.";
        return null;
    }

    private sealed class PlacementPlan
    {
        public FamilyPlacement Placement { get; set; } = new();
        public XYZ Point { get; set; } = XYZ.Zero;
        public Level? Level { get; set; }
        public Element? Host { get; set; }
        public string? Error { get; set; }
        public string[]? UnverifiedParameters { get; set; }
    }

    // ---- replace_families ---------------------------------------------------------------------

    private BridgeResponse Replace(Document project, FamilyPlaceArguments args, BridgeRequest request)
    {
        if (args.Replacements == null || args.Replacements.Length == 0)
            return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "replacements is required: [{ fromTypeId, toTypeId, elementIds? }]. Without elementIds, every instance of fromTypeId is replaced.");

        var plan = new List<ReplacePlan>();
        var total = 0;
        foreach (var replacement in args.Replacements)
        {
            var item = new ReplacePlan { Replacement = replacement };
            item.From = project.GetElement(ElementIdCompat.FromInt64(replacement.FromTypeId)) as FamilySymbol;
            item.To = project.GetElement(ElementIdCompat.FromInt64(replacement.ToTypeId)) as FamilySymbol;
            if (item.From == null) item.Error = "fromTypeId is not a family type.";
            else if (item.To == null) item.Error = "toTypeId is not a family type.";
            else if (item.From.Id == item.To.Id) item.Error = "fromTypeId and toTypeId are the same type.";
            else if (item.From.Category?.Id != item.To.Category?.Id) item.Error = $"Categories differ ('{item.From.Category?.Name}' vs '{item.To.Category?.Name}'); Revit cannot change type across categories.";
            else
            {
                if (replacement.ElementIds is { Length: > 0 })
                {
                    foreach (var id in replacement.ElementIds.Distinct())
                    {
                        var instance = project.GetElement(ElementIdCompat.FromInt64(id)) as FamilyInstance;
                        if (instance == null || instance.Symbol.Id != item.From.Id) item.Skipped.Add(id);
                        else item.Instances.Add(instance);
                    }
                }
                else
                {
                    foreach (var element in new FilteredElementCollector(project).OfClass(typeof(FamilyInstance)).WherePasses(new FamilyInstanceFilter(project, item.From.Id)))
                        item.Instances.Add((FamilyInstance)element);
                }
                total += item.Instances.Count;
            }
            plan.Add(item);
        }
        if (total > 2000) return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", $"{total} instances matched; replace at most 2000 per call (narrow with elementIds).");

        object Describe(ReplacePlan p) => new
        {
            fromType = p.From == null ? null : $"{p.From.FamilyName}: {p.From.Name}",
            toType = p.To == null ? null : $"{p.To.FamilyName}: {p.To.Name}",
            category = p.From?.Category?.Name,
            instances = p.Instances.Count,
            skippedElementIds = p.Skipped.Count == 0 ? null : p.Skipped.Take(50).ToArray(),
            error = p.Error
        };

        if (request.Execution.DryRun)
            return RevitInspectionTools.Success(Id, $"{total} instance(s) would change type.", new { dryRun = true, replacements = plan.Select(Describe).ToArray() },
                new List<string> { "Instance parameter values are normally kept by Revit when the type changes; hosting and placement compatibility between the two families is checked by Revit during the change." });

        var changed = new List<object>();
        var failures = new List<object>();
        using var transaction = new Transaction(project, "Modularis MCP - Replace families");
        transaction.Start();
        foreach (var item in plan.Where(p => p.Error == null))
        {
            if (!item.To!.IsActive) { item.To.Activate(); project.Regenerate(); }
            foreach (var instance in item.Instances)
            {
                var oldId = FamilyToolSupport.IdOf(instance.Id);
                try
                {
                    var newId = instance.ChangeTypeId(item.To.Id);
                    var updated = project.GetElement(newId);
                    if (updated != null && updated.GetTypeId() == item.To.Id) changed.Add(new { oldId, newId = FamilyToolSupport.IdOf(newId) });
                    else failures.Add(new { elementId = oldId, message = "The element did not end up with the target type." });
                }
                catch (Exception exception)
                {
                    failures.Add(new { elementId = oldId, message = exception.Message });
                }
            }
        }
        transaction.Commit();
        var response = RevitInspectionTools.Success(Id, $"Changed {changed.Count} instance(s); {failures.Count} failed.", new
        {
            dryRun = false,
            replacements = plan.Select(Describe).ToArray(),
            changed = changed.Take(200).ToArray(),
            changedCount = changed.Count,
            failures = failures.Take(100).ToArray(),
            failureCount = failures.Count
        });
        if (failures.Count > 0) response.Warnings.Add($"{failures.Count} instance(s) were not replaced; see failures.");
        return response;
    }

    private sealed class ReplacePlan
    {
        public FamilyReplacement Replacement { get; set; } = new();
        public FamilySymbol? From { get; set; }
        public FamilySymbol? To { get; set; }
        public List<FamilyInstance> Instances { get; } = new();
        public List<long> Skipped { get; } = new();
        public string? Error { get; set; }
    }



}
