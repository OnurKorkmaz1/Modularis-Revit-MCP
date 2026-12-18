using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Modularis.Revit.Mcp.Contracts;
using Modularis.Revit.Mcp.Compatibility;
using Modularis.Revit.Mcp.Context;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Modularis.Revit.Mcp.Tools;

/// <summary>A document used by a tool: the active project, or a file opened in the background and closed again on dispose.</summary>
internal sealed class BackgroundModel : IDisposable
{
    public Document Document { get; }
    public bool OpenedHere { get; }
    private BackgroundModel(Document document, bool openedHere) { Document = document; OpenedHere = openedHere; }

    public static BackgroundModel Active(UIApplication application, string toolId)
    {
        var document = RevitInspectionTools.GetDocument(application, toolId)
            ?? throw new ToolException("NO_DOCUMENT", "No project is open. Give path to read a .rvt file in the background.");
        return new BackgroundModel(document, false);
    }

    public static BackgroundModel Open(UIApplication application, string path, string? worksets, string? openWorksets, bool audit)
    {
        path = (path ?? "").Trim().Trim('"');
        if (!Path.IsPathRooted(path) || !string.Equals(Path.GetExtension(path), ".rvt", StringComparison.OrdinalIgnoreCase))
            throw new ToolException("INVALID_ARGUMENT", "Give the absolute path of a .rvt file.");
        if (!File.Exists(path)) throw new ToolException("FILE_NOT_FOUND", $"The file '{path}' was not found.");

        foreach (Document open in application.Application.Documents)
            if (!open.IsLinked && string.Equals(open.PathName, path, StringComparison.OrdinalIgnoreCase))
                return new BackgroundModel(open, false);

        var options = new OpenOptions { Audit = audit };
        var detach = (worksets ?? "preserve").Trim().ToLowerInvariant();
        if (detach == "discard") options.DetachFromCentralOption = DetachFromCentralOption.DetachAndDiscardWorksets;
        else if (detach == "preserve") options.DetachFromCentralOption = DetachFromCentralOption.DetachAndPreserveWorksets;
        else throw new ToolException("INVALID_ARGUMENT", "worksets must be preserve or discard.");
        var mode = (openWorksets ?? "all").Trim().ToLowerInvariant();
        var option = mode switch
        {
            "all" => WorksetConfigurationOption.OpenAllWorksets,
            "none" => WorksetConfigurationOption.CloseAllWorksets,
            "last_viewed" => WorksetConfigurationOption.OpenLastViewed,
            _ => throw new ToolException("INVALID_ARGUMENT", "openWorksets must be all, none or last_viewed.")
        };
        options.SetOpenWorksetsConfiguration(new WorksetConfiguration(option));
        try
        {
            var info = BasicFileInfo.Extract(path);
            if (!info.IsWorkshared) options.DetachFromCentralOption = DetachFromCentralOption.DoNotDetach;
        }
        catch (Exception exception) { throw new ToolException("FILE_UNREADABLE", "Revit could not read the file header: " + exception.Message); }
        try
        {
            var document = application.Application.OpenDocumentFile(ModelPathUtils.ConvertUserVisiblePathToModelPath(path), options)
                ?? throw new ToolException("OPEN_FAILED", "Revit did not open the document.");
            return new BackgroundModel(document, true);
        }
        catch (ToolException) { throw; }
        catch (Exception exception) { throw new ToolException("OPEN_FAILED", exception.Message); }
    }

    public void Dispose()
    {
        if (!OpenedHere) return;
        try { Document.Close(false); } catch (Exception) { /* a document that cannot close stays open; close_model can retry */ }
    }
}

public sealed class CloseModelTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.CloseModelToolId;
    public string Description => McpProtocol.CloseModelDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        CloseModelArguments a;
        try { a = JsonSerializer.Deserialize<CloseModelArguments>(request.ArgumentsJson, JsonOptions) ?? new CloseModelArguments(); }
        catch (JsonException exception) { return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", exception.Message); }
        if (string.IsNullOrWhiteSpace(a.DocumentId) && string.IsNullOrWhiteSpace(a.Path))
            return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "Give documentId or path.");
        try
        {
            Document? target = null;
            foreach (Document d in application.Application.Documents)
            {
                if (d.IsLinked) continue;
                if (!string.IsNullOrWhiteSpace(a.DocumentId) && McpDocumentIdentity.Create(d) == a.DocumentId) { target = d; break; }
                if (!string.IsNullOrWhiteSpace(a.Path) && string.Equals(d.PathName, a.Path!.Trim().Trim('"'), StringComparison.OrdinalIgnoreCase)) { target = d; break; }
            }
            if (target == null) return BridgeResponse.Failure(Id, "NOT_FOUND", "No open document matches. It may already be closed.");
            var active = application.ActiveUIDocument?.Document;
            if (active != null && active.PathName == target.PathName && active.Title == target.Title)
                return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", "This is the active project. Close it in Revit yourself.");
            if (target.IsModified && !a.Save && !a.DiscardChanges)
                return BridgeResponse.Failure(Id, "UNSAVED_CHANGES", "The document has unsaved changes. Set save or discardChanges.");
            var title = target.Title; var saved = false;
            if (a.Save) { target.Save(); saved = true; }
            target.Close(false);
            return RevitInspectionTools.Success(Id, $"Closed '{title}'.", new { title, saved });
        }
        catch (Exception exception) { return BridgeResponse.Failure(Id, "CLOSE_FAILED", exception.Message); }
    }
}

// ---------------- batch jobs ----------------

public sealed class BatchFileState
{
    public string Path { get; set; } = "";
    public string Status { get; set; } = "pending";
    public Dictionary<string, string> Outputs { get; set; } = new();
    public List<string> Errors { get; set; } = new();
    public double Seconds { get; set; }
}

public sealed class BatchJob
{
    public string Id { get; set; } = "";
    public string Status { get; set; } = "in_progress";
    public DateTime CreatedUtc { get; set; }
    public DateTime UpdatedUtc { get; set; }
    public string OutputFolder { get; set; } = "";
    public List<string> Tasks { get; set; } = new();
    public List<string>? Categories { get; set; }
    public List<string>? Parameters { get; set; }
    public string? Worksets { get; set; }
    public string? OpenWorksets { get; set; }
    public string IfcVersion { get; set; } = "IFC4";
    public bool ContinueOnError { get; set; } = true;
    public List<BatchFileState> Files { get; set; } = new();
}

internal static class JobStore
{
    private static readonly ConcurrentDictionary<string, BatchJob> Jobs = new();
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public static void Add(BatchJob job) => Jobs[job.Id] = job;

    public static string FilePath(BatchJob job) => Path.Combine(job.OutputFolder, $"_job_{job.Id}.json");

    public static void Save(BatchJob job)
    {
        job.UpdatedUtc = DateTime.UtcNow;
        try { Directory.CreateDirectory(job.OutputFolder); File.WriteAllText(FilePath(job), JsonSerializer.Serialize(job, Json)); }
        catch (Exception) { /* the state file is a convenience; the in-memory job stays authoritative */ }
    }

    public static BatchJob? Find(string id, string? outputFolder)
    {
        if (Jobs.TryGetValue(id, out var job)) return job;
        if (!string.IsNullOrWhiteSpace(outputFolder))
        {
            var path = Path.Combine(outputFolder!, $"_job_{id}.json");
            if (File.Exists(path))
            {
                var loaded = JsonSerializer.Deserialize<BatchJob>(File.ReadAllText(path), Json);
                if (loaded != null) { Jobs[loaded.Id] = loaded; return loaded; }
            }
        }
        return null;
    }

    public static List<BatchJob> All() => Jobs.Values.OrderByDescending(j => j.CreatedUtc).ToList();

    public static object Summary(BatchJob job, bool includeFiles) => new
    {
        jobId = job.Id, status = job.Status, outputFolder = job.OutputFolder, tasks = job.Tasks,
        total = job.Files.Count,
        done = job.Files.Count(f => f.Status == "done"), partial = job.Files.Count(f => f.Status == "partial"),
        failed = job.Files.Count(f => f.Status == "failed"), pending = job.Files.Count(f => f.Status == "pending"),
        stateFile = FilePath(job), createdUtc = job.CreatedUtc, updatedUtc = job.UpdatedUtc,
        files = includeFiles ? job.Files.Select(f => new { f.Path, f.Status, f.Seconds, outputs = f.Outputs, errors = f.Errors }).Cast<object>().ToList() : null
    };
}

public sealed class BatchProcessFilesTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly string[] KnownTasks = { "extract_model_data", "levels_and_grids", "geometry_summary", "ifc", "dwg_sheets" };
    public string Id => McpProtocol.BatchProcessFilesToolId;
    public string Description => McpProtocol.BatchProcessFilesDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        BatchProcessFilesArguments a;
        try { a = JsonSerializer.Deserialize<BatchProcessFilesArguments>(request.ArgumentsJson, JsonOptions) ?? new BatchProcessFilesArguments(); }
        catch (JsonException exception) { return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", exception.Message); }
        try
        {
            var job = string.IsNullOrWhiteSpace(a.JobId) ? Create(a) : (JobStore.Find(a.JobId!, a.OutputFolder) ?? throw new ToolException("NOT_FOUND", "Job not found. Start a new one, or give outputFolder to reload a saved job."));
            var budget = TimeSpan.FromSeconds(Math.Clamp(a.TimeBudgetSeconds, 10, 1500));
            var clock = Stopwatch.StartNew();
            var processed = 0;
            for (var i = 0; i < job.Files.Count; i++)
            {
                var file = job.Files[i];
                if (file.Status != "pending") continue;
                if (processed > 0 && clock.Elapsed > budget) break;
                RunFile(application, job, file, i + 1);
                processed++;
                JobStore.Save(job);
                if (file.Status == "failed" && !job.ContinueOnError) { job.Status = "stopped"; break; }
            }
            var pending = job.Files.Count(f => f.Status == "pending");
            if (job.Status != "stopped")
                job.Status = pending > 0 ? "in_progress" : job.Files.Any(f => f.Status != "done") ? "completed_with_errors" : "completed";
            JobStore.Save(job);
            var summary = pending > 0
                ? $"{processed} files processed, {pending} left. Call again with jobId {job.Id}."
                : $"Job {job.Status}: {job.Files.Count(f => f.Status == "done")} of {job.Files.Count} files done.";
            return RevitInspectionTools.Success(Id, summary, JobStore.Summary(job, true));
        }
        catch (ToolException exception) { return BridgeResponse.Failure(Id, exception.Code, exception.Message); }
        catch (Exception exception) { return BridgeResponse.Failure(Id, "OPERATION_FAILED", exception.Message); }
    }

    private static BatchJob Create(BatchProcessFilesArguments a)
    {
        var files = new List<string>();
        if (a.Files != null) files.AddRange(a.Files.Select(f => (f ?? "").Trim().Trim('"')).Where(f => f.Length > 0));
        if (!string.IsNullOrWhiteSpace(a.Folder))
        {
            if (!Path.IsPathRooted(a.Folder) || !Directory.Exists(a.Folder)) throw new ToolException("INVALID_ARGUMENT", "folder must be an existing absolute path.");
            var backup = new Regex(@"\.\d{4}\.rvt$", RegexOptions.IgnoreCase);
            files.AddRange(Directory.EnumerateFiles(a.Folder!, "*.rvt", a.Recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly).Where(f => !backup.IsMatch(f)).OrderBy(f => f, StringComparer.OrdinalIgnoreCase));
        }
        files = files.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (files.Count == 0) throw new ToolException("INVALID_ARGUMENT", "Give files or a folder that contains .rvt files.");
        if (files.Count > 2000) throw new ToolException("INVALID_ARGUMENT", "At most 2000 files per job.");
        foreach (var f in files)
            if (!Path.IsPathRooted(f) || !string.Equals(Path.GetExtension(f), ".rvt", StringComparison.OrdinalIgnoreCase)) throw new ToolException("INVALID_ARGUMENT", $"'{f}' is not an absolute .rvt path.");
        var tasks = (a.Tasks ?? new List<string>()).Select(t => t.Trim().ToLowerInvariant()).Distinct().ToList();
        if (tasks.Count == 0) throw new ToolException("INVALID_ARGUMENT", "tasks is required. Use: " + string.Join(", ", KnownTasks));
        var unknown = tasks.Where(t => !KnownTasks.Contains(t)).ToList();
        if (unknown.Count > 0) throw new ToolException("INVALID_ARGUMENT", $"Unknown task '{unknown[0]}'. Use: " + string.Join(", ", KnownTasks));
        if (string.IsNullOrWhiteSpace(a.OutputFolder) || !Path.IsPathRooted(a.OutputFolder)) throw new ToolException("INVALID_ARGUMENT", "outputFolder must be an absolute path.");
        var ifc = string.Equals(a.IfcVersion, "IFC2x3", StringComparison.OrdinalIgnoreCase) ? "IFC2x3" : "IFC4";
        var job = new BatchJob
        {
            Id = Guid.NewGuid().ToString("N")[..8], CreatedUtc = DateTime.UtcNow, OutputFolder = Path.GetFullPath(a.OutputFolder!),
            Tasks = tasks, Categories = a.Categories, Parameters = a.Parameters, Worksets = a.Worksets, OpenWorksets = a.OpenWorksets,
            IfcVersion = ifc, ContinueOnError = a.ContinueOnError, Files = files.Select(f => new BatchFileState { Path = f }).ToList()
        };
        Directory.CreateDirectory(job.OutputFolder);
        JobStore.Add(job);
        JobStore.Save(job);
        return job;
    }

    private static void RunFile(UIApplication application, BatchJob job, BatchFileState file, int index)
    {
        var clock = Stopwatch.StartNew();
        file.Status = "running";
        var stem = ExportSupport.FileName(Path.GetFileNameWithoutExtension(file.Path), "model");
        var prefix = Path.Combine(job.OutputFolder, $"{index:000}_{stem}");
        try
        {
            using var model = BackgroundModel.Open(application, file.Path, job.Worksets, job.OpenWorksets, false);
            var document = model.Document;
            foreach (var task in job.Tasks)
            {
                try
                {
                    switch (task)
                    {
                        case "extract_model_data":
                        {
                            var rows = ModelExtract.Data(document, new ExtractModelDataArguments { Categories = job.Categories, Parameters = job.Parameters, MaxItems = 500000 });
                            var (p, _) = ModelExtract.Write(prefix + "__model_data.json", new { model = document.Title, units = "mm", source = file.Path }, rows);
                            file.Outputs[task] = p; break;
                        }
                        case "levels_and_grids":
                        {
                            var p = prefix + "__levels_grids.json";
                            ModelExtract.WriteObject(p, ModelExtract.LevelsAndGrids(document));
                            file.Outputs[task] = p; break;
                        }
                        case "geometry_summary":
                        {
                            var rows = ModelExtract.Geometry(document, new ExtractGeometrySummaryArguments { Categories = job.Categories, MaxItems = 200000 });
                            var (p, _) = ModelExtract.Write(prefix + "__geometry.json", new { model = document.Title, units = "mm", coordinates = "project internal", source = file.Path }, rows);
                            file.Outputs[task] = p; break;
                        }
                        case "ifc":
                        {
                            var options = new IFCExportOptions { FileVersion = job.IfcVersion == "IFC2x3" ? IFCVersion.IFC2x3 : IFCVersion.IFC4 };
                            var name = Path.GetFileName(prefix);
                            using var transaction = new Transaction(document, "Modularis MCP - Export IFC");
                            transaction.Start();
                            bool ok;
                            try { ok = document.Export(job.OutputFolder, name, options); } finally { transaction.RollBack(); }
                            if (!ok) throw new ToolException("EXPORT_FAILED", "Revit reported that the IFC export failed.");
                            file.Outputs[task] = Path.Combine(job.OutputFolder, name + ".ifc"); break;
                        }
                        case "dwg_sheets":
                        {
                            var views = new FilteredElementCollector(document).OfClass(typeof(ViewSheet)).Cast<ViewSheet>().Where(s => !s.IsPlaceholder).Select(s => s.Id).ToList();
                            if (views.Count == 0)
                            {
                                var v3 = new FilteredElementCollector(document).OfClass(typeof(View3D)).Cast<View3D>().FirstOrDefault(v => !v.IsTemplate);
                                if (v3 == null) throw new ToolException("NOTHING_TO_EXPORT", "The model has no sheets and no 3D view.");
                                views.Add(v3.Id);
                            }
                            var folder = prefix + "__dwg";
                            Directory.CreateDirectory(folder);
                            if (!document.Export(folder, stem, views, new DWGExportOptions())) throw new ToolException("EXPORT_FAILED", "Revit reported that the DWG export failed.");
                            file.Outputs[task] = folder; break;
                        }
                    }
                }
                catch (Exception exception) { file.Errors.Add($"{task}: {exception.Message}"); }
            }
            file.Status = file.Errors.Count == 0 ? "done" : file.Outputs.Count > 0 ? "partial" : "failed";
        }
        catch (Exception exception)
        {
            file.Errors.Add("open: " + exception.Message);
            file.Status = "failed";
        }
        file.Seconds = Math.Round(clock.Elapsed.TotalSeconds, 1);
    }
}

public sealed class GetJobStatusTool : IMcpRevitTool
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Id => McpProtocol.GetJobStatusToolId;
    public string Description => McpProtocol.GetJobStatusDescription;

    public BridgeResponse Execute(UIApplication application, BridgeRequest request)
    {
        GetJobStatusArguments a;
        try { a = JsonSerializer.Deserialize<GetJobStatusArguments>(request.ArgumentsJson, JsonOptions) ?? new GetJobStatusArguments(); }
        catch (JsonException exception) { return BridgeResponse.Failure(Id, "INVALID_ARGUMENT", exception.Message); }
        try
        {
            if (string.IsNullOrWhiteSpace(a.JobId))
            {
                var all = JobStore.All();
                return RevitInspectionTools.Success(Id, $"{all.Count} jobs in this Revit session.", new { count = all.Count, jobs = all.Select(j => JobStore.Summary(j, false)).ToList() });
            }
            var job = JobStore.Find(a.JobId!, a.OutputFolder) ?? throw new ToolException("NOT_FOUND", "Job not found. Give outputFolder to read a saved job.");
            var done = job.Files.Count(f => f.Status != "pending");
            return RevitInspectionTools.Success(Id, $"{done} of {job.Files.Count} files processed, status {job.Status}.", JobStore.Summary(job, a.IncludeFiles));
        }
        catch (ToolException exception) { return BridgeResponse.Failure(Id, exception.Code, exception.Message); }
        catch (Exception exception) { return BridgeResponse.Failure(Id, "OPERATION_FAILED", exception.Message); }
    }
}
