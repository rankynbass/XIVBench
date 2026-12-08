using System;
using System.Collections.Generic;
using System.IO;

namespace XIVBench;

/// <summary>
/// Finds the umu-run launcher — the reference launcher's "wine executable" field,
/// resolved here to umu (which adds the Steam Runtime container around Proton).
/// </summary>
public static class UmuLocator
{
    public static string Find()
    {
        foreach (var candidate in new[] { "/usr/sbin/umu-run", "/usr/bin/umu-run", "/usr/local/bin/umu-run" })
        {
            if (File.Exists(candidate))
                return candidate;
        }

        var pathEnv = Environment.GetEnvironmentVariable("PATH") ?? "";
        foreach (var dir in pathEnv.Split(':', StringSplitOptions.RemoveEmptyEntries))
        {
            var candidate = Path.Combine(dir, "umu-run");
            if (File.Exists(candidate))
                return candidate;
        }

        return "/usr/sbin/umu-run";
    }
}

/// <summary>
/// Resolves which umu-run executable to use: an explicitly set path (if it
/// exists) wins, then the bundled download under $XDG_DATA_HOME/XIVBench/umu,
/// then the system umu-run. Returns null when nothing was found.
/// </summary>
public static class UmuResolver
{
    public static string? Resolve(BenchmarkSettings settings)
    {
        if (!string.IsNullOrWhiteSpace(settings.UmuRunPath) && File.Exists(settings.UmuRunPath))
            return settings.UmuRunPath;
        if (File.Exists(XdgStorage.BundledUmuRun))
            return XdgStorage.BundledUmuRun;
        var system = UmuLocator.Find();
        return File.Exists(system) ? system : null;
    }

    /// <summary>What an empty UmuRunPath resolves to (settings-window hint).</summary>
    public static string AutoHint()
    {
        if (File.Exists(XdgStorage.BundledUmuRun))
            return XdgStorage.BundledUmuRun;
        var system = UmuLocator.Find();
        return File.Exists(system) ? system : "(umu-run not found)";
    }
}

/// <summary>
/// Finds Proton builds umu can run through PROTONPATH: directories in Steam's
/// compatibilitytools.d that carry a 'proton' script (UMU-Proton, GE-Proton,
/// Proton-CachyOS, ...). Empty selection = umu auto-selects the latest UMU-Proton.
/// </summary>
public static class ProtonLocator
{
    public static IReadOnlyList<string> FindProtonBuilds()
    {
        var result = new List<string>();
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var compatDir = Path.Combine(home, ".local", "share", "Steam", "compatibilitytools.d");
        if (!Directory.Exists(compatDir))
            return result;

        foreach (var dir in Directory.GetDirectories(compatDir))
        {
            if (File.Exists(Path.Combine(dir, "proton")))
                result.Add(dir);
        }

        result.Sort((a, b) => string.CompareOrdinal(Path.GetFileName(a), Path.GetFileName(b)));
        return result;
    }
}