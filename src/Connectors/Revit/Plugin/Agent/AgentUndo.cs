using Autodesk.Revit.UI;
using System;

namespace Modularis.Revit.Mcp.Agent;

/// <summary>
/// Ajanın model değişikliklerini geri alır. Her değişiklik, yürütme motorunda tek bir TransactionGroup olarak
/// kaydedilir; yani Revit'te tek bir geri alma adımıdır. Panel bu adımı Revit'in kendi Undo komutuyla geri alır.
/// </summary>
internal static class AgentUndo
{
    private static ExternalEvent? _event;

    /// <summary>Bir model değişikliği kaydedildiğinde (Revit iş parçacığı): araç kimliği.</summary>
    public static event Action<string>? Committed;

    public static void Initialize()
    {
        if (_event != null) return;
        _event = ExternalEvent.Create(new Handler());
    }

    internal static void NotifyCommitted(string toolId)
    {
        try { Committed?.Invoke(toolId); }
        catch (Exception) { /* panel hatası araç sonucunu etkilemez */ }
    }

    /// <summary>Revit'teki son geri alma adımını uygular.</summary>
    public static void Request() => _event?.Raise();

    private sealed class Handler : IExternalEventHandler
    {
        public void Execute(UIApplication app)
        {
            try
            {
                var id = RevitCommandId.LookupPostableCommandId(PostableCommand.Undo);
                if (id != null && app.CanPostCommand(id)) app.PostCommand(id);
            }
            catch (Exception) { }
        }

        public string GetName() => "Modularis Agent – Undo";
    }
}
