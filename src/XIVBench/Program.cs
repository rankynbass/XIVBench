using System;
using Avalonia;

namespace XIVBench;

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        // Headless helpers (verification/debugging); they never open the UI.
        if (args.Contains("--print-settings"))
        {
            Console.WriteLine(BenchmarkSettings.Load().ToJson());
            return;
        }

        if (args.Contains("--print-launch"))
        {
            var settings = BenchmarkSettings.Load();
            Console.WriteLine(UmuLauncher.DescribeLaunch(settings, characterCreation: false));
            return;
        }

        if (args.Contains("--selftest"))
        {
            Console.WriteLine(SelfTest.Run());
            return;
        }

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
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