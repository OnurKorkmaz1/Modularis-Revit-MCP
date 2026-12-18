using System;
using System.Collections.Generic;
using System.Linq;

namespace Modularis.Revit.Mcp.Contracts;

/// <summary>Risk class of a Revit tool. FamilyModify edits a background family document only, never the project.</summary>
public enum McpToolRiskClass
{
    ReadOnly,
    UIAction,
    ModelModify,
    FamilyModify,
    Destructive
}

/// <summary>Pack keys. Display names live in the plug-in's ToolPackCatalog.</summary>
public static class McpToolPacks
{
    public const string Connection = "Connection";
    public const string Annotation = "Annotation";
    public const string Coordination = "Coordination";
    public const string Data = "Data";
    public const string FamilyEditor = "FamilyEditor";
    public const string IssueExport = "IssueExport";
    public const string Mep = "Mep";
    public const string ModelManagement = "ModelManagement";
    public const string Modelling = "Modelling";
    public const string Reporting = "Reporting";
    public const string Selection = "Selection";
    public const string Structural = "Structural";
    public const string Sustainability = "Sustainability";
    public const string ViewsSheets = "ViewsSheets";
    public const string Warnings = "Warnings";

    public static IReadOnlyList<string> All { get; } = new[]
    {
        Connection, Annotation, Coordination, Data, FamilyEditor, IssueExport, Mep, ModelManagement, Modelling, Reporting, Selection, Structural, Sustainability, ViewsSheets, Warnings
    };
}

public sealed class McpToolMetadata
{
    public McpToolMetadata(string id, string pack, McpToolRiskClass risk, bool supportsDryRun, bool requiresTransaction, bool requiresApproval)
    {
        Id = id; Pack = pack; Risk = risk; SupportsDryRun = supportsDryRun; RequiresTransaction = requiresTransaction; RequiresApproval = requiresApproval;
    }

    public string Id { get; }
    public string Pack { get; }
    public McpToolRiskClass Risk { get; }
    public bool SupportsDryRun { get; }
    public bool RequiresTransaction { get; }
    public bool RequiresApproval { get; }

    public bool ReadOnly => Risk == McpToolRiskClass.ReadOnly;
    public bool ModifiesModel => Risk is McpToolRiskClass.ModelModify or McpToolRiskClass.Destructive;
}

/// <summary>
/// The single source of tool metadata: pack, risk, dry-run, transaction and approval for every Revit tool.
/// Tool classes, the tool catalogue (search_tools), the pack catalogue and the MCP Connect panel all read from here.
/// A new tool needs one line here plus its ID and description in McpProtocol.
/// </summary>
public static class McpToolMetadataTable
{
    private static McpToolMetadata T(string id, string pack, McpToolRiskClass risk, bool dryRun, bool transaction, bool approval = false) =>
        new(id, pack, risk, dryRun, transaction, approval);

    public static IReadOnlyList<McpToolMetadata> All { get; } = new[]
    {
        // Annotation
        T(McpProtocol.AlignAnnotationsToolId, McpToolPacks.Annotation, McpToolRiskClass.ModelModify, dryRun: false, transaction: true),
        T(McpProtocol.AutoDimensionCurtainWallsToolId, McpToolPacks.Annotation, McpToolRiskClass.ModelModify, dryRun: false, transaction: true),
        T(McpProtocol.AutoDimensionGridsToolId, McpToolPacks.Annotation, McpToolRiskClass.ModelModify, dryRun: false, transaction: true),
        T(McpProtocol.AutoDimensionHostLayersToolId, McpToolPacks.Annotation, McpToolRiskClass.ModelModify, dryRun: false, transaction: true),
        T(McpProtocol.AutoDimensionLevelsToolId, McpToolPacks.Annotation, McpToolRiskClass.ModelModify, dryRun: false, transaction: true),
        T(McpProtocol.AutoDimensionOpeningsToolId, McpToolPacks.Annotation, McpToolRiskClass.ModelModify, dryRun: false, transaction: true),
        T(McpProtocol.AutoDimensionOpeningsElevationToolId, McpToolPacks.Annotation, McpToolRiskClass.ModelModify, dryRun: false, transaction: true),
        T(McpProtocol.AutoDimensionRoomsToolId, McpToolPacks.Annotation, McpToolRiskClass.ModelModify, dryRun: false, transaction: true),
        T(McpProtocol.CheckAnnotationClashesToolId, McpToolPacks.Annotation, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.CreateDetailLinesToolId, McpToolPacks.Annotation, McpToolRiskClass.ModelModify, dryRun: false, transaction: true),
        T(McpProtocol.CreateDimensionsToolId, McpToolPacks.Annotation, McpToolRiskClass.ModelModify, dryRun: false, transaction: true),
        T(McpProtocol.CreateFilledRegionToolId, McpToolPacks.Annotation, McpToolRiskClass.ModelModify, dryRun: false, transaction: true),
        T(McpProtocol.CreateLinePatternToolId, McpToolPacks.Annotation, McpToolRiskClass.ModelModify, dryRun: false, transaction: true),
        T(McpProtocol.CreateLineStyleToolId, McpToolPacks.Annotation, McpToolRiskClass.ModelModify, dryRun: false, transaction: true),
        T(McpProtocol.CreateSpotDimensionsToolId, McpToolPacks.Annotation, McpToolRiskClass.ModelModify, dryRun: false, transaction: true),
        T(McpProtocol.CreateTextNoteToolId, McpToolPacks.Annotation, McpToolRiskClass.ModelModify, dryRun: false, transaction: true),
        T(McpProtocol.CreateTextStyleToolId, McpToolPacks.Annotation, McpToolRiskClass.ModelModify, dryRun: false, transaction: true),
        T(McpProtocol.DeleteHiddenAnnotationsToolId, McpToolPacks.Annotation, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.FindReplaceTextToolId, McpToolPacks.Annotation, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.FindUntaggedElementsToolId, McpToolPacks.Annotation, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.FitRoomTagsToolId, McpToolPacks.Annotation, McpToolRiskClass.ModelModify, dryRun: false, transaction: true),
        T(McpProtocol.GetAnnotationsToolId, McpToolPacks.Annotation, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.GetDimensionTypesToolId, McpToolPacks.Annotation, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.GetSpotDimensionsToolId, McpToolPacks.Annotation, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.GetTagsToolId, McpToolPacks.Annotation, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.GetTextNotesToolId, McpToolPacks.Annotation, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.ManageKeynotesToolId, McpToolPacks.Annotation, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.ModifyDetailLinesToolId, McpToolPacks.Annotation, McpToolRiskClass.ModelModify, dryRun: false, transaction: true),
        T(McpProtocol.OverrideDimensionsByValueToolId, McpToolPacks.Annotation, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.RemoveAnnotationsInViewToolId, McpToolPacks.Annotation, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.RemoveEmptyTagsToolId, McpToolPacks.Annotation, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.SetDatumExtentsToolId, McpToolPacks.Annotation, McpToolRiskClass.ModelModify, dryRun: false, transaction: true),
        T(McpProtocol.SetDatumLeadersToolId, McpToolPacks.Annotation, McpToolRiskClass.ModelModify, dryRun: false, transaction: true),
        T(McpProtocol.TagElementsToolId, McpToolPacks.Annotation, McpToolRiskClass.ModelModify, dryRun: false, transaction: true),
        T(McpProtocol.TagElementsInViewToolId, McpToolPacks.Annotation, McpToolRiskClass.ModelModify, dryRun: false, transaction: true),
        T(McpProtocol.ToggleGridBubblesToolId, McpToolPacks.Annotation, McpToolRiskClass.ModelModify, dryRun: false, transaction: true),
        T(McpProtocol.UpdateTextNotesToolId, McpToolPacks.Annotation, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),

        // Connection
        T(McpProtocol.GetProjectContextToolId, McpToolPacks.Connection, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.GetRevitStatusToolId, McpToolPacks.Connection, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.GetSessionInfoToolId, McpToolPacks.Connection, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.ListRevitSessionsToolId, McpToolPacks.Connection, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),

        // Coordination
        T(McpProtocol.CheckModelInterferencesToolId, McpToolPacks.Coordination, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.GetChildrenToolId, McpToolPacks.Coordination, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.GetElementsByProximityToolId, McpToolPacks.Coordination, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.GetHostsToolId, McpToolPacks.Coordination, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.GetElementIntersectionsToolId, McpToolPacks.Coordination, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.GetDependentElementsToolId, McpToolPacks.Coordination, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.GetConnectedElementsToolId, McpToolPacks.Coordination, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.GetElementsInRoomToolId, McpToolPacks.Coordination, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.GetInterferenceCandidatesToolId, McpToolPacks.Coordination, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.GetLinkedModelsToolId, McpToolPacks.Coordination, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),

        // Data
        T(McpProtocol.BatchSetParametersToolId, McpToolPacks.Data, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.GetActiveViewToolId, McpToolPacks.Data, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.GetBoundaryToolId, McpToolPacks.Data, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.GetBoundingBoxesToolId, McpToolPacks.Data, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.GetElementGeometryToolId, McpToolPacks.Data, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.JoinGeometryToolId, McpToolPacks.Modelling, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.CreateWallToolId, McpToolPacks.Modelling, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.CreateGenericModelToolId, McpToolPacks.Modelling, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.CreateScheduleToolId, McpToolPacks.ViewsSheets, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.ModifyScheduleToolId, McpToolPacks.ViewsSheets, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.CreateSharedParameterToolId, McpToolPacks.Data, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.FindFormworkFacesToolId, McpToolPacks.Modelling, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.CreateFormworkLayersToolId, McpToolPacks.Modelling, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.MoveElementsToolId, McpToolPacks.Modelling, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.RotateElementsToolId, McpToolPacks.Modelling, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.CopyElementsToolId, McpToolPacks.Modelling, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.ChangeElementTypeToolId, McpToolPacks.Modelling, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.RenameElementToolId, McpToolPacks.Modelling, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.CreateSheetToolId, McpToolPacks.ViewsSheets, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.PlaceViewportToolId, McpToolPacks.ViewsSheets, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.CreatePlanViewToolId, McpToolPacks.ViewsSheets, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.CreateSectionViewToolId, McpToolPacks.ViewsSheets, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.ApplyViewTemplateToolId, McpToolPacks.ViewsSheets, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.ExportPdfToolId, McpToolPacks.IssueExport, McpToolRiskClass.UIAction, dryRun: false, transaction: false),
        T(McpProtocol.ExportIfcToolId, McpToolPacks.IssueExport, McpToolRiskClass.UIAction, dryRun: false, transaction: false),
        T(McpProtocol.ExportDwgToolId, McpToolPacks.IssueExport, McpToolRiskClass.UIAction, dryRun: false, transaction: false),
        T(McpProtocol.ExportScheduleToolId, McpToolPacks.IssueExport, McpToolRiskClass.UIAction, dryRun: false, transaction: false),
        T(McpProtocol.CreateMaterialToolId, McpToolPacks.ModelManagement, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.SetCompoundStructureToolId, McpToolPacks.ModelManagement, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.CreateStructuralElementToolId, McpToolPacks.Structural, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.CreateRebarToolId, McpToolPacks.Structural, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.BatchToolId, McpToolPacks.ModelManagement, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.PurgeUnusedToolId, McpToolPacks.ModelManagement, McpToolRiskClass.ModelModify, dryRun: true, transaction: true, approval: true),
        T(McpProtocol.SetPhaseToolId, McpToolPacks.ModelManagement, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.AssignWorksetToolId, McpToolPacks.ModelManagement, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.CreateLevelToolId, McpToolPacks.Modelling, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.CreateGridToolId, McpToolPacks.Modelling, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.CreateFloorToolId, McpToolPacks.Modelling, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.CreateRoomsToolId, McpToolPacks.Modelling, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.CreateRoomsAtPointsToolId, McpToolPacks.Modelling, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.MirrorElementsToolId, McpToolPacks.Modelling, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.GroupElementsToolId, McpToolPacks.Modelling, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.CreateViewFilterToolId, McpToolPacks.ViewsSheets, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.AddRevisionToolId, McpToolPacks.ViewsSheets, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.RemoveCadLinksToolId, McpToolPacks.ModelManagement, McpToolRiskClass.ModelModify, dryRun: true, transaction: true, approval: true),
        T(McpProtocol.CreatePipeToolId, McpToolPacks.Mep, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.CreateDuctToolId, McpToolPacks.Mep, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.GetMepSystemsToolId, McpToolPacks.Mep, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.CloseModelToolId, McpToolPacks.ModelManagement, McpToolRiskClass.UIAction, dryRun: false, transaction: false),
        T(McpProtocol.BatchProcessFilesToolId, McpToolPacks.ModelManagement, McpToolRiskClass.UIAction, dryRun: false, transaction: false, approval: true),
        T(McpProtocol.ExtractModelDataToolId, McpToolPacks.Data, McpToolRiskClass.UIAction, dryRun: false, transaction: false),
        T(McpProtocol.ExtractLevelsAndGridsToolId, McpToolPacks.Data, McpToolRiskClass.UIAction, dryRun: false, transaction: false),
        T(McpProtocol.ExtractGeometrySummaryToolId, McpToolPacks.Data, McpToolRiskClass.UIAction, dryRun: false, transaction: false),
        T(McpProtocol.GetJobStatusToolId, McpToolPacks.ModelManagement, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.PlaceMepFixturesToolId, McpToolPacks.Mep, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.FindMepDisconnectsToolId, McpToolPacks.Mep, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.SetMepSystemTypeToolId, McpToolPacks.Mep, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.GetSystemInventoryToolId, McpToolPacks.Mep, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.GetPanelScheduleToolId, McpToolPacks.Mep, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.GetStructuralLoadsToolId, McpToolPacks.Structural, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.SetStructuralLoadToolId, McpToolPacks.Structural, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.AnalyzeStructuralConnectionsToolId, McpToolPacks.Structural, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.ListRebarToolId, McpToolPacks.Structural, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.CreateSpaceToolId, McpToolPacks.Mep, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.GetRoomOpeningsToolId, McpToolPacks.Reporting, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.ComputeRoomFinishesToolId, McpToolPacks.Reporting, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.CreateRoomFinishesToolId, McpToolPacks.Modelling, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.ListSavedToolsToolId, McpToolPacks.Reporting, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.RunSavedToolToolId, McpToolPacks.Modelling, McpToolRiskClass.ModelModify, dryRun: true, transaction: true, approval: true),
        T(McpProtocol.TagAllAreasToolId, McpToolPacks.Annotation, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.ListParameterBindingsToolId, McpToolPacks.Data, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.RemoveParameterBindingToolId, McpToolPacks.Data, McpToolRiskClass.ModelModify, dryRun: true, transaction: true, approval: true),
        T(McpProtocol.ExportSharedParameterFileToolId, McpToolPacks.IssueExport, McpToolRiskClass.UIAction, dryRun: false, transaction: false),
        T(McpProtocol.SetParameterValueByGuidToolId, McpToolPacks.Data, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.AcquireCoordinatesFromLinkToolId, McpToolPacks.Coordination, McpToolRiskClass.ModelModify, dryRun: true, transaction: true, approval: true),
        T(McpProtocol.PublishCoordinatesToLinkToolId, McpToolPacks.Coordination, McpToolRiskClass.ModelModify, dryRun: true, transaction: true, approval: true),
        T(McpProtocol.ImportCadToViewToolId, McpToolPacks.Coordination, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.GetMaterialPropertiesToolId, McpToolPacks.Data, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.SetMaterialIdentityToolId, McpToolPacks.Data, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.SetMaterialAppearanceToolId, McpToolPacks.Data, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.SetMaterialAssetsToolId, McpToolPacks.Data, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.DuplicateMaterialToolId, McpToolPacks.Data, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.AssignMaterialToElementToolId, McpToolPacks.Data, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.GetMaterialTakeoffToolId, McpToolPacks.Reporting, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.DuplicateSheetToolId, McpToolPacks.ViewsSheets, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.RenumberSheetsToolId, McpToolPacks.ViewsSheets, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.CreatePlaceholderSheetToolId, McpToolPacks.ViewsSheets, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.AssignRevisionToSheetToolId, McpToolPacks.ViewsSheets, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.GetTitleblockParametersToolId, McpToolPacks.ViewsSheets, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.SetTitleblockParametersToolId, McpToolPacks.ViewsSheets, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.ListViewTemplatesToolId, McpToolPacks.ViewsSheets, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.CreateViewTemplateFromViewToolId, McpToolPacks.ViewsSheets, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.DuplicateViewTemplateToolId, McpToolPacks.ViewsSheets, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.DeleteViewTemplateToolId, McpToolPacks.ViewsSheets, McpToolRiskClass.ModelModify, dryRun: true, transaction: true, approval: true),
        T(McpProtocol.SaveSelectionToolId, McpToolPacks.Selection, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.ListSavedSelectionsToolId, McpToolPacks.Selection, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.LoadSelectionToolId, McpToolPacks.Selection, McpToolRiskClass.UIAction, dryRun: false, transaction: false),
        T(McpProtocol.DeleteSavedSelectionToolId, McpToolPacks.Selection, McpToolRiskClass.ModelModify, dryRun: true, transaction: true, approval: true),
        T(McpProtocol.GetGroupsToolId, McpToolPacks.Data, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.GetAssembliesToolId, McpToolPacks.Data, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.ExportDgnToolId, McpToolPacks.IssueExport, McpToolRiskClass.UIAction, dryRun: false, transaction: false),
        T(McpProtocol.ExportDwfToolId, McpToolPacks.IssueExport, McpToolRiskClass.UIAction, dryRun: false, transaction: false),
        T(McpProtocol.ExportFbxToolId, McpToolPacks.IssueExport, McpToolRiskClass.UIAction, dryRun: false, transaction: false),
        T(McpProtocol.ExportGbxmlToolId, McpToolPacks.IssueExport, McpToolRiskClass.UIAction, dryRun: false, transaction: false),
        T(McpProtocol.ExportRoomDataToolId, McpToolPacks.IssueExport, McpToolRiskClass.UIAction, dryRun: false, transaction: false),
        T(McpProtocol.ExportElementsDataToolId, McpToolPacks.IssueExport, McpToolRiskClass.UIAction, dryRun: false, transaction: false),
        T(McpProtocol.CreateViewSheetSetToolId, McpToolPacks.ViewsSheets, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.GetPrintSettingsToolId, McpToolPacks.ViewsSheets, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.EditWallToolId, McpToolPacks.Modelling, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.CreateProfileWallToolId, McpToolPacks.Modelling, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.CreateWallSweepToolId, McpToolPacks.Modelling, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.CreateSlopedFloorToolId, McpToolPacks.Modelling, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.EditSlabShapeToolId, McpToolPacks.Modelling, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.EditRoofSlopesToolId, McpToolPacks.Modelling, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.CreateMassToolId, McpToolPacks.Modelling, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.SetSunSettingsToolId, McpToolPacks.ViewsSheets, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.PlaceDoorsWindowsToolId, McpToolPacks.Modelling, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.FlipDoorsWindowsToolId, McpToolPacks.Modelling, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.NumberDoorsWindowsToolId, McpToolPacks.Modelling, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.CreateRoomSeparationLinesToolId, McpToolPacks.Modelling, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.NumberRoomsToolId, McpToolPacks.Modelling, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.CreateAreasToolId, McpToolPacks.Modelling, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.GetAreasToolId, McpToolPacks.Data, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.GetCurtainGridToolId, McpToolPacks.Data, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.EditCurtainGridToolId, McpToolPacks.Modelling, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.GetCadCurvesToolId, McpToolPacks.ModelManagement, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.PlaceAdaptiveAlongPathToolId, McpToolPacks.Modelling, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.FindClashesToolId, McpToolPacks.Coordination, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.CheckoutElementsToolId, McpToolPacks.ModelManagement, McpToolRiskClass.UIAction, dryRun: false, transaction: false),
        T(McpProtocol.CreateLocalCopyToolId, McpToolPacks.ModelManagement, McpToolRiskClass.UIAction, dryRun: false, transaction: false),
        T(McpProtocol.OpenModelDetachedToolId, McpToolPacks.ModelManagement, McpToolRiskClass.UIAction, dryRun: false, transaction: false, approval: true),
        T(McpProtocol.CheckNamingToolId, McpToolPacks.ModelManagement, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.AuditViewsToolId, McpToolPacks.ModelManagement, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.AuditFamiliesToolId, McpToolPacks.ModelManagement, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.AuditCadImportsToolId, McpToolPacks.ModelManagement, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.GetModelFileReportToolId, McpToolPacks.ModelManagement, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.CreateMepFittingToolId, McpToolPacks.Mep, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.ConnectMepElementsToolId, McpToolPacks.Mep, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.SetPipeSlopeToolId, McpToolPacks.Mep, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.CreateCableTrayToolId, McpToolPacks.Mep, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.CreateConduitToolId, McpToolPacks.Mep, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.CreateToposolidToolId, McpToolPacks.Modelling, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.LinkPointCloudToolId, McpToolPacks.ModelManagement, McpToolRiskClass.ModelModify, dryRun: false, transaction: true),
        T(McpProtocol.SetCropRegionToolId, McpToolPacks.ViewsSheets, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.SetWorksetVisibilityToolId, McpToolPacks.ViewsSheets, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.CreateRevisionCloudToolId, McpToolPacks.ViewsSheets, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.PlaceDetailComponentToolId, McpToolPacks.Annotation, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.CreateStirrupsToolId, McpToolPacks.Structural, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.CreateLongitudinalBarsToolId, McpToolPacks.Structural, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.SetRebarLayoutToolId, McpToolPacks.Structural, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.SetRebarCoverToolId, McpToolPacks.Structural, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.GetRebarQuantitiesToolId, McpToolPacks.Structural, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.CreatePhaseFilterToolId, McpToolPacks.ModelManagement, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.SetViewPhaseToolId, McpToolPacks.ViewsSheets, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.GetDesignOptionsToolId, McpToolPacks.ModelManagement, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.BatchCreateSheetsToolId, McpToolPacks.ViewsSheets, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.ChangeTitleBlockToolId, McpToolPacks.ViewsSheets, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.AlignViewportsToolId, McpToolPacks.ViewsSheets, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.PlaceScheduleOnSheetToolId, McpToolPacks.ViewsSheets, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.RenameViewsToolId, McpToolPacks.ViewsSheets, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.PlaceAlongPathToolId, McpToolPacks.Modelling, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.AssignChainageToolId, McpToolPacks.Data, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.ExportNwcToolId, McpToolPacks.IssueExport, McpToolRiskClass.UIAction, dryRun: false, transaction: false),
        T(McpProtocol.ExportImagesToolId, McpToolPacks.IssueExport, McpToolRiskClass.UIAction, dryRun: false, transaction: false),
        T(McpProtocol.ImportParameterDataToolId, McpToolPacks.Data, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.CopyParameterValuesToolId, McpToolPacks.Data, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.SetGlobalParameterToolId, McpToolPacks.Data, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.BindParameterToCategoriesToolId, McpToolPacks.Data, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.CreateAdaptiveInstanceToolId, McpToolPacks.Modelling, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.CreateOpeningToolId, McpToolPacks.Modelling, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.CreateReferencePlaneToolId, McpToolPacks.Modelling, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.CreateModelLinesToolId, McpToolPacks.Modelling, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.CreateWorkPlaneToolId, McpToolPacks.Modelling, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.CreateRoofToolId, McpToolPacks.Modelling, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.CreateCeilingToolId, McpToolPacks.Modelling, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.CreateStairsToolId, McpToolPacks.Modelling, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.CreateRailingToolId, McpToolPacks.Modelling, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.CreateTopographyToolId, McpToolPacks.Modelling, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.AlignElementsToolId, McpToolPacks.Modelling, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.SplitElementToolId, McpToolPacks.Modelling, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.TrimExtendElementsToolId, McpToolPacks.Modelling, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.PinElementsToolId, McpToolPacks.Modelling, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.GetProjectLocationToolId, McpToolPacks.Data, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.SetProjectPositionToolId, McpToolPacks.Data, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.SetBasePointToolId, McpToolPacks.Data, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.SetProjectInfoToolId, McpToolPacks.Data, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.SetProjectUnitsToolId, McpToolPacks.Data, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.AddRevitLinkToolId, McpToolPacks.ModelManagement, McpToolRiskClass.ModelModify, dryRun: false, transaction: true),
        T(McpProtocol.LinkCadToolId, McpToolPacks.ModelManagement, McpToolRiskClass.ModelModify, dryRun: false, transaction: true),
        T(McpProtocol.ManageLinkToolId, McpToolPacks.ModelManagement, McpToolRiskClass.UIAction, dryRun: false, transaction: false),
        T(McpProtocol.LinkIfcToolId, McpToolPacks.ModelManagement, McpToolRiskClass.UIAction, dryRun: false, transaction: false),
        T(McpProtocol.SyncWithCentralToolId, McpToolPacks.ModelManagement, McpToolRiskClass.UIAction, dryRun: false, transaction: false, approval: true),
        T(McpProtocol.CreateWorksetToolId, McpToolPacks.ModelManagement, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.RelinquishOwnershipToolId, McpToolPacks.ModelManagement, McpToolRiskClass.UIAction, dryRun: false, transaction: false),
        T(McpProtocol.ResolveWarningsToolId, McpToolPacks.Warnings, McpToolRiskClass.ModelModify, dryRun: true, transaction: true, approval: true),
        T(McpProtocol.CreateCalloutToolId, McpToolPacks.ViewsSheets, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.CreateDraftingViewToolId, McpToolPacks.ViewsSheets, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.CreateLegendToolId, McpToolPacks.ViewsSheets, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.CreateElevationViewToolId, McpToolPacks.ViewsSheets, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.ApplyColorSchemeToolId, McpToolPacks.ViewsSheets, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.ApplyScopeBoxToolId, McpToolPacks.ViewsSheets, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.UndoLastToolId, McpToolPacks.ModelManagement, McpToolRiskClass.UIAction, dryRun: false, transaction: false, approval: true),
        T(McpProtocol.GetOperationResultToolId, McpToolPacks.Connection, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.GeometryHealthCheckToolId, McpToolPacks.Data, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.SolidBooleanToolId, McpToolPacks.Modelling, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.ConvertCoordinatesToolId, McpToolPacks.Data, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.GetElementClassesToolId, McpToolPacks.Data, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.GetElementContextToolId, McpToolPacks.Data, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.GetElementCountToolId, McpToolPacks.Data, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.GetElementLocationsToolId, McpToolPacks.Data, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.GetElementPropertiesToolId, McpToolPacks.Data, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.GetElementsInViewToolId, McpToolPacks.Data, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.GetLevelsToolId, McpToolPacks.Data, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.GetMaterialLayersToolId, McpToolPacks.Data, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.GetModelCategoriesToolId, McpToolPacks.Data, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.GetModelStatisticsToolId, McpToolPacks.Data, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.GetParameterDefinitionsToolId, McpToolPacks.Data, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.GetProjectInfoToolId, McpToolPacks.Data, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.GetRoomsToolId, McpToolPacks.Data, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.GetSelectedElementsToolId, McpToolPacks.Data, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.GetSpacesToolId, McpToolPacks.Data, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.GetViewFiltersToolId, McpToolPacks.Data, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.GetWorksetsToolId, McpToolPacks.Data, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.GetWorksharingInfoToolId, McpToolPacks.Data, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.QueryElementsToolId, McpToolPacks.Data, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.SearchElementsToolId, McpToolPacks.Data, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.SetParameterToolId, McpToolPacks.Data, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),

        // FamilyEditor
        T(McpProtocol.FamilyBuildToolId, McpToolPacks.FamilyEditor, McpToolRiskClass.FamilyModify, dryRun: true, transaction: false),
        T(McpProtocol.FamilyGeometryToolId, McpToolPacks.FamilyEditor, McpToolRiskClass.FamilyModify, dryRun: true, transaction: false),
        T(McpProtocol.FamilyInspectToolId, McpToolPacks.FamilyEditor, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.FamilyLibraryToolId, McpToolPacks.FamilyEditor, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.FamilyParametersToolId, McpToolPacks.FamilyEditor, McpToolRiskClass.FamilyModify, dryRun: true, transaction: false),
        T(McpProtocol.FamilyPlaceToolId, McpToolPacks.FamilyEditor, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.CreateFamilyFromInstancesToolId, McpToolPacks.FamilyEditor, McpToolRiskClass.ModelModify, dryRun: true, transaction: true),
        T(McpProtocol.ExecuteRevitCodeToolId, McpToolPacks.ModelManagement, McpToolRiskClass.ModelModify, dryRun: true, transaction: true, approval: true),
        T(McpProtocol.DeleteElementsToolId, McpToolPacks.ModelManagement, McpToolRiskClass.ModelModify, dryRun: true, transaction: true, approval: true),
        T(McpProtocol.FamilySearchToolId, McpToolPacks.FamilyEditor, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.FamilySessionToolId, McpToolPacks.FamilyEditor, McpToolRiskClass.UIAction, dryRun: false, transaction: false),
        T(McpProtocol.FamilyTypesToolId, McpToolPacks.FamilyEditor, McpToolRiskClass.FamilyModify, dryRun: true, transaction: false),
        T(McpProtocol.FamilyValidateToolId, McpToolPacks.FamilyEditor, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.GetFamiliesToolId, McpToolPacks.FamilyEditor, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.GetElementTypesToolId, McpToolPacks.FamilyEditor, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.GetFamilyDetailsToolId, McpToolPacks.FamilyEditor, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.GetFamilyInstancesToolId, McpToolPacks.FamilyEditor, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.GetFamilyTypesToolId, McpToolPacks.FamilyEditor, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.GetUsedFamiliesToolId, McpToolPacks.FamilyEditor, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.GetTypePropertiesToolId, McpToolPacks.FamilyEditor, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.FindMatchingTypesToolId, McpToolPacks.FamilyEditor, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.ListUnusedTypesToolId, McpToolPacks.FamilyEditor, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),

        // ModelManagement
        T(McpProtocol.GetProjectStandardsToolId, McpToolPacks.ModelManagement, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        // Document lifecycle. Approval comes from Modularis OS (write risk); no extra prompt in Revit.
        T(McpProtocol.OpenDocumentToolId, McpToolPacks.ModelManagement, McpToolRiskClass.UIAction, dryRun: false, transaction: false),
        T(McpProtocol.SaveDocumentToolId, McpToolPacks.ModelManagement, McpToolRiskClass.ModelModify, dryRun: false, transaction: false),

        // Selection
        T(McpProtocol.ClearSelectionToolId, McpToolPacks.Selection, McpToolRiskClass.UIAction, dryRun: false, transaction: false),
        T(McpProtocol.OpenViewToolId, McpToolPacks.Selection, McpToolRiskClass.UIAction, dryRun: false, transaction: false),
        T(McpProtocol.SelectElementsToolId, McpToolPacks.Selection, McpToolRiskClass.UIAction, dryRun: false, transaction: false),
        T(McpProtocol.ShowElementsToolId, McpToolPacks.Selection, McpToolRiskClass.UIAction, dryRun: false, transaction: false),

        // ViewsSheets
        T(McpProtocol.IsolateElementsToolId, McpToolPacks.ViewsSheets, McpToolRiskClass.UIAction, dryRun: false, transaction: false),
        T(McpProtocol.ResetViewIsolationToolId, McpToolPacks.ViewsSheets, McpToolRiskClass.UIAction, dryRun: false, transaction: false),
        T(McpProtocol.HideElementsToolId, McpToolPacks.ViewsSheets, McpToolRiskClass.ModelModify, dryRun: false, transaction: true),
        T(McpProtocol.UnhideElementsToolId, McpToolPacks.ViewsSheets, McpToolRiskClass.ModelModify, dryRun: false, transaction: true),
        T(McpProtocol.SetViewStateToolId, McpToolPacks.ViewsSheets, McpToolRiskClass.ModelModify, dryRun: false, transaction: true),
        T(McpProtocol.SetSectionBoxToolId, McpToolPacks.ViewsSheets, McpToolRiskClass.ModelModify, dryRun: false, transaction: true),
        T(McpProtocol.Create3DViewToolId, McpToolPacks.ViewsSheets, McpToolRiskClass.ModelModify, dryRun: false, transaction: true),
        T(McpProtocol.DuplicateViewToolId, McpToolPacks.ViewsSheets, McpToolRiskClass.ModelModify, dryRun: false, transaction: true),
        T(McpProtocol.OverrideGraphicsToolId, McpToolPacks.ViewsSheets, McpToolRiskClass.ModelModify, dryRun: false, transaction: true),
        T(McpProtocol.CaptureViewToolId, McpToolPacks.ViewsSheets, McpToolRiskClass.UIAction, dryRun: false, transaction: false),
        T(McpProtocol.GetViewStateToolId, McpToolPacks.ViewsSheets, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.GetElementQuantitiesToolId, McpToolPacks.Reporting, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.GetSchedulesToolId, McpToolPacks.ViewsSheets, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.GetSheetsToolId, McpToolPacks.ViewsSheets, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.GetViewportsToolId, McpToolPacks.ViewsSheets, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
        T(McpProtocol.GetViewsToolId, McpToolPacks.ViewsSheets, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),

        // Warnings
        T(McpProtocol.GetWarningsToolId, McpToolPacks.Warnings, McpToolRiskClass.ReadOnly, dryRun: false, transaction: false),
    };

    private static readonly Dictionary<string, McpToolMetadata> ById = All.ToDictionary(tool => tool.Id, StringComparer.OrdinalIgnoreCase);

    public static bool TryGet(string toolId, out McpToolMetadata? metadata) => ById.TryGetValue(toolId ?? string.Empty, out metadata);

    /// <summary>Metadata for a tool; throws for an unknown ID so a missing entry is found at the first call, not silently defaulted.</summary>
    public static McpToolMetadata Get(string toolId) =>
        TryGet(toolId, out var metadata) && metadata != null ? metadata : throw new KeyNotFoundException($"Tool '{toolId}' has no entry in McpToolMetadataTable.");
}
