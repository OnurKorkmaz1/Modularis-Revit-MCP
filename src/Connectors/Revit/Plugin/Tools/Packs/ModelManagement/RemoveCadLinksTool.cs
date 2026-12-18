using Autodesk.Revit.DB;
using Modularis.Revit.Mcp.Contracts;
using System.Linq;

namespace Modularis.Revit.Mcp.Tools;

/// <summary>Deletes linked (and optionally imported) CAD files. Needs approval.</summary>
public sealed class RemoveCadLinksTool : WriteToolBase<RemoveCadLinksArguments>
{
    public override string Id => McpProtocol.RemoveCadLinksToolId;
    public override string Description => McpProtocol.RemoveCadLinksDescription;
    protected override string Summary => "CAD links removed.";
    protected override object Apply(Document document, RemoveCadLinksArguments a)
    {
        var targets = new FilteredElementCollector(document).OfClass(typeof(ImportInstance)).Cast<ImportInstance>()
            .Where(i => !a.LinkedOnly || i.IsLinked).ToList();
        var names = targets.Select(i => i.Category?.Name ?? i.Name).Take(30).ToList();
        var deleted = targets.Count == 0 ? 0 : document.Delete(targets.Select(i => i.Id).ToList()).Count;
        return new { found = targets.Count, deletedIncludingDependents = deleted, sample = names };
    }
}
