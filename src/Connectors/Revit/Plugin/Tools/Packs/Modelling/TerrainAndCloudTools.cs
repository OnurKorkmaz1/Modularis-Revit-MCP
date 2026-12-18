using Autodesk.Revit.DB;
using Modularis.Revit.Mcp.Contracts;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Modularis.Revit.Mcp.Tools;

public sealed class CreateToposolidTool : WriteToolBase<CreateToposolidArguments>
{
    public override string Id => McpProtocol.CreateToposolidToolId;
    public override string Description => McpProtocol.CreateToposolidDescription;
    protected override string Summary => "Toposolid created.";
    protected override object Apply(Document document, CreateToposolidArguments a)
    {
        if (a.Boundary == null || a.Boundary.Count < 3) throw new ToolException("INVALID_ARGUMENT", "boundary needs at least 3 points.");
        var points = SiteSupport.Polygon(a.Points, "points");
        if (points.Count > 20000) throw new ToolException("INVALID_ARGUMENT", "At most 20000 points per call.");
        var level = ToolUtil.ResolveLevel(document, a.LevelId, a.LevelName);
        var type = SiteSupport.Pick<ToposolidType>(document, a.TypeId, a.TypeName, "Toposolid type");
        var corners = a.Boundary.Select(p => new XYZ(ToolUtil.Mm(p.XMm), ToolUtil.Mm(p.YMm), level.Elevation)).ToList();
        var loop = SiteSupport.Loop(corners, document.Application.ShortCurveTolerance);
        var toposolid = Toposolid.Create(document, new List<CurveLoop> { loop }, points, type.Id, level.Id);
        return new { toposolidId = ToolUtil.L(toposolid.Id), type = type.Name, level = level.Name, pointCount = points.Count };
    }
}

public sealed class LinkPointCloudTool : WriteToolBase<LinkPointCloudArguments>
{
    public override string Id => McpProtocol.LinkPointCloudToolId;
    public override string Description => McpProtocol.LinkPointCloudDescription;
    protected override string Summary => "Point cloud linked.";
    protected override object Apply(Document document, LinkPointCloudArguments a)
    {
        var path = LinkSupport.ExistingFile(a.Path, "Point cloud", ".rcp", ".rcs");
        var engine = System.IO.Path.GetExtension(path).TrimStart('.').ToLowerInvariant();
        var type = PointCloudType.Create(document, engine, path);
        var transform = Transform.CreateTranslation(new XYZ(ToolUtil.Mm(a.XMm), ToolUtil.Mm(a.YMm), ToolUtil.Mm(a.ZMm)));
        if (Math.Abs(a.RotationDeg) > 1e-9) transform = transform.Multiply(Transform.CreateRotation(XYZ.BasisZ, a.RotationDeg * Math.PI / 180.0));
        var instance = PointCloudInstance.Create(document, type.Id, transform);
        return new { pointCloudTypeId = ToolUtil.L(type.Id), instanceId = ToolUtil.L(instance.Id), path };
    }
}
