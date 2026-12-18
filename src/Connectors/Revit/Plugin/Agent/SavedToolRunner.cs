using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Scripting;
using System;
using System.Collections.Concurrent;

namespace Modularis.Revit.Mcp.Agent;

/// <summary>Executes a saved ToolBaker Python script on the Revit UI thread without an LLM round-trip.</summary>
internal static class SavedToolRunner
{
    private static ExternalEvent? _event;
    private static readonly ConcurrentQueue<(SavedToolRecord Tool, Action<RevitScriptOutcome, string?> Done)> Queue = new();

    public static void Initialize()
    {
        if (_event != null) return;
        _event = ExternalEvent.Create(new Handler());
    }

    public static void Run(SavedToolRecord tool, Action<RevitScriptOutcome, string?> onDone)
    {
        if (_event == null)
        {
            onDone(new RevitScriptOutcome { Success = false, Error = "Revit runner is not initialized yet." }, "Not initialized");
            return;
        }
        Queue.Enqueue((tool, onDone));
        _event.Raise();
    }

    private sealed class Handler : IExternalEventHandler
    {
        public void Execute(UIApplication app)
        {
            while (Queue.TryDequeue(out var job))
            {
                var doc = app.ActiveUIDocument?.Document;
                if (doc == null)
                {
                    job.Done(new RevitScriptOutcome { Success = false, Error = "There is no active Revit document." }, "No active document");
                    continue;
                }

                using var tx = new Transaction(doc, $"Modularis Tool - {job.Tool.Name}");
                try
                {
                    tx.Start();
                    var outcome = RevitScriptRunner.Run(app, doc, job.Tool.Code, TimeSpan.FromSeconds(15));
                    if (!outcome.Success)
                    {
                        if (tx.GetStatus() == TransactionStatus.Started) tx.RollBack();
                        job.Done(outcome, outcome.Error);
                        continue;
                    }
                    tx.Commit();
                    SavedToolStore.MarkRun(job.Tool.Id);
                    AgentUndo.NotifyCommitted("run_saved_tool");
                    job.Done(outcome, null);
                }
                catch (Exception ex)
                {
                    if (tx.GetStatus() == TransactionStatus.Started) tx.RollBack();
                    job.Done(new RevitScriptOutcome { Success = false, Error = ex.Message }, ex.Message);
                }
            }
        }

        public string GetName() => "Modularis Agent – Run Saved Tool";
    }
}
