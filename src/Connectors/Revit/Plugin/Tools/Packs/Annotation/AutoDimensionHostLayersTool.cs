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

public sealed class AutoDimensionHostLayersTool : AutoDimensionToolBase { public override string Id => McpProtocol.AutoDimensionHostLayersToolId; public override string Description => McpProtocol.AutoDimensionHostLayersDescription; protected override bool Matches(Element e) => e.Category?.Id is not null && (ElementIdCompat.ToInt32(e.Category.Id) is (int)BuiltInCategory.OST_Walls or (int)BuiltInCategory.OST_Floors or (int)BuiltInCategory.OST_Roofs or (int)BuiltInCategory.OST_Ceilings); }
