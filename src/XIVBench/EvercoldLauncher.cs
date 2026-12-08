using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace XIVBench;

/// <summary>
/// Evercold (the FFXIV official benchmark) launch logic, ported from
/// doitsujin/ffxiv-benchmark-launcher (ffxiv-benchmark.py): the SYS.* command line,
/// the ffxivbenchmarklauncher.ini edits, score extraction, and graphics presets.
/// The argument-name typos (DynamicRezo*, GraphicsRezo*, TextureRezo*) are preserved
/// because the benchmark parses them as-is.
/// </summary>
public static class EvercoldLauncher
{
    public const string ExeRelativePath = "game/ffxiv_dx11.exe";
    public const string IniFileName = "ffxivbenchmarklauncher.ini";

    public static string BenchmarkExePath(string benchmarkDir) => Path.Combine(benchmarkDir, "game", "ffxiv_dx11.exe");

    public static string BenchmarkIniPath(string benchmarkDir) => Path.Combine(benchmarkDir, IniFileName);

    /// <summary>
    /// Reference-launcher folder check: the benchmark executable must exist; the
    /// game/sqpack/ex5 pack marks a version whose graphics options the launcher
    /// supports (warning only — the benchmark still runs).
    /// </summary>
    public static (bool Ok, List<string> Errors, List<string> Warnings) ValidateBenchmarkDir(string benchmarkDir)
    {
        var errors = new List<string>();
        var warnings = new List<string>();

        if (string.IsNullOrWhiteSpace(benchmarkDir) || !Directory.Exists(benchmarkDir))
        {
            errors.Add($"Benchmark directory not found: {benchmarkDir}");
            return (false, errors, warnings);
        }

        if (!File.Exists(BenchmarkExePath(benchmarkDir)))
            errors.Add($"Benchmark executable ({BenchmarkExePath(benchmarkDir)}) not found.");

        if (!Directory.Exists(Path.Combine(benchmarkDir, "game", "sqpack", "ex5")))
            warnings.Add("Unsupported version of the FFXIV benchmark detected. Graphics options will not work as expected.");

        return (errors.Count == 0, errors, warnings);
    }

    /// <summary>Full launch arguments: the SYS.* line plus Bench.CharacterCreation=1.</summary>
    public static List<string> BuildLaunchArgs(BenchmarkSettings settings, bool characterCreation)
    {
        var cmdline = BuildCmdline(settings, vsync: characterCreation);
        if (characterCreation)
            cmdline.Add("Bench.CharacterCreation=1");
        return cmdline;
    }

    /// <summary>
    /// Builds the benchmark's SYS.* command line — exact port of the reference
    /// launcher's build_cmdline(). 'vsync' selects SYS.Fps (the reference runs the
    /// benchmark with it off and character creation with it on).
    /// </summary>
    public static List<string> BuildCmdline(BenchmarkSettings s, bool vsync)
    {
        int textureFilterType = 2;
        int textureFilterAnisotropy = 2;

        if (s.TextureFilter >= 3)
            textureFilterType = 1;
        else
            textureFilterAnisotropy = 2 - s.TextureFilter;

        int dynamicResoType = 0;
        int dynamicResoThreshold = 0;

        if (s.ResDynamic > 0)
        {
            dynamicResoType = 1;
            dynamicResoThreshold = s.ResDynamic - 1;
        }

        return new List<string>
        {
            "SYS.Language=1",
            "SYS.Fps=" + (vsync ? 1 : 0),
            "SYS.ScreenMode=" + s.DisplayMode,
            "SYS.ScreenWidth=" + s.ResX,
            "SYS.ScreenHeight=" + s.ResY,
            "SYS.FullScreenWidth=" + s.ResX,
            "SYS.FullScreenHeight=" + s.ResY,
            "SYS.DynamicRezoType=" + dynamicResoType,
            "SYS.DynamicRezoThreshold=" + dynamicResoThreshold,
            "SYS.GraphicsRezoScale=" + s.ResScale,
            "SYS.GraphicsRezoUpscaleType=" + s.Upscaler,
            "SYS.LodType_DX11=" + Bool(s.Lod),
            "SYS.GrassEnableDynamicInterference=" + Bool(s.DynamicGrass),
            "SYS.ReflectionType_DX11=" + (3 - s.Reflection),
            "SYS.AntiAliasing_DX11=" + (3 - s.AntiAliasingType),
            "SYS.TranslucentQuality_DX11=" + (1 - s.Translucent),
            "SYS.GrassQuality_DX11=" + (3 - s.GrassQuality),
            "SYS.ShadowLOD_DX11=" + Bool(s.ShadowLod),
            "SYS.ShadowBgLOD=" + Bool(s.ShadowLodScene),
            "SYS.ShadowVisibilityTypeSelf_DX11=" + Bool(s.ShadowSelf),
            "SYS.ShadowVisibilityTypeOther_DX11=" + Bool(s.ShadowOther),
            "SYS.ShadowTextureSizeType_DX11=" + (2 - s.ShadowResolution),
            "SYS.ShadowCascadeCountType_DX11=" + (2 - s.ShadowCascading),
            "SYS.ShadowSoftShadowType_DX11=" + (2 - s.ShadowSoft),
            "SYS.ShadowLightValidType=" + (2 - s.ShadowCasters),
            "SYS.PhysicsTypeSelf_DX11=" + (2 - s.PhysicsSelf),
            "SYS.PhysicsTypeOther_DX11=" + (2 - s.PhysicsOther),
            "SYS.TextureRezoType=" + (1 - s.TextureRes),
            "SYS.TextureFilterQuality_DX11=" + textureFilterType,
            "SYS.TextureAnisotropicQuality_DX11=" + textureFilterAnisotropy,
            "SYS.Vignetting_DX11=" + Bool(s.Vignette),
            "SYS.RadialBlur_DX11=" + Bool(s.RadialBlur),
            "SYS.SSAO_DX11=" + (6 - s.Ssao),
            "SYS.Glare_DX11=" + (2 - s.GlareEffect),
            "SYS.DepthOfField_DX11=" + Bool(s.DepthOfField),
            "SYS.ParallaxOcclusion_DX11=" + (1 - s.ParallaxOcclusion),
            "SYS.Tessellation_DX11=" + (1 - s.Tessellation),
            "SYS.GlareRepresentation_DX11=" + (1 - s.Glare),
            "SYS.DistortionWater_DX11=" + (2 - s.WaterRefraction),
            "SYS.CloudQuality=" + (2 - s.CloudQuality),
            "SYS.UiAssetType=1",
        };
    }

    private static string Bool(bool value) => value ? "1" : "0";

    /// <summary>
    /// Edits the benchmark's ffxivbenchmarklauncher.ini the way the reference
    /// launcher does: force language, custom spec (SPEC_DX11=8) and screen size in
    /// [EVN]. Conservative: only touched when every key we overwrite already exists.
    /// Line-based so comments and formatting survive. Borderless runs use the passed
    /// screen size. Returns true when the file was updated.
    /// </summary>
    public static bool UpdateBenchmarkIni(string benchmarkDir, int width, int height)
    {
        string path = BenchmarkIniPath(benchmarkDir);
        if (!File.Exists(path))
            return false;

        string content = File.ReadAllText(path);
        string newline = content.Contains("\r\n") ? "\r\n" : "\n";
        var lines = content.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);

        int sectionStart = FindSection(lines, "EVN");
        if (sectionStart < 0)
            return false;

        int sectionEnd = SectionEnd(lines, sectionStart);

        // The reference falls back to the pre-Evercold misspelling of 'language'.
        string? langKey = FindKey(lines, sectionStart, sectionEnd, "LANGUAGE") is not null ? "LANGUAGE"
            : FindKey(lines, sectionStart, sectionEnd, "LAUNGUAGE") is not null ? "LAUNGUAGE"
            : null;

        // Ultra-conservative: don't touch the configuration unless we can find the
        // options we're overwriting (reference launcher comment).
        if (langKey is null
            || FindKey(lines, sectionStart, sectionEnd, "SPEC_DX11") is null
            || FindKey(lines, sectionStart, sectionEnd, "SCREENWIDTH_DX11") is null
            || FindKey(lines, sectionStart, sectionEnd, "SCREENHEIGHT_DX11") is null)
            return false;

        SetKey(lines, sectionStart, sectionEnd, langKey, "1");
        // Always pretend we're using custom settings; validating all the settings
        // against the presets is annoying (reference launcher comment).
        SetKey(lines, sectionStart, sectionEnd, "SPEC_DX11", "8");
        // This may or may not be the resolution the benchmark will actually run at.
        SetKey(lines, sectionStart, sectionEnd, "SCREENWIDTH_DX11", width.ToString());
        SetKey(lines, sectionStart, sectionEnd, "SCREENHEIGHT_DX11", height.ToString());

        File.WriteAllText(path, string.Join(newline, lines));
        return true;
    }

    /// <summary>Reads the benchmark's written [SCORE] section (score + average fps).</summary>
    public static (string Score, string FpsAverage)? ReadScore(string benchmarkDir)
    {
        string path = BenchmarkIniPath(benchmarkDir);
        if (!File.Exists(path))
            return null;

        var lines = File.ReadAllLines(path);
        int sectionStart = FindSection(lines, "SCORE");
        if (sectionStart < 0)
            return null;

        int sectionEnd = SectionEnd(lines, sectionStart);

        string? score = FindKeyValue(lines, sectionStart, sectionEnd, "SCORE");
        string? fps = FindKeyValue(lines, sectionStart, sectionEnd, "SCORE_FPSAVERAGE");
        if (score is null || fps is null)
            return null;

        return (score, fps);
    }

    private static int FindSection(string[] lines, string name)
    {
        for (int i = 0; i < lines.Length; i++)
        {
            if (lines[i].Trim() == $"[{name}]")
                return i;
        }
        return -1;
    }

    private static int SectionEnd(string[] lines, int sectionStart)
    {
        for (int i = sectionStart + 1; i < lines.Length; i++)
        {
            var trimmed = lines[i].Trim();
            if (trimmed.StartsWith('[') && trimmed.EndsWith(']'))
                return i;
        }
        return lines.Length;
    }

    private static int? FindKey(string[] lines, int sectionStart, int sectionEnd, string key)
    {
        for (int i = sectionStart + 1; i < sectionEnd; i++)
        {
            if (Regex.IsMatch(lines[i], @"^\s*" + Regex.Escape(key) + @"\s*="))
                return i;
        }
        return null;
    }

    private static void SetKey(string[] lines, int sectionStart, int sectionEnd, string key, string value)
    {
        int? index = FindKey(lines, sectionStart, sectionEnd, key);
        if (index is null)
            return;

        var match = Regex.Match(lines[index.Value], @"^(\s*" + Regex.Escape(key) + @"\s*=).*$");
        lines[index.Value] = match.Groups[1].Value + value;
    }

    private static string? FindKeyValue(string[] lines, int sectionStart, int sectionEnd, string key)
    {
        for (int i = sectionStart + 1; i < sectionEnd; i++)
        {
            var match = Regex.Match(lines[i], @"^\s*" + Regex.Escape(key) + @"\s*=\s*(.*?)\s*$");
            if (match.Success)
                return match.Groups[1].Value;
        }
        return null;
    }

    /// <summary>
    /// Graphics presets — exact port of the reference launcher's apply_preset():
    /// 0 Maximum, 1 High (Desktop), 2 High (Laptop), 3 Standard (Desktop),
    /// 4 Standard (Laptop). Only the fields the reference sets are touched.
    /// </summary>
    public static void ApplyPreset(BenchmarkSettings s, int preset)
    {
        s.ShadowSelf = true;
        s.RadialBlur = true;

        s.Lod = preset >= 2;                 // distance LOD on from High (Laptop) down
        s.DynamicGrass = preset <= 2;
        s.ShadowLod = preset >= 1;
        s.ShadowLodScene = preset >= 3;
        s.ShadowOther = preset <= 2;
        s.Vignette = preset <= 2;
        s.DepthOfField = true;
        s.PhysicsSelf = 0;                   // Full
        s.GlareEffect = 0;
        s.WaterRefraction = 0;
        s.ResScale = 100;

        // Maximum keeps resolution static; everything else drops below 60 FPS.
        s.ResDynamic = preset == 0 ? 0 : 3;

        if (preset <= 1)
        {
            s.Reflection = 0;
            s.Translucent = 0;
            s.Glare = 0;
            s.ShadowResolution = 0;
        }
        else
        {
            s.Reflection = 3;
            s.Translucent = 1;
            s.Glare = 1;
            s.ShadowResolution = 1;
        }

        s.AntiAliasingType = preset <= 1 ? 0 : preset <= 3 ? 2 : 3;

        if (preset == 0)
        {
            s.ShadowSoft = 0;
            s.ShadowCasters = 0;
        }
        else if (preset <= 2)
        {
            s.ShadowSoft = 1;
            s.ShadowCasters = 1;
        }
        else
        {
            s.ShadowSoft = 2;
            s.ShadowCasters = 2;
        }

        if (preset <= 2)
        {
            s.Tessellation = 0;
            s.ParallaxOcclusion = 0;
            s.ShadowCascading = 0;
            s.TextureRes = 0;
        }
        else
        {
            s.Tessellation = 1;
            s.ParallaxOcclusion = 1;
            s.ShadowCascading = 1;
            s.TextureRes = 1;
        }

        s.GrassQuality = preset < 2 ? 0 : preset == 2 ? 1 : 2;

        s.TextureFilter = preset switch
        {
            0 => 0,
            1 => 1,
            2 => 2,
            _ => 3,
        };

        s.Ssao = preset == 0 ? 0 : preset <= 2 ? 1 : 3;

        s.PhysicsOther = preset < 3 ? 0 : preset == 3 ? 1 : 2;

        s.CloudQuality = preset == 0 ? 0 : preset == 1 ? 1 : 2;
    }
}