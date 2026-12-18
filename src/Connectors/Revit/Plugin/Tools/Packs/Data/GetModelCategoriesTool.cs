using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Tools;

public sealed class GetModelCategoriesTool : IMcpRevitTool
{
    public string Id => McpProtocol.GetModelCategoriesToolId;
    public string Description => McpProtocol.GetModelCategoriesDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        var document = RevitInspectionTools.GetDocument(application, Id);
        if (document == null) return RevitInspectionTools.NoDocument(Id);
        var categories = document.Settings.Categories.Cast<Category>()
            .Where(category => !string.IsNullOrWhiteSpace(category.Name))
            .OrderBy(category => category.Name)
            .Select(category => new { id = ElementIdCompat.ToInt64(category.Id), name = category.Name, type = category.CategoryType.ToString(), isVisibleInUi = category.IsVisibleInUI })
            .ToArray();
        return RevitInspectionTools.Success(Id, $"Returned {categories.Length} model categories.", new { count = categories.Length, categories });
    }
}
