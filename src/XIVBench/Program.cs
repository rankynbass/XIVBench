using System;
using System.IO;
using System.Threading.Tasks;
using Avalonia;

namespace XIVBench;

public static class Program
{
    [STAThread]
    public static async Task<int> Main(string[] args)
    {
        // Headless helpers (verification/debugging); they never open the UI.
        if (args.Contains("--print-settings"))
        {
            Console.WriteLine(BenchmarkSettings.Load().ToJson());
            return 0;
        }

        if (args.Contains("--print-launch"))
        {
            var settings = BenchmarkSettings.Load();
            Console.WriteLine(UmuLauncher.DescribeLaunch(settings, characterCreation: false));
            return 0;
        }

        if (args.Contains("--selftest"))
        {
            Console.WriteLine(SelfTest.Run());
            return 0;
        }

        if (args.Contains("--ensure-umu"))
        {
            var tag = await UmuInstaller.EnsureInstalledAsync();
            Console.WriteLine(tag is null
                ? "umu-launcher could not be installed (offline?); the system umu-run will be used if present."
                : $"umu-launcher {tag} ready at {XdgStorage.BundledUmuRun}");
            return 0;
        }

        if (args.Contains("--deploy-config"))
        {
            var settings = BenchmarkSettings.Load();
            if (!Directory.Exists(settings.ConfigPath))
            {
                Console.WriteLine($"config folder not found: {settings.ConfigPath}");
                return 1;
            }

            UmuLauncher.DeployGameConfig(settings);
            var dest = UmuLauncher.PrefixGameConfigPath(settings.PrefixPath);
            int count = Directory.GetFiles(dest, "*", SearchOption.AllDirectories).Length;
            Console.WriteLine($"deployed {count} file(s): {settings.ConfigPath} -> {dest}");
            return 0;
        }

        return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp()
    {
        // X11 via platform detection everywhere; on Linux, opt into the native
        // Wayland backend when a compositor is present (mirrors XIVonLinux).
        // UseWaylandWithFallback probes the compositor and keeps X11 when Wayland
        // is unavailable. An empty WAYLAND_DISPLAY counts as absent.
        var builder = AppBuilder.Configure<App>()
            .UsePlatformDetect();
        if (OperatingSystem.IsLinux() && !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY")))
            builder = builder.UseWaylandWithFallback();
        return builder;
    }
}