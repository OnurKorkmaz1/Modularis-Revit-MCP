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

public sealed class AutoDimensionLevelsTool : AutoDimensionToolBase { public override string Id => McpProtocol.AutoDimensionLevelsToolId; public override string Description => McpProtocol.AutoDimensionLevelsDescription; protected override bool Matches(Element e) => e is Level; }
