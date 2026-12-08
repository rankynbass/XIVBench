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