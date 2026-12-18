using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Modularis.Revit.Mcp.Tools;

internal static class LinkSupport
{
    public static string ExistingFile(string? path, string what, params string[] extensions)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ToolException("INVALID_ARGUMENT", $"{what} path is required.");
        var full = Path.GetFullPath(path!.Trim());
        if (!File.Exists(full)) throw new ToolException("FILE_NOT_FOUND", $"File not found: {full}");
        var extension = Path.GetExtension(full).ToLowerInvariant();
        if (extensions.Length > 0 && !extensions.Contains(extension)) throw new ToolException("INVALID_ARGUMENT", $"{what} must be one of: {string.Join(", ", extensions)}.");
        return full;
    }

    public static ModelPath ToModelPath(string fullPath) => ModelPathUtils.ConvertUserVisiblePathToModelPath(fullPath);

    public static RevitLinkType FindType(Document document, long? id, string? name)
    {
        if (id.HasValue) return document.GetElement(ToolUtil.Eid(id.Value)) as RevitLinkType ?? throw new ToolException("NOT_FOUND", "The element is not a Revit link type.");
        if (string.IsNullOrWhiteSpace(name)) throw new ToolException("INVALID_ARGUMENT", "Give linkTypeId or name.");
        var types = new FilteredElementCollector(document).OfClass(typeof(RevitLinkType)).Cast<RevitLinkType>().ToList();
        return types.FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase))
            ?? types.FirstOrDefault(t => t.Name.IndexOf(name!, StringComparison.OrdinalIgnoreCase) >= 0)
            ?? throw new ToolException("NOT_FOUND", $"No Revit link named '{name}'.");
    }

    public static string Status(LinkLoadResult result) => result.LoadResult.ToString();

    public static void RequireWorkshared(Document document)
    {
        if (!document.IsWorkshared) throw new ToolException("NOT_WORKSHARED", "The model is not workshared.");
    }
}

public sealed class AddRevitLinkTool : WriteToolBase<AddRevitLinkArguments>
{
    public override string Id => McpProtocol.AddRevitLinkToolId;
    public override string Description => McpProtocol.AddRevitLinkDescription;
    protected override string Summary => "Revit link added.";
    protected override object Apply(Document document, AddRevitLinkArguments a)
    {
        var path = LinkSupport.ExistingFile(a.Path, "Revit file", ".rvt");
        var result = RevitLinkType.Create(document, LinkSupport.ToModelPath(path), new RevitLinkOptions(false));
        if (result == null || result.ElementId == ElementId.InvalidElementId)
            throw new ToolException("OPERATION_FAILED", "Revit could not load the link: " + (result == null ? "no result" : LinkSupport.Status(result)));
        long? instanceId = null;
        if (a.PlaceInstance ?? true) instanceId = ToolUtil.L(RevitLinkInstance.Create(document, result.ElementId).Id);
        return new { linkTypeId = ToolUtil.L(result.ElementId), instanceId, status = LinkSupport.Status(result), path };
    }
}

public sealed class LinkCadTool : WriteToolBase<LinkCadArguments>
{
    public override string Id => McpProtocol.LinkCadToolId;
    public override string Description => McpProtocol.LinkCadDescription;
    protected override string Summary => "CAD file linked.";
    protected override object Apply(Document document, LinkCadArguments a)
    {
        var path = LinkSupport.ExistingFile(a.Path, "CAD file", ".dwg", ".dxf");
        var view = a.ViewId.HasValue ? document.GetElement(ToolUtil.Eid(a.ViewId.Value)) as View ?? throw new ToolException("NOT_FOUND", "View was not found.")
                                     : SiteSupport.FirstPlan(document, null);
        var options = new DWGImportOptions { Placement = ImportPlacement.Origin, ThisViewOnly = a.ThisViewOnly, ColorMode = ImportColorMode.BlackAndWhite };
        if (!document.Link(path, options, view, out var id)) throw new ToolException("OPERATION_FAILED", "Revit could not link the file.");
        var placed = false;
        if (a.RotationDeg != 0 || a.OriginXMm != 0 || a.OriginYMm != 0)
        {
            var instance = document.GetElement(id) as ImportInstance
                ?? new FilteredElementCollector(document).OfClass(typeof(ImportInstance)).Cast<ImportInstance>()
                    .FirstOrDefault(i => ToolUtil.L(i.GetTypeId()) == ToolUtil.L(id));
            if (instance != null)
            {
                if (a.RotationDeg != 0)
                    ElementTransformUtils.RotateElement(document, instance.Id, Line.CreateBound(XYZ.Zero, XYZ.BasisZ), a.RotationDeg * Math.PI / 180.0);
                var move = new XYZ(ToolUtil.Mm(a.OriginXMm), ToolUtil.Mm(a.OriginYMm), 0);
                if (!move.IsZeroLength()) ElementTransformUtils.MoveElement(document, instance.Id, move);
                placed = true;
            }
        }
        return new { linkId = ToolUtil.L(id), path, viewId = ToolUtil.L(view.Id), moved = placed, rotationDeg = a.RotationDeg, originXMm = a.OriginXMm, originYMm = a.OriginYMm };
    }
}

/// <summary>Loads, unloads or reloads a Revit link. Runs outside a transaction.</summary>
public sealed class ManageLinkTool : DirectToolBase<ManageLinkArguments>
{
    public override string Id => McpProtocol.ManageLinkToolId;
    public override string Description => McpProtocol.ManageLinkDescription;
    protected override object Run(UIApplication application, Document document, ManageLinkArguments a, out string summary)
    {
        var type = LinkSupport.FindType(document, a.LinkTypeId, a.Name);
        var action = (a.Action ?? "reload").Trim().ToLowerInvariant();
        string status;
        switch (action)
        {
            case "load": status = LinkSupport.Status(type.Load()); break;
            case "reload": status = LinkSupport.Status(type.Reload()); break;
            case "unload": type.Unload(null); status = "Unloaded"; break;
            default: throw new ToolException("INVALID_ARGUMENT", "action must be load, unload or reload.");
        }
        summary = $"Link {action} done.";
        return new { linkTypeId = ToolUtil.L(type.Id), name = type.Name, action, status, isLoaded = RevitLinkType.IsLoaded(document, type.Id) };
    }
}

public sealed class LinkIfcTool : DirectToolBase<LinkIfcArguments>
{
    public override string Id => McpProtocol.LinkIfcToolId;
    public override string Description => McpProtocol.LinkIfcDescription;
    protected override object Run(UIApplication application, Document document, LinkIfcArguments a, out string summary)
    {
        var ifc = LinkSupport.ExistingFile(a.IfcPath, "IFC file", ".ifc");
        if (string.IsNullOrWhiteSpace(a.RvtPath) || !a.RvtPath.EndsWith(".rvt", StringComparison.OrdinalIgnoreCase))
            throw new ToolException("INVALID_ARGUMENT", "rvtPath must be an absolute .rvt path.");
        var rvt = Path.GetFullPath(a.RvtPath);
        var folder = Path.GetDirectoryName(rvt);
        if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) throw new ToolException("INVALID_ARGUMENT", "The folder of rvtPath does not exist.");
        var result = RevitLinkType.CreateFromIFC(document, ifc, rvt, a.Recreate, new RevitLinkOptions(false));
        if (result == null || result.ElementId == ElementId.InvalidElementId)
            throw new ToolException("OPERATION_FAILED", "Revit could not create the IFC link: " + (result == null ? "no result" : LinkSupport.Status(result)));
        long? instanceId = null;
        if (a.PlaceInstance ?? true)
        {
            using var transaction = new Transaction(document, "Modularis MCP - " + Id);
            transaction.Start();
            instanceId = ToolUtil.L(RevitLinkInstance.Create(document, result.ElementId).Id);
            transaction.Commit();
        }
        summary = "IFC linked.";
        return new { linkTypeId = ToolUtil.L(result.ElementId), instanceId, rvtPath = rvt, status = LinkSupport.Status(result) };
    }
}

public sealed class SyncWithCentralTool : DirectToolBase<SyncWithCentralArguments>
{
    public override string Id => McpProtocol.SyncWithCentralToolId;
    public override string Description => McpProtocol.SyncWithCentralDescription;
    protected override object Run(UIApplication application, Document document, SyncWithCentralArguments a, out string summary)
    {
        LinkSupport.RequireWorkshared(document);
        if (document.IsDetached) throw new ToolException("DETACHED", "The model is detached from central.");
        if (document.IsModifiable) throw new ToolException("BUSY", "A transaction is open in the document.");
        if (string.IsNullOrEmpty(document.PathName)) throw new ToolException("NOT_SAVED", "The model has not been saved yet.");
        var transact = new TransactWithCentralOptions();
        var sync = new SynchronizeWithCentralOptions
        {
            Comment = a.Comment ?? "Modularis MCP",
            Compact = a.Compact,
            SaveLocalAfter = a.SaveLocal ?? true
        };
        if (a.Relinquish ?? true) sync.SetRelinquishOptions(new RelinquishOptions(true));
        document.SynchronizeWithCentral(transact, sync);
        summary = "Synchronised with central.";
        return new { comment = sync.Comment, compact = a.Compact, relinquished = a.Relinquish ?? true, savedLocal = a.SaveLocal ?? true };
    }
}

public sealed class CreateWorksetTool : WriteToolBase<CreateWorksetArguments>
{
    public override string Id => McpProtocol.CreateWorksetToolId;
    public override string Description => McpProtocol.CreateWorksetDescription;
    protected override string Summary => "Workset created.";
    protected override object Apply(Document document, CreateWorksetArguments a)
    {
        LinkSupport.RequireWorkshared(document);
        if (string.IsNullOrWhiteSpace(a.Name)) throw new ToolException("INVALID_ARGUMENT", "name is required.");
        var name = a.Name.Trim();
        if (!WorksetTable.IsWorksetNameUnique(document, name)) throw new ToolException("DUPLICATE", $"A workset named '{name}' already exists.");
        var workset = Workset.Create(document, name);
        return new { worksetId = workset.Id.IntegerValue, name = workset.Name };
    }
}

public sealed class RelinquishOwnershipTool : DirectToolBase<EmptyArguments>
{
    public override string Id => McpProtocol.RelinquishOwnershipToolId;
    public override string Description => McpProtocol.RelinquishOwnershipDescription;
    protected override object Run(UIApplication application, Document document, EmptyArguments a, out string summary)
    {
        LinkSupport.RequireWorkshared(document);
        if (document.IsModifiable) throw new ToolException("BUSY", "A transaction is open in the document.");
        var released = WorksharingUtils.RelinquishOwnership(document, new RelinquishOptions(true), new TransactWithCentralOptions());
        summary = "Ownership relinquished.";
        return new { relinquished = released != null };
    }
}
