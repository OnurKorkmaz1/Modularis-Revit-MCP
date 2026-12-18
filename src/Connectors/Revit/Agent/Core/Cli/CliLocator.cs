namespace Modularis.Revit.Agent.Cli;

/// <summary>Claude Code ve Codex programlarını bulur (PATH ve bilinen kurulum klasörleri).</summary>
public static class CliLocator
{
    public static string? Find(string baseName, string? overridePath = null)
    {
        if (!string.IsNullOrWhiteSpace(overridePath) && File.Exists(overridePath)) return overridePath;

        var directories = new List<string>();
        var pathVariable = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (var part in pathVariable.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            directories.Add(part.Trim().Trim('"'));
        directories.AddRange(WellKnownDirectories());

        var names = OperatingSystem.IsWindows()
            ? new[] { baseName + ".exe", baseName + ".cmd", baseName + ".bat" }
            : new[] { baseName };

        foreach (var directory in directories.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            foreach (var name in names)
            {
                try
                {
                    var candidate = Path.Combine(directory, name);
                    if (File.Exists(candidate)) return candidate;
                }
                catch (ArgumentException)
                {
                    // Geçersiz karakterli PATH girdisi; atla.
                }
            }
        }

        return null;
    }

    private static IEnumerable<string> WellKnownDirectories()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        if (!string.IsNullOrEmpty(home))
        {
            yield return Path.Combine(home, ".local", "bin");
            yield return Path.Combine(home, ".claude", "local");
            yield return Path.Combine(home, ".npm-global", "bin");
        }

        if (!string.IsNullOrEmpty(appData)) yield return Path.Combine(appData, "npm");
        if (!OperatingSystem.IsWindows())
        {
            yield return "/usr/local/bin";
            yield return "/opt/homebrew/bin";
        }
    }
}
