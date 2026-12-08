using System;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace XIVBench;

/// <summary>Default folder layout (all user-selectable; persisted in the settings file).</summary>
public static class BenchmarkDefaults
{
    private static string Under(params string[] parts) =>
        Path.Combine(new[] { Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) }
            .Concat(parts).ToArray());

    public static string BenchmarkPath => Under("Games", "ffxiv-benchmarks", "evercold");
    public static string PrefixPath => Under("Games", "ffxiv-benchmarks", "prefix");

    /// <summary>
    /// An existing game config folder: XIVLauncher.Core's ffxivConfig
    /// (~/.xlcore/ffxivConfig) or XIVonLinux's. On launch every file in it is
    /// copied into the prefix's "My Games" folder.
    /// </summary>
    public static string ConfigPath => Under(".xlcore", "ffxivConfig");

    /// <summary>Old settings/config location — used once for migration.</summary>
    public static string OldConfigPath => Under("Games", "ffxiv-benchmarks", "ffxivConfig");

    /// <summary>Creates the default folders if they do not exist.</summary>
    public static void EnsureCreated()
    {
        Directory.CreateDirectory(BenchmarkPath);
        Directory.CreateDirectory(PrefixPath);
        Directory.CreateDirectory(ConfigPath);
    }
}

/// <summary>
/// All XIVBench settings: folders (main window), umu/Proton runtime and graphics
/// options (settings window). The field set mirrors doitsujin/ffxiv-benchmark-launcher's
/// [wine]/[graphics] config (its wine executable becomes umu-run). Persisted as JSON
/// under $XDG_DATA_HOME/XIVBench (see XdgStorage).
/// </summary>
public sealed class BenchmarkSettings
{
    public const string SettingsFileName = "xivbench-settings.json";

    // --- Folders (main window) -------------------------------------------------

    public string BenchmarkPath { get; set; } = BenchmarkDefaults.BenchmarkPath;
    public string PrefixPath { get; set; } = BenchmarkDefaults.PrefixPath;
    public string ConfigPath { get; set; } = BenchmarkDefaults.ConfigPath;

    // --- Runtime (settings window; reference launcher's [wine] group) ----------

    /// <summary>
    /// umu-run executable. Empty = auto: the bundled download under
    /// $XDG_DATA_HOME/XIVBench/umu wins, then this path (if set and present),
    /// then the system umu-run (see UmuResolver.Resolve).
    /// </summary>
    public string UmuRunPath { get; set; } = "";
    /// <summary>PROTONPATH override; empty = umu auto-selects the latest UMU-Proton.</summary>
    public string ProtonPath { get; set; } = "";
    /// <summary>Space-separated KEY=*** pairs injected into the launch environment.</summary>
    public string WineEnvironment { get; set; } = "WINEESYNC=1 WINEFSYNC=1 DXVK_LOG_LEVEL=none DXVK_HUD=fps,gpuload";

    // --- Graphics (settings window; reference launcher's [graphics] section) ----
    // Index fields match the settings-window combo order.

    public int DisplayMode { get; set; } = 0;      // 0 Windowed, 1 Fullscreen, 2 Borderless
    public int ResX { get; set; } = 1280;
    public int ResY { get; set; } = 720;
    public int Upscaler { get; set; } = 0;         // 0 FSR 1.0, 1 DLSS (untested)
    public int ResScale { get; set; } = 100;       // 50..100
    public int ResDynamic { get; set; } = 0;       // 0 Disabled, 1 Always, 2 Below 30 FPS, 3 Below 60 FPS
    public int AntiAliasingType { get; set; } = 0; // 0 TSCMAA, 1 TSCMAA + jitter, 2 FXAA, 3 Off
    public bool Lod { get; set; }                  // lower LOD for distant objects
    public bool DynamicGrass { get; set; }         // dynamic grass interaction
    public int Reflection { get; set; } = 0;       // 0 Maximum .. 3 Off
    public int Translucent { get; set; } = 0;      // 0 High, 1 Normal
    public int GrassQuality { get; set; } = 0;     // 0 High .. 3 Off
    public bool ShadowLod { get; set; }            // low character shadow LOD
    public bool ShadowLodScene { get; set; }       // low scene shadow LOD
    public bool ShadowSelf { get; set; } = true;   // player character shadows
    public bool ShadowOther { get; set; } = true;  // other character shadows
    public int ShadowResolution { get; set; } = 0; // 0 High (2048), 1 Normal (1024), 2 Low (512)
    public int ShadowCascading { get; set; } = 0;  // 0 Best, 1 Normal, 2 Off
    public int ShadowSoft { get; set; } = 0;       // 0 Strongest, 1 Strong, 2 Weak
    public int ShadowCasters { get; set; } = 0;    // 0 Maximum, 1 Normal, 2 Minimum
    public int PhysicsSelf { get; set; } = 0;      // 0 Full, 1 Simple, 2 Off
    public int PhysicsOther { get; set; } = 0;     // 0 Full, 1 Simple, 2 Off
    public int TextureRes { get; set; } = 0;       // 0 High, 1 Normal
    public int TextureFilter { get; set; } = 0;    // 0 16x, 1 8x, 2 4x, 3 Trilinear
    public bool Vignette { get; set; } = true;
    public bool RadialBlur { get; set; } = true;
    public int Ssao { get; set; } = 0;             // 0 GTAO (Quality) .. 6 Off
    public int GlareEffect { get; set; } = 0;      // 0 Normal, 1 Low, 2 Off
    public bool DepthOfField { get; set; } = true;
    public int ParallaxOcclusion { get; set; } = 0;// 0 High, 1 Standard
    public int Tessellation { get; set; } = 0;     // 0 High, 1 Standard
    public int Glare { get; set; } = 0;            // 0 Standard, 1 Off
    public int WaterRefraction { get; set; } = 0;  // 0 Normal, 1 Low, 2 Off
    public int CloudQuality { get; set; } = 0;     // 0 Maximum, 1 High, 2 Normal

    // --- Persistence -----------------------------------------------------------

    /// <summary>
    /// Loads settings from $XDG_DATA_HOME/XIVBench. If that file does not exist
    /// yet, migrates the old settings (they used to live inside the config
    /// folder) — dropping the baked-in umu-run path and the old config folder,
    /// both of which were auto-resolved values rather than user choices.
    /// </summary>
    public static BenchmarkSettings Load()
    {
        var path = XdgStorage.SettingsPath;
        if (File.Exists(path))
        {
            var settings = Deserialize(path);
            if (settings is not null)
                return settings;
        }

        // One-time migration from the old location.
        var legacy = Path.Combine(BenchmarkDefaults.OldConfigPath, SettingsFileName);
        if (File.Exists(legacy))
        {
            var settings = Deserialize(legacy);
            if (settings is not null)
            {
                // The old umu-run path was an auto-resolved system path and the
                // old config folder no longer serves its new purpose; reset both
                // so the bundled umu and ~/.xlcore/ffxivConfig take over.
                settings.UmuRunPath = "";
                settings.ConfigPath = BenchmarkDefaults.ConfigPath;
                return settings;
            }
        }

        return new BenchmarkSettings();
    }

    private static BenchmarkSettings? Deserialize(string path)
    {
        try
        {
            return JsonSerializer.Deserialize<BenchmarkSettings>(File.ReadAllText(path));
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public void Save()
    {
        Directory.CreateDirectory(XdgStorage.DataRoot);
        File.WriteAllText(XdgStorage.SettingsPath, ToJson());
    }

    public string ToJson() => JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
}