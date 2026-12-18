using System.ComponentModel;
using ModelContextProtocol.Server;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Gateway.Bridge;
using System.Text.Json;

namespace Modularis.Revit.Mcp.Gateway.Tools;

[McpServerToolType]
public sealed class RevitTools
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly RevitBridgeClient _bridgeClient;

    public RevitTools(RevitBridgeClient bridgeClient)
    {
        _bridgeClient = bridgeClient;
    }

    [McpServerTool(Name = McpProtocol.GetRevitStatusToolId, ReadOnly = true, Destructive = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetRevitStatusDescription)]
    public Task<BridgeResponse> GetRevitStatusAsync(CancellationToken cancellationToken)
    {
        return _bridgeClient.InvokeAsync(McpProtocol.GetRevitStatusToolId, "{}", cancellationToken);
    }

    [McpServerTool(Name = McpProtocol.GetProjectInfoToolId, ReadOnly = true, Destructive = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetProjectInfoDescription)]
    public Task<BridgeResponse> GetProjectInfoAsync(CancellationToken cancellationToken) =>
        _bridgeClient.InvokeAsync(McpProtocol.GetProjectInfoToolId, "{}", cancellationToken);

    [McpServerTool(Name = McpProtocol.GetActiveViewToolId, ReadOnly = true, Destructive = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetActiveViewDescription)]
    public Task<BridgeResponse> GetActiveViewAsync(CancellationToken cancellationToken) =>
        _bridgeClient.InvokeAsync(McpProtocol.GetActiveViewToolId, "{}", cancellationToken);

    [McpServerTool(Name = McpProtocol.GetProjectContextToolId, ReadOnly = true, Destructive = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetProjectContextDescription)]
    public Task<BridgeResponse> GetProjectContextAsync(GetProjectContextArguments arguments, CancellationToken cancellationToken) =>
        _bridgeClient.InvokeAsync(McpProtocol.GetProjectContextToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);

    [McpServerTool(Name = McpProtocol.GetElementContextToolId, ReadOnly = true, Destructive = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetElementContextDescription)]
    public Task<BridgeResponse> GetElementContextAsync(GetElementContextArguments arguments, CancellationToken cancellationToken) =>
        _bridgeClient.InvokeAsync(McpProtocol.GetElementContextToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);

    [McpServerTool(Name = McpProtocol.GetProjectStandardsToolId, ReadOnly = true, Destructive = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetProjectStandardsDescription)]
    public Task<BridgeResponse> GetProjectStandardsAsync(GetProjectStandardsArguments arguments, CancellationToken cancellationToken) =>
        _bridgeClient.InvokeAsync(McpProtocol.GetProjectStandardsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);

    [McpServerTool(Name = McpProtocol.GetSelectedElementsToolId, ReadOnly = true, Destructive = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetSelectedElementsDescription)]
    public Task<BridgeResponse> GetSelectedElementsAsync(CancellationToken cancellationToken) =>
        _bridgeClient.InvokeAsync(McpProtocol.GetSelectedElementsToolId, "{}", cancellationToken);

    [McpServerTool(Name = McpProtocol.GetLevelsToolId, ReadOnly = true, Destructive = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetLevelsDescription)]
    public Task<BridgeResponse> GetLevelsAsync(CancellationToken cancellationToken) =>
        _bridgeClient.InvokeAsync(McpProtocol.GetLevelsToolId, "{}", cancellationToken);

    [McpServerTool(Name = McpProtocol.GetElementPropertiesToolId, ReadOnly = true, Destructive = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetElementPropertiesDescription)]
    public Task<BridgeResponse> GetElementPropertiesAsync(GetElementPropertiesArguments arguments, CancellationToken cancellationToken) =>
        _bridgeClient.InvokeAsync(McpProtocol.GetElementPropertiesToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);

    [McpServerTool(Name = McpProtocol.QueryElementsToolId, ReadOnly = true, Destructive = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.QueryElementsDescription)]
    public Task<BridgeResponse> QueryElementsAsync(QueryElementsArguments arguments, CancellationToken cancellationToken) =>
        _bridgeClient.InvokeAsync(McpProtocol.QueryElementsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);

    [McpServerTool(Name = McpProtocol.GetModelCategoriesToolId, ReadOnly = true, Destructive = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetModelCategoriesDescription)]
    public Task<BridgeResponse> GetModelCategoriesAsync(CancellationToken cancellationToken) =>
        _bridgeClient.InvokeAsync(McpProtocol.GetModelCategoriesToolId, "{}", cancellationToken);

    [McpServerTool(Name = McpProtocol.GetFamiliesToolId, ReadOnly = true, Destructive = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetFamiliesDescription)]
    public Task<BridgeResponse> GetFamiliesAsync(CancellationToken cancellationToken) =>
        _bridgeClient.InvokeAsync(McpProtocol.GetFamiliesToolId, "{}", cancellationToken);

    [McpServerTool(Name = McpProtocol.GetViewsToolId, ReadOnly = true, Destructive = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetViewsDescription)]
    public Task<BridgeResponse> GetViewsAsync(CancellationToken cancellationToken) =>
        _bridgeClient.InvokeAsync(McpProtocol.GetViewsToolId, "{}", cancellationToken);

    [McpServerTool(Name = McpProtocol.GetSheetsToolId, ReadOnly = true, Destructive = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetSheetsDescription)]
    public Task<BridgeResponse> GetSheetsAsync(CancellationToken cancellationToken) =>
        _bridgeClient.InvokeAsync(McpProtocol.GetSheetsToolId, "{}", cancellationToken);

    [McpServerTool(Name = McpProtocol.GetSchedulesToolId, ReadOnly = true, Destructive = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetSchedulesDescription)]
    public Task<BridgeResponse> GetSchedulesAsync(CancellationToken cancellationToken) =>
        _bridgeClient.InvokeAsync(McpProtocol.GetSchedulesToolId, "{}", cancellationToken);

    [McpServerTool(Name = McpProtocol.GetWarningsToolId, ReadOnly = true, Destructive = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetWarningsDescription)]
    public Task<BridgeResponse> GetWarningsAsync(CancellationToken cancellationToken) =>
        _bridgeClient.InvokeAsync(McpProtocol.GetWarningsToolId, "{}", cancellationToken);

    [McpServerTool(Name = McpProtocol.GetWorksetsToolId, ReadOnly = true, Destructive = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetWorksetsDescription)]
    public Task<BridgeResponse> GetWorksetsAsync(CancellationToken cancellationToken) =>
        _bridgeClient.InvokeAsync(McpProtocol.GetWorksetsToolId, "{}", cancellationToken);

    [McpServerTool(Name = McpProtocol.GetLinkedModelsToolId, ReadOnly = true, Destructive = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetLinkedModelsDescription)]
    public Task<BridgeResponse> GetLinkedModelsAsync(CancellationToken cancellationToken) =>
        _bridgeClient.InvokeAsync(McpProtocol.GetLinkedModelsToolId, "{}", cancellationToken);

    [McpServerTool(Name = McpProtocol.GetElementsInViewToolId, ReadOnly = true, Destructive = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetElementsInViewDescription)]
    public Task<BridgeResponse> GetElementsInViewAsync(GetElementsInViewArguments arguments, CancellationToken cancellationToken) =>
        _bridgeClient.InvokeAsync(McpProtocol.GetElementsInViewToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);

    [McpServerTool(Name = McpProtocol.GetBoundingBoxesToolId, ReadOnly = true, Destructive = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetBoundingBoxesDescription)]
    public Task<BridgeResponse> GetBoundingBoxesAsync(GetBoundingBoxesArguments arguments, CancellationToken cancellationToken) =>
        _bridgeClient.InvokeAsync(McpProtocol.GetBoundingBoxesToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);

    [McpServerTool(Name = McpProtocol.GetElementLocationsToolId, ReadOnly = true, Destructive = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetElementLocationsDescription)]
    public Task<BridgeResponse> GetElementLocationsAsync(GetElementLocationsArguments arguments, CancellationToken cancellationToken) =>
        _bridgeClient.InvokeAsync(McpProtocol.GetElementLocationsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);

    [McpServerTool(Name = McpProtocol.SelectElementsToolId, ReadOnly = true, Destructive = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.SelectElementsDescription)]
    public Task<BridgeResponse> SelectElementsAsync(SelectElementsArguments arguments, CancellationToken cancellationToken) =>
        _bridgeClient.InvokeAsync(McpProtocol.SelectElementsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);

    [McpServerTool(Name = McpProtocol.IsolateElementsToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.IsolateElementsDescription)]
    public Task<BridgeResponse> IsolateElementsAsync(IsolateElementsArguments arguments, CancellationToken cancellationToken) =>
        _bridgeClient.InvokeAsync(McpProtocol.IsolateElementsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);

    [McpServerTool(Name = McpProtocol.ResetViewIsolationToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.ResetViewIsolationDescription)]
    public Task<BridgeResponse> ResetViewIsolationAsync(ResetViewIsolationArguments arguments, CancellationToken cancellationToken) =>
        _bridgeClient.InvokeAsync(McpProtocol.ResetViewIsolationToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);

    [McpServerTool(Name = McpProtocol.HideElementsToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.HideElementsDescription)]
    public Task<BridgeResponse> HideElementsAsync(HideElementsArguments arguments, CancellationToken cancellationToken) =>
        _bridgeClient.InvokeAsync(McpProtocol.HideElementsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);

    [McpServerTool(Name = McpProtocol.UnhideElementsToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.UnhideElementsDescription)]
    public Task<BridgeResponse> UnhideElementsAsync(UnhideElementsArguments arguments, CancellationToken cancellationToken) =>
        _bridgeClient.InvokeAsync(McpProtocol.UnhideElementsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);

    [McpServerTool(Name = McpProtocol.SetViewStateToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.SetViewStateDescription)]
    public Task<BridgeResponse> SetViewStateAsync(SetViewStateArguments arguments, CancellationToken cancellationToken) =>
        _bridgeClient.InvokeAsync(McpProtocol.SetViewStateToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);

    [McpServerTool(Name = McpProtocol.SetSectionBoxToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.SetSectionBoxDescription)]
    public Task<BridgeResponse> SetSectionBoxAsync(SetSectionBoxArguments arguments, CancellationToken cancellationToken) =>
        _bridgeClient.InvokeAsync(McpProtocol.SetSectionBoxToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);

    [McpServerTool(Name = McpProtocol.Create3DViewToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.Create3DViewDescription)]
    public Task<BridgeResponse> Create3DViewAsync(Create3DViewArguments arguments, CancellationToken cancellationToken) =>
        _bridgeClient.InvokeAsync(McpProtocol.Create3DViewToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);

    [McpServerTool(Name = McpProtocol.DuplicateViewToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.DuplicateViewDescription)]
    public Task<BridgeResponse> DuplicateViewAsync(DuplicateViewArguments arguments, CancellationToken cancellationToken) =>
        _bridgeClient.InvokeAsync(McpProtocol.DuplicateViewToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);

    [McpServerTool(Name = McpProtocol.OverrideGraphicsToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.OverrideGraphicsDescription)]
    public Task<BridgeResponse> OverrideGraphicsAsync(OverrideGraphicsArguments arguments, CancellationToken cancellationToken) =>
        _bridgeClient.InvokeAsync(McpProtocol.OverrideGraphicsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);

    [McpServerTool(Name = McpProtocol.CaptureViewToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CaptureViewDescription)]
    public Task<BridgeResponse> CaptureViewAsync(CaptureViewArguments arguments, CancellationToken cancellationToken) =>
        _bridgeClient.InvokeAsync(McpProtocol.CaptureViewToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);

    [McpServerTool(Name = McpProtocol.GetViewStateToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetViewStateDescription)]
    public Task<BridgeResponse> GetViewStateAsync(GetViewStateArguments arguments, CancellationToken cancellationToken) =>
        _bridgeClient.InvokeAsync(McpProtocol.GetViewStateToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);

    [McpServerTool(Name = McpProtocol.GetElementQuantitiesToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetElementQuantitiesDescription)]
    public Task<BridgeResponse> GetElementQuantitiesAsync(GetElementQuantitiesArguments arguments, CancellationToken cancellationToken) =>
        _bridgeClient.InvokeAsync(McpProtocol.GetElementQuantitiesToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);

    [McpServerTool(Name = McpProtocol.ShowElementsToolId, ReadOnly = true, Destructive = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.ShowElementsDescription)]
    public Task<BridgeResponse> ShowElementsAsync(ShowElementsArguments arguments, CancellationToken cancellationToken) =>
        _bridgeClient.InvokeAsync(McpProtocol.ShowElementsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);

    [McpServerTool(Name = McpProtocol.OpenDocumentToolId, ReadOnly = true, Destructive = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.OpenDocumentDescription)]
    public Task<BridgeResponse> OpenDocumentAsync(OpenDocumentArguments arguments, CancellationToken cancellationToken) =>
        _bridgeClient.InvokeAsync(McpProtocol.OpenDocumentToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);

    [McpServerTool(Name = McpProtocol.SaveDocumentToolId, ReadOnly = false, Destructive = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.SaveDocumentDescription)]
    public Task<BridgeResponse> SaveDocumentAsync(SaveDocumentArguments arguments, CancellationToken cancellationToken) =>
        _bridgeClient.InvokeAsync(McpProtocol.SaveDocumentToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);

    [McpServerTool(Name = McpProtocol.OpenViewToolId, ReadOnly = true, Destructive = false, Idempotent = true,
        UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.OpenViewDescription)]
    public Task<BridgeResponse> OpenViewAsync(OpenViewArguments arguments, CancellationToken cancellationToken) =>
        _bridgeClient.InvokeAsync(McpProtocol.OpenViewToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);

    [McpServerTool(Name = McpProtocol.GetModelStatisticsToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetModelStatisticsDescription)]
    public Task<BridgeResponse> GetModelStatisticsAsync(CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.GetModelStatisticsToolId, "{}", cancellationToken);

    [McpServerTool(Name = McpProtocol.GetUsedFamiliesToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetUsedFamiliesDescription)]
    public Task<BridgeResponse> GetUsedFamiliesAsync(GetUsedFamiliesByCategoryArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.GetUsedFamiliesToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);

    [McpServerTool(Name = McpProtocol.GetElementTypesToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetElementTypesDescription)]
    public Task<BridgeResponse> GetElementTypesAsync(GetElementTypesArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.GetElementTypesToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);

    [McpServerTool(Name = McpProtocol.GetElementClassesToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetElementClassesDescription)]
    public Task<BridgeResponse> GetElementClassesAsync(GetElementClassesArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.GetElementClassesToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);

    [McpServerTool(Name = McpProtocol.GetChildrenToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetChildrenDescription)]
    public Task<BridgeResponse> GetChildrenAsync(GetChildrenForElementsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.GetChildrenToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);

    [McpServerTool(Name = McpProtocol.GetHostsToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetHostsDescription)]
    public Task<BridgeResponse> GetHostsAsync(GetHostElementsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.GetHostsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);

    [McpServerTool(Name = McpProtocol.GetMaterialLayersToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetMaterialLayersDescription)]
    public Task<BridgeResponse> GetMaterialLayersAsync(GetMaterialLayersArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.GetMaterialLayersToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);

    [McpServerTool(Name = McpProtocol.GetBoundaryToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetBoundaryDescription)]
    public Task<BridgeResponse> GetBoundaryAsync(GetBoundaryLinesArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.GetBoundaryToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);

    [McpServerTool(Name = McpProtocol.GetWorksharingInfoToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetWorksharingInfoDescription)]
    public Task<BridgeResponse> GetWorksharingInfoAsync(GetWorksharingInformationArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.GetWorksharingInfoToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);

    [McpServerTool(Name = McpProtocol.GetViewFiltersToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetViewFiltersDescription)]
    public Task<BridgeResponse> GetViewFiltersAsync(GetViewFiltersArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.GetViewFiltersToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);

    [McpServerTool(Name = McpProtocol.GetRoomsToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetRoomsDescription)]
    public Task<BridgeResponse> GetRoomsAsync(GetRoomsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.GetRoomsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);

    [McpServerTool(Name = McpProtocol.GetSpacesToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetSpacesDescription)]
    public Task<BridgeResponse> GetSpacesAsync(GetSpacesArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.GetSpacesToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);

    [McpServerTool(Name = McpProtocol.GetSessionInfoToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetSessionInfoDescription)]
    public Task<BridgeResponse> GetSessionInfoAsync(CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.GetSessionInfoToolId, "{}", cancellationToken);

    [McpServerTool(Name = McpProtocol.GetParameterDefinitionsToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetParameterDefinitionsDescription)]
    public Task<BridgeResponse> GetParameterDefinitionsAsync(GetParameterDefinitionsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.GetParameterDefinitionsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);

    [McpServerTool(Name = McpProtocol.ClearSelectionToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.ClearSelectionDescription)]
    public Task<BridgeResponse> ClearSelectionAsync(CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.ClearSelectionToolId, "{}", cancellationToken);

    [McpServerTool(Name = McpProtocol.GetViewportsToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetViewportsDescription)]
    public Task<BridgeResponse> GetViewportsAsync(GetViewportsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.GetViewportsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);

    [McpServerTool(Name = McpProtocol.GetAnnotationsToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetAnnotationsDescription)]
    public Task<BridgeResponse> GetAnnotationsAsync(GetAnnotationsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.GetAnnotationsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);

    [McpServerTool(Name = McpProtocol.GetInterferenceCandidatesToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    public Task<BridgeResponse> GetInterferenceCandidatesAsync(GetInterferenceCandidatesArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.GetInterferenceCandidatesToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);

    [McpServerTool(Name = McpProtocol.GetFamilyDetailsToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    public Task<BridgeResponse> GetFamilyDetailsAsync(GetFamilyDetailsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.GetFamilyDetailsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);

    [McpServerTool(Name = McpProtocol.GetTagsToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    public Task<BridgeResponse> GetTagsAsync(GetTagsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.GetTagsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.GetTextNotesToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    public Task<BridgeResponse> GetTextNotesAsync(GetTextNotesArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.GetTextNotesToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.GetDimensionTypesToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    public Task<BridgeResponse> GetDimensionTypesAsync(CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.GetDimensionTypesToolId, "{}", cancellationToken);
    [McpServerTool(Name = McpProtocol.CheckModelInterferencesToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    public Task<BridgeResponse> CheckModelInterferencesAsync(CheckModelInterferencesArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CheckModelInterferencesToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.GetElementsByProximityToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    public Task<BridgeResponse> GetElementsByProximityAsync(GetElementsByProximityArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.GetElementsByProximityToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.GetElementGeometryToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetElementGeometryDescription)]
    public Task<BridgeResponse> GetElementGeometryAsync(GetElementGeometryArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.GetElementGeometryToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.JoinGeometryToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.JoinGeometryDescription)]
    public Task<BridgeResponse> JoinGeometryAsync(JoinGeometryArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.JoinGeometryToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateWallToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateWallDescription)]
    public Task<BridgeResponse> CreateWallAsync(CreateWallArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateWallToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateGenericModelToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateGenericModelDescription)]
    public Task<BridgeResponse> CreateGenericModelAsync(CreateGenericModelArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateGenericModelToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateScheduleToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateScheduleDescription)]
    public Task<BridgeResponse> CreateScheduleAsync(CreateScheduleArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateScheduleToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.ModifyScheduleToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.ModifyScheduleDescription)]
    public Task<BridgeResponse> ModifyScheduleAsync(ModifyScheduleArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.ModifyScheduleToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateSharedParameterToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateSharedParameterDescription)]
    public Task<BridgeResponse> CreateSharedParameterAsync(CreateSharedParameterArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateSharedParameterToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.FindFormworkFacesToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.FindFormworkFacesDescription)]
    public Task<BridgeResponse> FindFormworkFacesAsync(FindFormworkFacesArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.FindFormworkFacesToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateFormworkLayersToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateFormworkLayersDescription)]
    public Task<BridgeResponse> CreateFormworkLayersAsync(CreateFormworkLayersArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateFormworkLayersToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.MoveElementsToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.MoveElementsDescription)]
    public Task<BridgeResponse> MoveElementsAsync(MoveElementsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.MoveElementsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.RotateElementsToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.RotateElementsDescription)]
    public Task<BridgeResponse> RotateElementsAsync(RotateElementsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.RotateElementsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CopyElementsToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CopyElementsDescription)]
    public Task<BridgeResponse> CopyElementsAsync(CopyElementsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CopyElementsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.ChangeElementTypeToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.ChangeElementTypeDescription)]
    public Task<BridgeResponse> ChangeElementTypeAsync(ChangeElementTypeArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.ChangeElementTypeToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.RenameElementToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.RenameElementDescription)]
    public Task<BridgeResponse> RenameElementAsync(RenameElementArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.RenameElementToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateSheetToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateSheetDescription)]
    public Task<BridgeResponse> CreateSheetAsync(CreateSheetArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateSheetToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.PlaceViewportToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.PlaceViewportDescription)]
    public Task<BridgeResponse> PlaceViewportAsync(PlaceViewportArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.PlaceViewportToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreatePlanViewToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreatePlanViewDescription)]
    public Task<BridgeResponse> CreatePlanViewAsync(CreatePlanViewArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreatePlanViewToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateSectionViewToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateSectionViewDescription)]
    public Task<BridgeResponse> CreateSectionViewAsync(CreateSectionViewArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateSectionViewToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.ApplyViewTemplateToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.ApplyViewTemplateDescription)]
    public Task<BridgeResponse> ApplyViewTemplateAsync(ApplyViewTemplateArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.ApplyViewTemplateToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.ExportPdfToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.ExportPdfDescription)]
    public Task<BridgeResponse> ExportPdfAsync(ExportPdfArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.ExportPdfToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.ExportIfcToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.ExportIfcDescription)]
    public Task<BridgeResponse> ExportIfcAsync(ExportIfcArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.ExportIfcToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.ExportDwgToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.ExportDwgDescription)]
    public Task<BridgeResponse> ExportDwgAsync(ExportDwgArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.ExportDwgToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.ExportScheduleToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.ExportScheduleDescription)]
    public Task<BridgeResponse> ExportScheduleAsync(ExportScheduleArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.ExportScheduleToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateMaterialToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateMaterialDescription)]
    public Task<BridgeResponse> CreateMaterialAsync(CreateMaterialArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateMaterialToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.SetCompoundStructureToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.SetCompoundStructureDescription)]
    public Task<BridgeResponse> SetCompoundStructureAsync(SetCompoundStructureArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.SetCompoundStructureToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateStructuralElementToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateStructuralElementDescription)]
    public Task<BridgeResponse> CreateStructuralElementAsync(CreateStructuralElementArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateStructuralElementToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateRebarToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateRebarDescription)]
    public Task<BridgeResponse> CreateRebarAsync(CreateRebarArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateRebarToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.BatchToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.BatchDescription)]
    public Task<BridgeResponse> BatchAsync(BatchArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.BatchToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.PurgeUnusedToolId, ReadOnly = false, Destructive = true, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.PurgeUnusedDescription)]
    public Task<BridgeResponse> PurgeUnusedAsync(PurgeUnusedArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.PurgeUnusedToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.SetPhaseToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.SetPhaseDescription)]
    public Task<BridgeResponse> SetPhaseAsync(SetPhaseArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.SetPhaseToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.AssignWorksetToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.AssignWorksetDescription)]
    public Task<BridgeResponse> AssignWorksetAsync(AssignWorksetArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.AssignWorksetToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateLevelToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateLevelDescription)]
    public Task<BridgeResponse> CreateLevelAsync(CreateLevelArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateLevelToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateGridToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateGridDescription)]
    public Task<BridgeResponse> CreateGridAsync(CreateGridArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateGridToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateFloorToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateFloorDescription)]
    public Task<BridgeResponse> CreateFloorAsync(CreateFloorArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateFloorToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateRoomsToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateRoomsDescription)]
    public Task<BridgeResponse> CreateRoomsAsync(CreateRoomsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateRoomsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateRoomsAtPointsToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateRoomsAtPointsDescription)]
    public Task<BridgeResponse> CreateRoomsAtPointsAsync(CreateRoomsAtPointsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateRoomsAtPointsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.MirrorElementsToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.MirrorElementsDescription)]
    public Task<BridgeResponse> MirrorElementsAsync(MirrorElementsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.MirrorElementsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.GroupElementsToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GroupElementsDescription)]
    public Task<BridgeResponse> GroupElementsAsync(GroupElementsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.GroupElementsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateViewFilterToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateViewFilterDescription)]
    public Task<BridgeResponse> CreateViewFilterAsync(CreateViewFilterArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateViewFilterToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.AddRevisionToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.AddRevisionDescription)]
    public Task<BridgeResponse> AddRevisionAsync(AddRevisionArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.AddRevisionToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.RemoveCadLinksToolId, ReadOnly = false, Destructive = true, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.RemoveCadLinksDescription)]
    public Task<BridgeResponse> RemoveCadLinksAsync(RemoveCadLinksArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.RemoveCadLinksToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreatePipeToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreatePipeDescription)]
    public Task<BridgeResponse> CreatePipeAsync(CreatePipeArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreatePipeToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateDuctToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateDuctDescription)]
    public Task<BridgeResponse> CreateDuctAsync(CreateDuctArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateDuctToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.GetMepSystemsToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetMepSystemsDescription)]
    public Task<BridgeResponse> GetMepSystemsAsync(GetMepSystemsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.GetMepSystemsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.UndoLastToolId, ReadOnly = false, Destructive = true, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.UndoLastDescription)]
    public Task<BridgeResponse> UndoLastAsync(UndoLastArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.UndoLastToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.GetOperationResultToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetOperationResultDescription)]
    public Task<BridgeResponse> GetOperationResultAsync(GetOperationResultArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.GetOperationResultToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.GeometryHealthCheckToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GeometryHealthCheckDescription)]
    public Task<BridgeResponse> GeometryHealthCheckAsync(GeometryHealthCheckArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.GeometryHealthCheckToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.SolidBooleanToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.SolidBooleanDescription)]
    public Task<BridgeResponse> SolidBooleanAsync(SolidBooleanArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.SolidBooleanToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.GetElementIntersectionsToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetElementIntersectionsDescription)]
    public Task<BridgeResponse> GetElementIntersectionsAsync(GetElementIntersectionsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.GetElementIntersectionsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.ConvertCoordinatesToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.ConvertCoordinatesDescription)]
    public Task<BridgeResponse> ConvertCoordinatesAsync(ConvertCoordinatesArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.ConvertCoordinatesToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.GetTypePropertiesToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetTypePropertiesDescription)]
    public Task<BridgeResponse> GetTypePropertiesAsync(GetTypePropertiesArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.GetTypePropertiesToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.FindMatchingTypesToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.FindMatchingTypesDescription)]
    public Task<BridgeResponse> FindMatchingTypesAsync(FindMatchingTypesArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.FindMatchingTypesToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.ListUnusedTypesToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.ListUnusedTypesDescription)]
    public Task<BridgeResponse> ListUnusedTypesAsync(ListUnusedTypesArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.ListUnusedTypesToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.GetDependentElementsToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetDependentElementsDescription)]
    public Task<BridgeResponse> GetDependentElementsAsync(GetDependentElementsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.GetDependentElementsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.GetConnectedElementsToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetConnectedElementsDescription)]
    public Task<BridgeResponse> GetConnectedElementsAsync(GetConnectedElementsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.GetConnectedElementsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.GetElementsInRoomToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetElementsInRoomDescription)]
    public Task<BridgeResponse> GetElementsInRoomAsync(GetElementsInRoomArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.GetElementsInRoomToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.GetElementCountToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    public Task<BridgeResponse> GetElementCountAsync(GetElementCountArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.GetElementCountToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.SearchElementsToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    public Task<BridgeResponse> SearchElementsAsync(SearchElementsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.SearchElementsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.GetFamilyTypesToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    public Task<BridgeResponse> GetFamilyTypesAsync(GetFamilyTypesArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.GetFamilyTypesToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.GetFamilyInstancesToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    public Task<BridgeResponse> GetFamilyInstancesAsync(GetFamilyInstancesArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.GetFamilyInstancesToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);

    [McpServerTool(Name = McpProtocol.FamilySessionToolId, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.FamilySessionDescription)]
    public Task<BridgeResponse> FamilySessionAsync(FamilySessionArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.FamilySessionToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.FamilyInspectToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.FamilyInspectDescription)]
    public Task<BridgeResponse> FamilyInspectAsync(FamilyInspectArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.FamilyInspectToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.FamilySearchToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.FamilySearchDescription)]
    public Task<BridgeResponse> FamilySearchAsync(FamilySearchArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.FamilySearchToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.FamilyValidateToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.FamilyValidateDescription)]
    public Task<BridgeResponse> FamilyValidateAsync(FamilyValidateArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.FamilyValidateToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.FamilyParametersToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.FamilyParametersDescription)]
    public Task<BridgeResponse> FamilyParametersAsync(FamilyParametersArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.FamilyParametersToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.FamilyTypesToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.FamilyTypesDescription)]
    public Task<BridgeResponse> FamilyTypesAsync(FamilyTypesArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.FamilyTypesToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.FamilyLibraryToolId, ReadOnly = false, Destructive = true, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.FamilyLibraryDescription)]
    public Task<BridgeResponse> FamilyLibraryAsync(FamilyLibraryArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.FamilyLibraryToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.FamilyPlaceToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.FamilyPlaceDescription)]
    public Task<BridgeResponse> FamilyPlaceAsync(FamilyPlaceArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.FamilyPlaceToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateFamilyFromInstancesToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateFamilyFromInstancesDescription)]
    public Task<BridgeResponse> CreateFamilyFromInstancesAsync(CreateFamilyFromInstancesArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateFamilyFromInstancesToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.ExecuteRevitCodeToolId, ReadOnly = false, Destructive = true, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.ExecuteRevitCodeDescription)]
    public Task<BridgeResponse> ExecuteRevitCodeAsync(ExecuteRevitCodeArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.ExecuteRevitCodeToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.DeleteElementsToolId, ReadOnly = false, Destructive = true, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.DeleteElementsDescription)]
    public Task<BridgeResponse> DeleteElementsAsync(DeleteElementsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.DeleteElementsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.FamilyGeometryToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.FamilyGeometryDescription)]
    public Task<BridgeResponse> FamilyGeometryAsync(FamilyGeometryArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.FamilyGeometryToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.FamilyBuildToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.FamilyBuildDescription)]
    public Task<BridgeResponse> FamilyBuildAsync(FamilyBuildArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.FamilyBuildToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.ListRevitSessionsToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    public Task<BridgeResponse> ListRevitSessionsAsync(CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.ListRevitSessionsToolId, "{}", cancellationToken);
    [McpServerTool(Name = McpProtocol.SetParameterToolId, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    public Task<BridgeResponse> SetParameterAsync(SetParameterArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.SetParameterToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.BatchSetParametersToolId, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    public Task<BridgeResponse> BatchSetParametersAsync(BatchSetParametersArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.BatchSetParametersToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.UpdateTextNotesToolId, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    public Task<BridgeResponse> UpdateTextNotesAsync(UpdateTextNotesArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.UpdateTextNotesToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.GetSpotDimensionsToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    public Task<BridgeResponse> GetSpotDimensionsAsync(GetSpotDimensionsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.GetSpotDimensionsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.FindUntaggedElementsToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    public Task<BridgeResponse> FindUntaggedElementsAsync(FindUntaggedElementsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.FindUntaggedElementsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CheckAnnotationClashesToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    public Task<BridgeResponse> CheckAnnotationClashesAsync(CheckAnnotationClashesArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CheckAnnotationClashesToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.RemoveEmptyTagsToolId, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    public Task<BridgeResponse> RemoveEmptyTagsAsync(RemoveEmptyTagsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.RemoveEmptyTagsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.RemoveAnnotationsInViewToolId, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    public Task<BridgeResponse> RemoveAnnotationsInViewAsync(RemoveAnnotationsInViewArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.RemoveAnnotationsInViewToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateTextNoteToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    public Task<BridgeResponse> CreateTextNoteAsync(CreateTextNoteArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateTextNoteToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateDetailLinesToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    public Task<BridgeResponse> CreateDetailLinesAsync(CreateDetailLinesArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateDetailLinesToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.FindReplaceTextToolId, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    public Task<BridgeResponse> FindReplaceTextAsync(FindReplaceTextArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.FindReplaceTextToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.DeleteHiddenAnnotationsToolId, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    public Task<BridgeResponse> DeleteHiddenAnnotationsAsync(DeleteHiddenAnnotationsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.DeleteHiddenAnnotationsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateLinePatternToolId, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateLinePatternDescription)]
    public Task<BridgeResponse> CreateLinePatternAsync(CreateLinePatternArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateLinePatternToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateLineStyleToolId, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateLineStyleDescription)]
    public Task<BridgeResponse> CreateLineStyleAsync(CreateLineStyleArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateLineStyleToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateTextStyleToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateTextStyleDescription)]
    public Task<BridgeResponse> CreateTextStyleAsync(CreateTextStyleArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateTextStyleToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateDimensionsToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateDimensionsDescription)]
    public Task<BridgeResponse> CreateDimensionsAsync(CreateDimensionsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateDimensionsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.TagElementsToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.TagElementsDescription)]
    public Task<BridgeResponse> TagElementsAsync(TagElementsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.TagElementsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.ToggleGridBubblesToolId, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.ToggleGridBubblesDescription)]
    public Task<BridgeResponse> ToggleGridBubblesAsync(ToggleGridBubblesArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.ToggleGridBubblesToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.SetDatumExtentsToolId, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.SetDatumExtentsDescription)]
    public Task<BridgeResponse> SetDatumExtentsAsync(SetDatumExtentsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.SetDatumExtentsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.AlignAnnotationsToolId, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.AlignAnnotationsDescription)]
    public Task<BridgeResponse> AlignAnnotationsAsync(AlignAnnotationsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.AlignAnnotationsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.AutoDimensionCurtainWallsToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.AutoDimensionCurtainWallsDescription)]
    public Task<BridgeResponse> AutoDimensionCurtainWallsAsync(AutoDimensionArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.AutoDimensionCurtainWallsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.AutoDimensionGridsToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.AutoDimensionGridsDescription)]
    public Task<BridgeResponse> AutoDimensionGridsAsync(AutoDimensionArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.AutoDimensionGridsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.AutoDimensionHostLayersToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.AutoDimensionHostLayersDescription)]
    public Task<BridgeResponse> AutoDimensionHostLayersAsync(AutoDimensionArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.AutoDimensionHostLayersToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.AutoDimensionLevelsToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.AutoDimensionLevelsDescription)]
    public Task<BridgeResponse> AutoDimensionLevelsAsync(AutoDimensionArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.AutoDimensionLevelsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.AutoDimensionOpeningsToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.AutoDimensionOpeningsDescription)]
    public Task<BridgeResponse> AutoDimensionOpeningsAsync(AutoDimensionArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.AutoDimensionOpeningsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.AutoDimensionOpeningsElevationToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.AutoDimensionOpeningsElevationDescription)]
    public Task<BridgeResponse> AutoDimensionOpeningsElevationAsync(AutoDimensionArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.AutoDimensionOpeningsElevationToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.AutoDimensionRoomsToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.AutoDimensionRoomsDescription)]
    public Task<BridgeResponse> AutoDimensionRoomsAsync(AutoDimensionArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.AutoDimensionRoomsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateFilledRegionToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateFilledRegionDescription)]
    public Task<BridgeResponse> CreateFilledRegionAsync(CreateFilledRegionArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateFilledRegionToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateSpotDimensionsToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateSpotDimensionsDescription)]
    public Task<BridgeResponse> CreateSpotDimensionsAsync(CreateSpotDimensionsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateSpotDimensionsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.FitRoomTagsToolId, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.FitRoomTagsDescription)]
    public Task<BridgeResponse> FitRoomTagsAsync(FitRoomTagsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.FitRoomTagsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.ManageKeynotesToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.ManageKeynotesDescription)]
    public Task<BridgeResponse> ManageKeynotesAsync(CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.ManageKeynotesToolId, "{}", cancellationToken);
    [McpServerTool(Name = McpProtocol.ModifyDetailLinesToolId, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.ModifyDetailLinesDescription)]
    public Task<BridgeResponse> ModifyDetailLinesAsync(ModifyDetailLinesArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.ModifyDetailLinesToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.OverrideDimensionsByValueToolId, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.OverrideDimensionsByValueDescription)]
    public Task<BridgeResponse> OverrideDimensionsByValueAsync(OverrideDimensionsByValueArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.OverrideDimensionsByValueToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.SetDatumLeadersToolId, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.SetDatumLeadersDescription)]
    public Task<BridgeResponse> SetDatumLeadersAsync(SetDatumLeadersArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.SetDatumLeadersToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.TagElementsInViewToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.TagElementsInViewDescription)]
    public Task<BridgeResponse> TagElementsInViewAsync(TagElementsInViewArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.TagElementsInViewToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateAdaptiveInstanceToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateAdaptiveInstanceDescription)]
    public Task<BridgeResponse> CreateAdaptiveInstanceAsync(CreateAdaptiveInstanceArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateAdaptiveInstanceToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateOpeningToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateOpeningDescription)]
    public Task<BridgeResponse> CreateOpeningAsync(CreateOpeningArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateOpeningToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateReferencePlaneToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateReferencePlaneDescription)]
    public Task<BridgeResponse> CreateReferencePlaneAsync(CreateReferencePlaneArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateReferencePlaneToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateModelLinesToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateModelLinesDescription)]
    public Task<BridgeResponse> CreateModelLinesAsync(CreateModelLinesArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateModelLinesToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateWorkPlaneToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateWorkPlaneDescription)]
    public Task<BridgeResponse> CreateWorkPlaneAsync(CreateWorkPlaneArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateWorkPlaneToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateRoofToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateRoofDescription)]
    public Task<BridgeResponse> CreateRoofAsync(CreateRoofArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateRoofToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateCeilingToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateCeilingDescription)]
    public Task<BridgeResponse> CreateCeilingAsync(CreateCeilingArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateCeilingToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateStairsToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateStairsDescription)]
    public Task<BridgeResponse> CreateStairsAsync(CreateStairsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateStairsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateRailingToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateRailingDescription)]
    public Task<BridgeResponse> CreateRailingAsync(CreateRailingArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateRailingToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateTopographyToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateTopographyDescription)]
    public Task<BridgeResponse> CreateTopographyAsync(CreateTopographyArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateTopographyToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.AlignElementsToolId, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.AlignElementsDescription)]
    public Task<BridgeResponse> AlignElementsAsync(AlignElementsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.AlignElementsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.SplitElementToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.SplitElementDescription)]
    public Task<BridgeResponse> SplitElementAsync(SplitElementArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.SplitElementToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.TrimExtendElementsToolId, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.TrimExtendElementsDescription)]
    public Task<BridgeResponse> TrimExtendElementsAsync(TrimExtendElementsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.TrimExtendElementsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.PinElementsToolId, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.PinElementsDescription)]
    public Task<BridgeResponse> PinElementsAsync(PinElementsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.PinElementsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.GetProjectLocationToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetProjectLocationDescription)]
    public Task<BridgeResponse> GetProjectLocationAsync(CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.GetProjectLocationToolId, "{}", cancellationToken);
    [McpServerTool(Name = McpProtocol.SetProjectPositionToolId, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.SetProjectPositionDescription)]
    public Task<BridgeResponse> SetProjectPositionAsync(SetProjectPositionArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.SetProjectPositionToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.SetBasePointToolId, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.SetBasePointDescription)]
    public Task<BridgeResponse> SetBasePointAsync(SetBasePointArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.SetBasePointToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.SetProjectInfoToolId, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.SetProjectInfoDescription)]
    public Task<BridgeResponse> SetProjectInfoAsync(SetProjectInfoArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.SetProjectInfoToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.SetProjectUnitsToolId, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.SetProjectUnitsDescription)]
    public Task<BridgeResponse> SetProjectUnitsAsync(SetProjectUnitsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.SetProjectUnitsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.AddRevitLinkToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.AddRevitLinkDescription)]
    public Task<BridgeResponse> AddRevitLinkAsync(AddRevitLinkArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.AddRevitLinkToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.LinkCadToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.LinkCadDescription)]
    public Task<BridgeResponse> LinkCadAsync(LinkCadArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.LinkCadToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.ManageLinkToolId, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.ManageLinkDescription)]
    public Task<BridgeResponse> ManageLinkAsync(ManageLinkArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.ManageLinkToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.LinkIfcToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.LinkIfcDescription)]
    public Task<BridgeResponse> LinkIfcAsync(LinkIfcArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.LinkIfcToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.SyncWithCentralToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.SyncWithCentralDescription)]
    public Task<BridgeResponse> SyncWithCentralAsync(SyncWithCentralArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.SyncWithCentralToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateWorksetToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateWorksetDescription)]
    public Task<BridgeResponse> CreateWorksetAsync(CreateWorksetArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateWorksetToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.RelinquishOwnershipToolId, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.RelinquishOwnershipDescription)]
    public Task<BridgeResponse> RelinquishOwnershipAsync(CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.RelinquishOwnershipToolId, "{}", cancellationToken);
    [McpServerTool(Name = McpProtocol.ResolveWarningsToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.ResolveWarningsDescription)]
    public Task<BridgeResponse> ResolveWarningsAsync(ResolveWarningsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.ResolveWarningsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateCalloutToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateCalloutDescription)]
    public Task<BridgeResponse> CreateCalloutAsync(CreateCalloutArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateCalloutToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateDraftingViewToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateDraftingViewDescription)]
    public Task<BridgeResponse> CreateDraftingViewAsync(CreateDraftingViewArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateDraftingViewToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateLegendToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateLegendDescription)]
    public Task<BridgeResponse> CreateLegendAsync(CreateLegendArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateLegendToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateElevationViewToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateElevationViewDescription)]
    public Task<BridgeResponse> CreateElevationViewAsync(CreateElevationViewArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateElevationViewToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.ApplyColorSchemeToolId, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.ApplyColorSchemeDescription)]
    public Task<BridgeResponse> ApplyColorSchemeAsync(ApplyColorSchemeArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.ApplyColorSchemeToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.ApplyScopeBoxToolId, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.ApplyScopeBoxDescription)]
    public Task<BridgeResponse> ApplyScopeBoxAsync(ApplyScopeBoxArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.ApplyScopeBoxToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.PlaceAlongPathToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.PlaceAlongPathDescription)]
    public Task<BridgeResponse> PlaceAlongPathAsync(PlaceAlongPathArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.PlaceAlongPathToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.AssignChainageToolId, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.AssignChainageDescription)]
    public Task<BridgeResponse> AssignChainageAsync(AssignChainageArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.AssignChainageToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.ExportNwcToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.ExportNwcDescription)]
    public Task<BridgeResponse> ExportNwcAsync(ExportNwcArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.ExportNwcToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.ExportImagesToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.ExportImagesDescription)]
    public Task<BridgeResponse> ExportImagesAsync(ExportImagesArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.ExportImagesToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.ImportParameterDataToolId, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.ImportParameterDataDescription)]
    public Task<BridgeResponse> ImportParameterDataAsync(ImportParameterDataArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.ImportParameterDataToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CopyParameterValuesToolId, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CopyParameterValuesDescription)]
    public Task<BridgeResponse> CopyParameterValuesAsync(CopyParameterValuesArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CopyParameterValuesToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.SetGlobalParameterToolId, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.SetGlobalParameterDescription)]
    public Task<BridgeResponse> SetGlobalParameterAsync(SetGlobalParameterArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.SetGlobalParameterToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.BindParameterToCategoriesToolId, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.BindParameterToCategoriesDescription)]
    public Task<BridgeResponse> BindParameterToCategoriesAsync(BindParameterToCategoriesArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.BindParameterToCategoriesToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.BatchCreateSheetsToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.BatchCreateSheetsDescription)]
    public Task<BridgeResponse> BatchCreateSheetsAsync(BatchCreateSheetsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.BatchCreateSheetsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.ChangeTitleBlockToolId, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.ChangeTitleBlockDescription)]
    public Task<BridgeResponse> ChangeTitleBlockAsync(ChangeTitleBlockArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.ChangeTitleBlockToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.AlignViewportsToolId, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.AlignViewportsDescription)]
    public Task<BridgeResponse> AlignViewportsAsync(AlignViewportsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.AlignViewportsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.PlaceScheduleOnSheetToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.PlaceScheduleOnSheetDescription)]
    public Task<BridgeResponse> PlaceScheduleOnSheetAsync(PlaceScheduleOnSheetArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.PlaceScheduleOnSheetToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.RenameViewsToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.RenameViewsDescription)]
    public Task<BridgeResponse> RenameViewsAsync(RenameViewsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.RenameViewsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateStirrupsToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateStirrupsDescription)]
    public Task<BridgeResponse> CreateStirrupsAsync(CreateStirrupsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateStirrupsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateLongitudinalBarsToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateLongitudinalBarsDescription)]
    public Task<BridgeResponse> CreateLongitudinalBarsAsync(CreateLongitudinalBarsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateLongitudinalBarsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.SetRebarLayoutToolId, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.SetRebarLayoutDescription)]
    public Task<BridgeResponse> SetRebarLayoutAsync(SetRebarLayoutArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.SetRebarLayoutToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.SetRebarCoverToolId, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.SetRebarCoverDescription)]
    public Task<BridgeResponse> SetRebarCoverAsync(SetRebarCoverArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.SetRebarCoverToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.GetRebarQuantitiesToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetRebarQuantitiesDescription)]
    public Task<BridgeResponse> GetRebarQuantitiesAsync(GetRebarQuantitiesArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.GetRebarQuantitiesToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreatePhaseFilterToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreatePhaseFilterDescription)]
    public Task<BridgeResponse> CreatePhaseFilterAsync(CreatePhaseFilterArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreatePhaseFilterToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.SetViewPhaseToolId, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.SetViewPhaseDescription)]
    public Task<BridgeResponse> SetViewPhaseAsync(SetViewPhaseArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.SetViewPhaseToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.GetDesignOptionsToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetDesignOptionsDescription)]
    public Task<BridgeResponse> GetDesignOptionsAsync(GetDesignOptionsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.GetDesignOptionsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.SetCropRegionToolId, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.SetCropRegionDescription)]
    public Task<BridgeResponse> SetCropRegionAsync(SetCropRegionArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.SetCropRegionToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.SetWorksetVisibilityToolId, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.SetWorksetVisibilityDescription)]
    public Task<BridgeResponse> SetWorksetVisibilityAsync(SetWorksetVisibilityArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.SetWorksetVisibilityToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateRevisionCloudToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateRevisionCloudDescription)]
    public Task<BridgeResponse> CreateRevisionCloudAsync(CreateRevisionCloudArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateRevisionCloudToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.PlaceDetailComponentToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.PlaceDetailComponentDescription)]
    public Task<BridgeResponse> PlaceDetailComponentAsync(PlaceDetailComponentArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.PlaceDetailComponentToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateMepFittingToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateMepFittingDescription)]
    public Task<BridgeResponse> CreateMepFittingAsync(CreateMepFittingArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateMepFittingToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.ConnectMepElementsToolId, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.ConnectMepElementsDescription)]
    public Task<BridgeResponse> ConnectMepElementsAsync(ConnectMepElementsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.ConnectMepElementsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.SetPipeSlopeToolId, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.SetPipeSlopeDescription)]
    public Task<BridgeResponse> SetPipeSlopeAsync(SetPipeSlopeArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.SetPipeSlopeToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateCableTrayToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateCableTrayDescription)]
    public Task<BridgeResponse> CreateCableTrayAsync(CreateCableTrayArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateCableTrayToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateConduitToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateConduitDescription)]
    public Task<BridgeResponse> CreateConduitAsync(CreateConduitArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateConduitToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateToposolidToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateToposolidDescription)]
    public Task<BridgeResponse> CreateToposolidAsync(CreateToposolidArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateToposolidToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.LinkPointCloudToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.LinkPointCloudDescription)]
    public Task<BridgeResponse> LinkPointCloudAsync(LinkPointCloudArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.LinkPointCloudToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CheckNamingToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CheckNamingDescription)]
    public Task<BridgeResponse> CheckNamingAsync(CheckNamingArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CheckNamingToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.AuditViewsToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.AuditViewsDescription)]
    public Task<BridgeResponse> AuditViewsAsync(AuditViewsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.AuditViewsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.AuditFamiliesToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.AuditFamiliesDescription)]
    public Task<BridgeResponse> AuditFamiliesAsync(AuditFamiliesArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.AuditFamiliesToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.AuditCadImportsToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.AuditCadImportsDescription)]
    public Task<BridgeResponse> AuditCadImportsAsync(AuditCadImportsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.AuditCadImportsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.GetModelFileReportToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetModelFileReportDescription)]
    public Task<BridgeResponse> GetModelFileReportAsync(GetModelFileReportArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.GetModelFileReportToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.FindClashesToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.FindClashesDescription)]
    public Task<BridgeResponse> FindClashesAsync(FindClashesArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.FindClashesToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CheckoutElementsToolId, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CheckoutElementsDescription)]
    public Task<BridgeResponse> CheckoutElementsAsync(CheckoutElementsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CheckoutElementsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateLocalCopyToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateLocalCopyDescription)]
    public Task<BridgeResponse> CreateLocalCopyAsync(CreateLocalCopyArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateLocalCopyToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.OpenModelDetachedToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.OpenModelDetachedDescription)]
    public Task<BridgeResponse> OpenModelDetachedAsync(OpenModelDetachedArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.OpenModelDetachedToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.GetCadCurvesToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetCadCurvesDescription)]
    public Task<BridgeResponse> GetCadCurvesAsync(GetCadCurvesArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.GetCadCurvesToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.PlaceAdaptiveAlongPathToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.PlaceAdaptiveAlongPathDescription)]
    public Task<BridgeResponse> PlaceAdaptiveAlongPathAsync(PlaceAdaptiveAlongPathArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.PlaceAdaptiveAlongPathToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.PlaceDoorsWindowsToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.PlaceDoorsWindowsDescription)]
    public Task<BridgeResponse> PlaceDoorsWindowsAsync(PlaceDoorsWindowsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.PlaceDoorsWindowsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.FlipDoorsWindowsToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.FlipDoorsWindowsDescription)]
    public Task<BridgeResponse> FlipDoorsWindowsAsync(FlipDoorsWindowsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.FlipDoorsWindowsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.NumberDoorsWindowsToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.NumberDoorsWindowsDescription)]
    public Task<BridgeResponse> NumberDoorsWindowsAsync(NumberDoorsWindowsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.NumberDoorsWindowsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateRoomSeparationLinesToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateRoomSeparationLinesDescription)]
    public Task<BridgeResponse> CreateRoomSeparationLinesAsync(CreateRoomSeparationLinesArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateRoomSeparationLinesToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.NumberRoomsToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.NumberRoomsDescription)]
    public Task<BridgeResponse> NumberRoomsAsync(NumberRoomsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.NumberRoomsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateAreasToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateAreasDescription)]
    public Task<BridgeResponse> CreateAreasAsync(CreateAreasArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateAreasToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.GetAreasToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetAreasDescription)]
    public Task<BridgeResponse> GetAreasAsync(GetAreasArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.GetAreasToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.GetCurtainGridToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetCurtainGridDescription)]
    public Task<BridgeResponse> GetCurtainGridAsync(GetCurtainGridArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.GetCurtainGridToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.EditCurtainGridToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.EditCurtainGridDescription)]
    public Task<BridgeResponse> EditCurtainGridAsync(EditCurtainGridArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.EditCurtainGridToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.EditWallToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.EditWallDescription)]
    public Task<BridgeResponse> EditWallAsync(EditWallArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.EditWallToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateProfileWallToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateProfileWallDescription)]
    public Task<BridgeResponse> CreateProfileWallAsync(CreateProfileWallArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateProfileWallToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateWallSweepToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateWallSweepDescription)]
    public Task<BridgeResponse> CreateWallSweepAsync(CreateWallSweepArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateWallSweepToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateSlopedFloorToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateSlopedFloorDescription)]
    public Task<BridgeResponse> CreateSlopedFloorAsync(CreateSlopedFloorArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateSlopedFloorToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.EditSlabShapeToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.EditSlabShapeDescription)]
    public Task<BridgeResponse> EditSlabShapeAsync(EditSlabShapeArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.EditSlabShapeToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.EditRoofSlopesToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.EditRoofSlopesDescription)]
    public Task<BridgeResponse> EditRoofSlopesAsync(EditRoofSlopesArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.EditRoofSlopesToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateMassToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateMassDescription)]
    public Task<BridgeResponse> CreateMassAsync(CreateMassArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateMassToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.SetSunSettingsToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.SetSunSettingsDescription)]
    public Task<BridgeResponse> SetSunSettingsAsync(SetSunSettingsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.SetSunSettingsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.DuplicateSheetToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.DuplicateSheetDescription)]
    public Task<BridgeResponse> DuplicateSheetAsync(DuplicateSheetArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.DuplicateSheetToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.RenumberSheetsToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.RenumberSheetsDescription)]
    public Task<BridgeResponse> RenumberSheetsAsync(RenumberSheetsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.RenumberSheetsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreatePlaceholderSheetToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreatePlaceholderSheetDescription)]
    public Task<BridgeResponse> CreatePlaceholderSheetAsync(CreatePlaceholderSheetArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreatePlaceholderSheetToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.AssignRevisionToSheetToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.AssignRevisionToSheetDescription)]
    public Task<BridgeResponse> AssignRevisionToSheetAsync(AssignRevisionToSheetArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.AssignRevisionToSheetToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.GetTitleblockParametersToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetTitleblockParametersDescription)]
    public Task<BridgeResponse> GetTitleblockParametersAsync(GetTitleblockParametersArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.GetTitleblockParametersToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.SetTitleblockParametersToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.SetTitleblockParametersDescription)]
    public Task<BridgeResponse> SetTitleblockParametersAsync(SetTitleblockParametersArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.SetTitleblockParametersToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.ListViewTemplatesToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.ListViewTemplatesDescription)]
    public Task<BridgeResponse> ListViewTemplatesAsync(ListViewTemplatesArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.ListViewTemplatesToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateViewTemplateFromViewToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateViewTemplateFromViewDescription)]
    public Task<BridgeResponse> CreateViewTemplateFromViewAsync(CreateViewTemplateFromViewArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateViewTemplateFromViewToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.DuplicateViewTemplateToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.DuplicateViewTemplateDescription)]
    public Task<BridgeResponse> DuplicateViewTemplateAsync(DuplicateViewTemplateArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.DuplicateViewTemplateToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.DeleteViewTemplateToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.DeleteViewTemplateDescription)]
    public Task<BridgeResponse> DeleteViewTemplateAsync(DeleteViewTemplateArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.DeleteViewTemplateToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.SaveSelectionToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.SaveSelectionDescription)]
    public Task<BridgeResponse> SaveSelectionAsync(SaveSelectionArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.SaveSelectionToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.ListSavedSelectionsToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.ListSavedSelectionsDescription)]
    public Task<BridgeResponse> ListSavedSelectionsAsync(ListSavedSelectionsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.ListSavedSelectionsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.LoadSelectionToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.LoadSelectionDescription)]
    public Task<BridgeResponse> LoadSelectionAsync(LoadSelectionArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.LoadSelectionToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.DeleteSavedSelectionToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.DeleteSavedSelectionDescription)]
    public Task<BridgeResponse> DeleteSavedSelectionAsync(DeleteSavedSelectionArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.DeleteSavedSelectionToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.GetGroupsToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetGroupsDescription)]
    public Task<BridgeResponse> GetGroupsAsync(GetGroupsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.GetGroupsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.GetAssembliesToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetAssembliesDescription)]
    public Task<BridgeResponse> GetAssembliesAsync(GetAssembliesArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.GetAssembliesToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.ExportDgnToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.ExportDgnDescription)]
    public Task<BridgeResponse> ExportDgnAsync(ExportDgnArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.ExportDgnToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.ExportDwfToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.ExportDwfDescription)]
    public Task<BridgeResponse> ExportDwfAsync(ExportDwfArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.ExportDwfToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.ExportFbxToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.ExportFbxDescription)]
    public Task<BridgeResponse> ExportFbxAsync(ExportFbxArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.ExportFbxToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.ExportGbxmlToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.ExportGbxmlDescription)]
    public Task<BridgeResponse> ExportGbxmlAsync(ExportGbxmlArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.ExportGbxmlToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.ExportRoomDataToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.ExportRoomDataDescription)]
    public Task<BridgeResponse> ExportRoomDataAsync(ExportRoomDataArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.ExportRoomDataToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.ExportElementsDataToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.ExportElementsDataDescription)]
    public Task<BridgeResponse> ExportElementsDataAsync(ExportElementsDataArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.ExportElementsDataToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateViewSheetSetToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateViewSheetSetDescription)]
    public Task<BridgeResponse> CreateViewSheetSetAsync(CreateViewSheetSetArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateViewSheetSetToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.GetPrintSettingsToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetPrintSettingsDescription)]
    public Task<BridgeResponse> GetPrintSettingsAsync(GetPrintSettingsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.GetPrintSettingsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CreateSpaceToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CreateSpaceDescription)]
    public Task<BridgeResponse> CreateSpaceAsync(CreateSpaceArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CreateSpaceToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.GetRoomOpeningsToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetRoomOpeningsDescription)]
    public Task<BridgeResponse> GetRoomOpeningsAsync(GetRoomOpeningsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.GetRoomOpeningsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.ComputeRoomFinishesToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.ComputeRoomFinishesDescription)]
    public Task<BridgeResponse> ComputeRoomFinishesAsync(ComputeRoomFinishesArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.ComputeRoomFinishesToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.TagAllAreasToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.TagAllAreasDescription)]
    public Task<BridgeResponse> TagAllAreasAsync(TagAllAreasArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.TagAllAreasToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.ListParameterBindingsToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.ListParameterBindingsDescription)]
    public Task<BridgeResponse> ListParameterBindingsAsync(ListParameterBindingsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.ListParameterBindingsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.RemoveParameterBindingToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.RemoveParameterBindingDescription)]
    public Task<BridgeResponse> RemoveParameterBindingAsync(RemoveParameterBindingArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.RemoveParameterBindingToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.ExportSharedParameterFileToolId, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.ExportSharedParameterFileDescription)]
    public Task<BridgeResponse> ExportSharedParameterFileAsync(ExportSharedParameterFileArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.ExportSharedParameterFileToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.SetParameterValueByGuidToolId, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.SetParameterValueByGuidDescription)]
    public Task<BridgeResponse> SetParameterValueByGuidAsync(SetParameterValueByGuidArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.SetParameterValueByGuidToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.AcquireCoordinatesFromLinkToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.AcquireCoordinatesFromLinkDescription)]
    public Task<BridgeResponse> AcquireCoordinatesFromLinkAsync(AcquireCoordinatesFromLinkArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.AcquireCoordinatesFromLinkToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.PublishCoordinatesToLinkToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.PublishCoordinatesToLinkDescription)]
    public Task<BridgeResponse> PublishCoordinatesToLinkAsync(PublishCoordinatesArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.PublishCoordinatesToLinkToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.ImportCadToViewToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.ImportCadToViewDescription)]
    public Task<BridgeResponse> ImportCadToViewAsync(ImportCadToViewArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.ImportCadToViewToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.GetMaterialPropertiesToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetMaterialPropertiesDescription)]
    public Task<BridgeResponse> GetMaterialPropertiesAsync(GetMaterialPropertiesArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.GetMaterialPropertiesToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.SetMaterialIdentityToolId, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.SetMaterialIdentityDescription)]
    public Task<BridgeResponse> SetMaterialIdentityAsync(SetMaterialIdentityArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.SetMaterialIdentityToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.SetMaterialAppearanceToolId, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.SetMaterialAppearanceDescription)]
    public Task<BridgeResponse> SetMaterialAppearanceAsync(SetMaterialAppearanceArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.SetMaterialAppearanceToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.SetMaterialAssetsToolId, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.SetMaterialAssetsDescription)]
    public Task<BridgeResponse> SetMaterialAssetsAsync(SetMaterialAssetsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.SetMaterialAssetsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.DuplicateMaterialToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.DuplicateMaterialDescription)]
    public Task<BridgeResponse> DuplicateMaterialAsync(DuplicateMaterialArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.DuplicateMaterialToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.AssignMaterialToElementToolId, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.AssignMaterialToElementDescription)]
    public Task<BridgeResponse> AssignMaterialToElementAsync(AssignMaterialToElementArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.AssignMaterialToElementToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.GetMaterialTakeoffToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetMaterialTakeoffDescription)]
    public Task<BridgeResponse> GetMaterialTakeoffAsync(GetMaterialTakeoffArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.GetMaterialTakeoffToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.PlaceMepFixturesToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.PlaceMepFixturesDescription)]
    public Task<BridgeResponse> PlaceMepFixturesAsync(PlaceMepFixturesArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.PlaceMepFixturesToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.FindMepDisconnectsToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.FindMepDisconnectsDescription)]
    public Task<BridgeResponse> FindMepDisconnectsAsync(FindMepDisconnectsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.FindMepDisconnectsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.SetMepSystemTypeToolId, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.SetMepSystemTypeDescription)]
    public Task<BridgeResponse> SetMepSystemTypeAsync(SetMepSystemTypeArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.SetMepSystemTypeToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.GetSystemInventoryToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetSystemInventoryDescription)]
    public Task<BridgeResponse> GetSystemInventoryAsync(GetSystemInventoryArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.GetSystemInventoryToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.GetPanelScheduleToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetPanelScheduleDescription)]
    public Task<BridgeResponse> GetPanelScheduleAsync(GetPanelScheduleArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.GetPanelScheduleToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.GetStructuralLoadsToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetStructuralLoadsDescription)]
    public Task<BridgeResponse> GetStructuralLoadsAsync(GetStructuralLoadsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.GetStructuralLoadsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.SetStructuralLoadToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.SetStructuralLoadDescription)]
    public Task<BridgeResponse> SetStructuralLoadAsync(SetStructuralLoadArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.SetStructuralLoadToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.AnalyzeStructuralConnectionsToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.AnalyzeStructuralConnectionsDescription)]
    public Task<BridgeResponse> AnalyzeStructuralConnectionsAsync(AnalyzeStructuralConnectionsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.AnalyzeStructuralConnectionsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.ListRebarToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.ListRebarDescription)]
    public Task<BridgeResponse> ListRebarAsync(ListRebarArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.ListRebarToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.CloseModelToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.CloseModelDescription)]
    public Task<BridgeResponse> CloseModelAsync(CloseModelArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.CloseModelToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.BatchProcessFilesToolId, ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.BatchProcessFilesDescription)]
    public Task<BridgeResponse> BatchProcessFilesAsync(BatchProcessFilesArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.BatchProcessFilesToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.ExtractModelDataToolId, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.ExtractModelDataDescription)]
    public Task<BridgeResponse> ExtractModelDataAsync(ExtractModelDataArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.ExtractModelDataToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.ExtractLevelsAndGridsToolId, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.ExtractLevelsAndGridsDescription)]
    public Task<BridgeResponse> ExtractLevelsAndGridsAsync(ExtractLevelsAndGridsArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.ExtractLevelsAndGridsToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.ExtractGeometrySummaryToolId, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.ExtractGeometrySummaryDescription)]
    public Task<BridgeResponse> ExtractGeometrySummaryAsync(ExtractGeometrySummaryArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.ExtractGeometrySummaryToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);
    [McpServerTool(Name = McpProtocol.GetJobStatusToolId, ReadOnly = true, Destructive = false, Idempotent = true, UseStructuredContent = true, OutputSchemaType = typeof(BridgeResponseSchema))]
    [Description(McpProtocol.GetJobStatusDescription)]
    public Task<BridgeResponse> GetJobStatusAsync(GetJobStatusArguments arguments, CancellationToken cancellationToken) => _bridgeClient.InvokeAsync(McpProtocol.GetJobStatusToolId, JsonSerializer.Serialize(arguments, JsonOptions), cancellationToken);

}
