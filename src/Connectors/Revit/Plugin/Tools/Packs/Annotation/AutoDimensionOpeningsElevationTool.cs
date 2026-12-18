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

public sealed class AutoDimensionOpeningsElevationTool : AutoDimensionToolBase { public override string Id => McpProtocol.AutoDimensionOpeningsElevationToolId; public override string Description => McpProtocol.AutoDimensionOpeningsElevationDescription; protected override bool Matches(Element e) => e.Category?.Id is not null && (ElementIdCompat.ToInt32(e.Category.Id) is (int)BuiltInCategory.OST_Doors or (int)BuiltInCategory.OST_Windows); }
