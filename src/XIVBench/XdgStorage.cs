using System;
using System.IO;

namespace XIVBench;

/// <summary>
/// XDG storage root: all XIVBench data lives under $XDG_DATA_HOME/XIVBench
/// (default ~/.local/share/XIVBench). .NET maps Environment.SpecialFolder.
/// LocalApplicationData to the XDG data directory on Linux (honoring
/// XDG_DATA_HOME when set), so this also works headless — the same approach
/// as XIVonLinux's XdgStorage.
/// </summary>
public static class XdgStorage
{
    public static string DataRoot => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "XIVBench");

    /// <summary>Managed umu-launcher install (downloaded zipapp: umu-run + umu_run.py).</summary>
    public static string UmuRoot => Path.Combine(DataRoot, "umu");

    /// <summary>The bundled umu-run executable.</summary>
    public static string BundledUmuRun => Path.Combine(UmuRoot, "umu-run");

    /// <summary>Per-run launch logs.</summary>
    public static string LogsRoot => Path.Combine(DataRoot, "logs");

    public static string SettingsPath => Path.Combine(DataRoot, BenchmarkSettings.SettingsFileName);
}