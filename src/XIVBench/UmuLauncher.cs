using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace XIVBench;

/// <summary>
/// Launches the benchmark through umu-run + Proton (the reference launcher used a
/// bare wine executable; umu wraps Proton in the Steam Runtime container).
///
/// Verified on this machine (Dec 2026, umu-launcher 1.4.3 + UMU-Proton 11.0-2e):
///  - WINEPREFIX is the user-selected prefix root; Proton places the prefix at
///    &lt;root&gt;/pfx and creates it on first run — no separate prefix-creation step.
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
        var psi = new ProcessStartInfo(settings.UmuRunPath)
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

        var sb = new StringBuilder();
        sb.AppendLine($"exe: {exe}");
        sb.AppendLine($"cwd: {settings.BenchmarkPath}");
        sb.Append("cmd: ").AppendLine(BuildCommandLine(settings.UmuRunPath, exe, cmdline));
        sb.AppendLine("env:");
        sb.AppendLine($"  WINEPREFIX={settings.PrefixPath}");
        sb.AppendLine($"  STEAM_COMPAT_DATA_PATH={settings.PrefixPath}");
        sb.AppendLine($"  GAMEID={GameId}");
        sb.AppendLine($"  STEAM_COMPAT_INSTALL_PATH={settings.BenchmarkPath}");
        sb.AppendLine($"  PRESSURE_VESSEL_FILESYSTEMS_RW={settings.BenchmarkPath}");
        if (!string.IsNullOrWhiteSpace(settings.ProtonPath))
            sb.AppendLine($"  PROTONPATH={settings.ProtonPath}");
        sb.AppendLine($"  (wine env) {settings.WineEnvironment}");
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
}