using System.Text;

namespace XIVBench;

/// <summary>
/// Headless consistency check: prints the benchmark command lines for the default
/// settings, character creation, and each graphics preset. Output format matches the
/// reference Python launcher's harness so the port can be diffed line-for-line.
/// </summary>
public static class SelfTest
{
    public static string Run()
    {
        var sb = new StringBuilder();

        var defaults = new BenchmarkSettings();
        sb.Append("default: ")
            .Append(string.Join(' ', EvercoldLauncher.BuildCmdline(defaults, vsync: false)))
            .AppendLine();

        var charCreation = new BenchmarkSettings();
        sb.Append("char_creation: ")
            .Append(string.Join(' ', EvercoldLauncher.BuildLaunchArgs(charCreation, characterCreation: true)))
            .AppendLine();

        for (int preset = 0; preset <= 4; preset++)
        {
            var settings = new BenchmarkSettings();
            EvercoldLauncher.ApplyPreset(settings, preset);
            sb.Append($"preset_{preset}: ")
                .Append(string.Join(' ', EvercoldLauncher.BuildCmdline(settings, vsync: false)))
                .AppendLine();
        }

        return sb.ToString();
    }
}