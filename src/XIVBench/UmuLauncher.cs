using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace XIVBench;

/// <summary>
/// Launches the benchmark through umu-run + Proton (the reference launcher used a
/// bare wine executable; umu wraps Proton in the Steam Runtime container).
///
/// Verified on this machine (Dec 2026, umu-launcher 1.4.3 + UMU-Proton 11.0-2e):
///  - WINEPREFIX is the user-selected prefix root; Proton creates drive_c (and
///    the rest of the prefix) directly under it on first run — no separate
///    prefix-creation step.
///  - GAMEID must be 'umu-*' shaped or protonfixes crashes (split_id IndexError).
///  - The working directory (benchmark dir) is visible read-write inside the Steam
///    Runtime container, so the benchmark's ini/score writes land on the host.
///  - PROTONPATH unset = umu auto-selects the latest UMU-Proton build.
/// </summary>
public static class UmuLauncher
{
    public const string GameId = "umu-ffxivbench";

    public static Process Start(BenchmarkSettings settings, string exePath, IReadOnlyList<string> cmdline)
    {
        var umuRun = UmuResolver.Resolve(settings)
            ?? throw new InvalidOperationException("umu-run executable not found.");

        var psi = new ProcessStartInfo(umuRun)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = settings.BenchmarkPath,
        };

        psi.ArgumentList.Add(exePath);
        foreach (var arg in cmdline)
            psi.ArgumentList.Add(arg);

        ApplyEnvironment(psi, settings);

        var process = new Process { StartInfo = psi };
        process.Start();
        return process;
    }

    private static void ApplyEnvironment(ProcessStartInfo psi, BenchmarkSettings settings)
    {
        psi.EnvironmentVariables["WINEPREFIX"] = settings.PrefixPath;
        psi.EnvironmentVariables["STEAM_COMPAT_DATA_PATH"] = settings.PrefixPath;
        psi.EnvironmentVariables["GAMEID"] = GameId;
        psi.EnvironmentVariables["STEAM_COMPAT_INSTALL_PATH"] = settings.BenchmarkPath;
        // Bind-mount the benchmark dir read-write into the Steam Runtime container
        // (pressure-vessel's stable interface; umu overwrites STEAM_COMPAT_MOUNTS
        // with its own tool paths at spawn).
        psi.EnvironmentVariables["PRESSURE_VESSEL_FILESYSTEMS_RW"] = settings.BenchmarkPath;

        if (!string.IsNullOrWhiteSpace(settings.ProtonPath))
            psi.EnvironmentVariables["PROTONPATH"] = settings.ProtonPath;

        // Reference launcher's environment field: space-separated KEY=*** pairs.
        foreach (var token in (settings.WineEnvironment ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            int eq = token.IndexOf('=');
            if (eq > 0)
                psi.EnvironmentVariables[token[..eq]] = token[(eq + 1)..];
        }
    }

    /// <summary>Human-readable launch description (log header, --print-launch).</summary>
    public static string DescribeLaunch(BenchmarkSettings settings, bool characterCreation)
    {
        var cmdline = EvercoldLauncher.BuildLaunchArgs(settings, characterCreation);
        string exe = EvercoldLauncher.BenchmarkExePath(settings.BenchmarkPath);
        var umuRun = UmuResolver.Resolve(settings) ?? settings.UmuRunPath;

        var sb = new StringBuilder();
        sb.AppendLine($"exe: {exe}");
        sb.AppendLine($"cwd: {settings.BenchmarkPath}");
        sb.Append("cmd: ").AppendLine(BuildCommandLine(umuRun, exe, cmdline));
        sb.AppendLine("env:");
        sb.AppendLine($"  WINEPREFIX={settings.PrefixPath}");
        sb.AppendLine($"  STEAM_COMPAT_DATA_PATH={settings.PrefixPath}");
        sb.AppendLine($"  GAMEID={GameId}");
        sb.AppendLine($"  STEAM_COMPAT_INSTALL_PATH={settings.BenchmarkPath}");
        sb.AppendLine($"  PRESSURE_VESSEL_FILESYSTEMS_RW={settings.BenchmarkPath}");
        if (!string.IsNullOrWhiteSpace(settings.ProtonPath))
            sb.AppendLine($"  PROTONPATH={settings.ProtonPath}");
        sb.AppendLine($"  (wine env) {settings.WineEnvironment}");
        sb.AppendLine($"config: {settings.ConfigPath} -> {PrefixGameConfigPath(settings.PrefixPath)}");
        return sb.ToString();
    }

    private static string BuildCommandLine(string umuRun, string exe, IEnumerable<string> args)
    {
        var sb = new StringBuilder();
        sb.Append(Quote(umuRun)).Append(' ').Append(Quote(exe));
        foreach (var arg in args)
            sb.Append(' ').Append(Quote(arg));
        return sb.ToString();
    }

    private static string Quote(string value) =>
        value.Contains(' ') ? "\"" + value + "\"" : value;

    public static void WriteLog(string logPath, string header, string stdout, string stderr)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);
        var sb = new StringBuilder();
        sb.AppendLine("=== XIVBench launch ===");
        sb.AppendLine(DateTime.Now.ToString("u"));
        sb.AppendLine(header);
        sb.AppendLine("--- stdout ---");
        sb.AppendLine(stdout);
        sb.AppendLine("--- stderr ---");
        sb.AppendLine(stderr);
        File.WriteAllText(logPath, sb.ToString());
    }

    /// <summary>
    /// The prefix's "My Games" folder. umu/Proton put drive_c directly under the
    /// prefix root (verified empirically with umu-run); the container user is
    /// steamuser.
    /// </summary>
    public static string PrefixGameConfigPath(string prefixPath) =>
        Path.Combine(prefixPath, "drive_c", "users", "steamuser",
            "Documents", "My Games", "FINAL FANTASY XIV - A Realm Reborn");

    /// <summary>
    /// Copies every file from the selected config folder (an existing
    /// XIVLauncher.Core or XIVonLinux ffxivConfig) into the prefix's My Games
    /// folder, creating the destination if needed. Runs before each launch so
    /// the benchmark sees the latest game config.
    /// </summary>
    public static void DeployGameConfig(BenchmarkSettings settings)
    {
        var dest = PrefixGameConfigPath(settings.PrefixPath);
        Directory.CreateDirectory(dest);
        if (!Directory.Exists(settings.ConfigPath))
            return;

        // Mirror the directory structure first (so empty folders land too).
        foreach (var dir in Directory.GetDirectories(settings.ConfigPath, "*", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(settings.ConfigPath, dir);
            Directory.CreateDirectory(Path.Combine(dest, rel));
        }

        foreach (var file in Directory.GetFiles(settings.ConfigPath, "*", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(settings.ConfigPath, file);
            var outPath = Path.Combine(dest, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
            File.Copy(file, outPath, overwrite: true);
        }
    }
}