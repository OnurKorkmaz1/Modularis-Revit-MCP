using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Tools;
using System;

namespace Modularis.Revit.Mcp.Execution;

/// <summary>A tool that can describe, in plain words, what a real run would do. Shown in the approval dialog.</summary>
public interface IMcpRevitApprovalDescriber
{
    string DescribeForApproval(UIApplication application, BridgeRequest request);
}

/// <summary>
/// Trusted approval surface: a modal Revit dialog on the UI thread. The answer comes from the person at the keyboard,
/// never from an MCP client, so a client cannot approve its own request.
/// </summary>
public static class McpApprovalPrompt
{
    /// <summary>
    /// Modularis Agent paneli: istek paneldeki ajandan geliyorsa onay panelde sorulur (Apply / Skip).
    /// null dönerse (panel çalışmıyor) aşağıdaki Revit penceresi kullanılır. Cevap yine yalnızca Revit'teki kişiden gelir.
    /// </summary>
    public static Func<string, string, string?, bool?>? PanelApprover { get; set; }

    public static bool Ask(UIApplication application, IMcpRevitTool tool, BridgeRequest request, Document? document)
    {
        string detail;
        try
        {
            detail = tool is IMcpRevitApprovalDescriber describer
                ? describer.DescribeForApproval(application, request)
                : Truncate(request.ArgumentsJson, 600);
        }
        catch (Exception exception) { detail = $"(Details could not be prepared: {exception.Message})"; }

        try
        {
            var panelAnswer = PanelApprover?.Invoke(tool.Id, detail, document?.Title);
            if (panelAnswer.HasValue) return panelAnswer.Value;
        }
        catch (Exception) { /* Panel cevap veremezse güvenli yol: Revit penceresi. */ }

        var dialog = new TaskDialog("Modularis MCP - Approval required")
        {
            TitleAutoPrefix = false,
            MainIcon = TaskDialogIcon.TaskDialogIconWarning,
            MainInstruction = $"An MCP client wants to run '{tool.Id}'.",
            MainContent = $"Project: {document?.Title}\n\n{detail}",
            FooterText = "Choose No if you did not expect this. Approval can only be given here, not by the MCP client.",
            CommonButtons = TaskDialogCommonButtons.Yes | TaskDialogCommonButtons.No,
            DefaultButton = TaskDialogResult.No
        };
        return dialog.Show() == TaskDialogResult.Yes;
    }

    private static string Truncate(string? value, int max) =>
        string.IsNullOrWhiteSpace(value) ? "(no arguments)" : value!.Length <= max ? value : value.Substring(0, max) + "...";
}
