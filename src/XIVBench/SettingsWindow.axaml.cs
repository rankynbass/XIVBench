using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Platform.Storage;

namespace XIVBench;

/// <summary>
/// Second window with every option from the reference launcher
/// (doitsujin/ffxiv-benchmark-launcher): its Wine group maps to Runtime (umu-run +
/// Proton + environment), plus the full Graphics tab with presets. Edits apply to
/// the shared settings object; saving persists to the config folder.
/// </summary>
public partial class SettingsWindow : Window
{
    private BenchmarkSettings _settings = new();
    private readonly List<string> _protonPaths = new();

    /// <summary>Public parameterless constructor (Avalonia XAML loader requirement);
    /// call <see cref="Bind"/> with the shared settings before showing.</summary>
    public SettingsWindow()
    {
        InitializeComponent();
    }

    public void Bind(BenchmarkSettings settings)
    {
        _settings = settings;
        BuildProtonOptions();
        LoadToUi();
    }

    private void BuildProtonOptions()
    {
        _protonPaths.Clear();
        ProtonCombo.Items.Clear();

        _protonPaths.Add(""); // index 0: umu auto-selects the latest UMU-Proton
        ProtonCombo.Items.Add("Auto (latest UMU-Proton)");

        foreach (var path in ProtonLocator.FindProtonBuilds())
        {
            _protonPaths.Add(path);
            ProtonCombo.Items.Add(Path.GetFileName(path));
        }

        int selected = 0;
        if (!string.IsNullOrEmpty(_settings.ProtonPath))
        {
            int index = _protonPaths.IndexOf(_settings.ProtonPath);
            if (index < 0)
            {
                _protonPaths.Add(_settings.ProtonPath);
                ProtonCombo.Items.Add($"(custom) {Path.GetFileName(_settings.ProtonPath)}");
                index = _protonPaths.Count - 1;
            }
            selected = index;
        }
        ProtonCombo.SelectedIndex = selected;
    }

    public void LoadToUi()
    {
        UmuRunPathBox.Text = _settings.UmuRunPath;
        // Empty = auto: show what would be used (bundled umu, else system).
        UmuRunPathBox.PlaceholderText = "auto: " + UmuResolver.AutoHint();
        EnvironmentBox.Text = _settings.WineEnvironment;

        DisplayModeCombo.SelectedIndex = _settings.DisplayMode;
        ResXBox.Text = _settings.ResX.ToString();
        ResYBox.Text = _settings.ResY.ToString();
        ResScaleSlider.Value = _settings.ResScale;
        ResScaleValue.Text = _settings.ResScale + "%";
        ResDynamicCombo.SelectedIndex = _settings.ResDynamic;
        UpscalerCombo.SelectedIndex = _settings.Upscaler;

        LodCheck.IsChecked = _settings.Lod;
        DynamicGrassCheck.IsChecked = _settings.DynamicGrass;
        AaCombo.SelectedIndex = _settings.AntiAliasingType;
        ReflectionsCombo.SelectedIndex = _settings.Reflection;
        TransparentLightingCombo.SelectedIndex = _settings.Translucent;
        GrassQualityCombo.SelectedIndex = _settings.GrassQuality;
        ParallaxOcclusionCombo.SelectedIndex = _settings.ParallaxOcclusion;
        TessellationCombo.SelectedIndex = _settings.Tessellation;
        GlareCombo.SelectedIndex = _settings.Glare;
        TextureResolutionCombo.SelectedIndex = _settings.TextureRes;
        TextureFilterCombo.SelectedIndex = _settings.TextureFilter;

        ShadowLodCheck.IsChecked = _settings.ShadowLod;
        ShadowLodSceneCheck.IsChecked = _settings.ShadowLodScene;
        ShadowSelfCheck.IsChecked = _settings.ShadowSelf;
        ShadowOtherCheck.IsChecked = _settings.ShadowOther;
        ShadowResolutionCombo.SelectedIndex = _settings.ShadowResolution;
        ShadowCascadingCombo.SelectedIndex = _settings.ShadowCascading;
        ShadowSofteningCombo.SelectedIndex = _settings.ShadowSoft;
        ShadowCastersCombo.SelectedIndex = _settings.ShadowCasters;

        VignetteCheck.IsChecked = _settings.Vignette;
        RadialBlurCheck.IsChecked = _settings.RadialBlur;
        DepthOfFieldCheck.IsChecked = _settings.DepthOfField;
        AmbientOcclusionCombo.SelectedIndex = _settings.Ssao;
        GlareEffectCombo.SelectedIndex = _settings.GlareEffect;
        WaterRefractionCombo.SelectedIndex = _settings.WaterRefraction;
        CloudQualityCombo.SelectedIndex = _settings.CloudQuality;

        MovementSelfCombo.SelectedIndex = _settings.PhysicsSelf;
        MovementOtherCombo.SelectedIndex = _settings.PhysicsOther;

        if (ProtonCombo.SelectedIndex < 0)
            ProtonCombo.SelectedIndex = 0;
    }

    /// <summary>Read the UI into the settings object (no persist).</summary>
    private void ReadUi()
    {
        _settings.UmuRunPath = (UmuRunPathBox.Text ?? "").Trim();
        _settings.WineEnvironment = (EnvironmentBox.Text ?? "").Trim();

        if (ProtonCombo.SelectedIndex >= 0 && ProtonCombo.SelectedIndex < _protonPaths.Count)
            _settings.ProtonPath = _protonPaths[ProtonCombo.SelectedIndex];

        _settings.DisplayMode = Clamp(DisplayModeCombo.SelectedIndex, 0, 2);
        if (int.TryParse(ResXBox.Text, out int resX) && resX > 0) _settings.ResX = resX;
        if (int.TryParse(ResYBox.Text, out int resY) && resY > 0) _settings.ResY = resY;
        _settings.ResScale = (int)Math.Clamp(ResScaleSlider.Value, 50, 100);
        _settings.ResDynamic = Clamp(ResDynamicCombo.SelectedIndex, 0, 3);
        _settings.Upscaler = Clamp(UpscalerCombo.SelectedIndex, 0, 1);

        _settings.Lod = LodCheck.IsChecked == true;
        _settings.DynamicGrass = DynamicGrassCheck.IsChecked == true;
        _settings.AntiAliasingType = Clamp(AaCombo.SelectedIndex, 0, 3);
        _settings.Reflection = Clamp(ReflectionsCombo.SelectedIndex, 0, 3);
        _settings.Translucent = Clamp(TransparentLightingCombo.SelectedIndex, 0, 1);
        _settings.GrassQuality = Clamp(GrassQualityCombo.SelectedIndex, 0, 3);
        _settings.ParallaxOcclusion = Clamp(ParallaxOcclusionCombo.SelectedIndex, 0, 1);
        _settings.Tessellation = Clamp(TessellationCombo.SelectedIndex, 0, 1);
        _settings.Glare = Clamp(GlareCombo.SelectedIndex, 0, 1);
        _settings.TextureRes = Clamp(TextureResolutionCombo.SelectedIndex, 0, 1);
        _settings.TextureFilter = Clamp(TextureFilterCombo.SelectedIndex, 0, 3);

        _settings.ShadowLod = ShadowLodCheck.IsChecked == true;
        _settings.ShadowLodScene = ShadowLodSceneCheck.IsChecked == true;
        _settings.ShadowSelf = ShadowSelfCheck.IsChecked == true;
        _settings.ShadowOther = ShadowOtherCheck.IsChecked == true;
        _settings.ShadowResolution = Clamp(ShadowResolutionCombo.SelectedIndex, 0, 2);
        _settings.ShadowCascading = Clamp(ShadowCascadingCombo.SelectedIndex, 0, 2);
        _settings.ShadowSoft = Clamp(ShadowSofteningCombo.SelectedIndex, 0, 2);
        _settings.ShadowCasters = Clamp(ShadowCastersCombo.SelectedIndex, 0, 2);

        _settings.Vignette = VignetteCheck.IsChecked == true;
        _settings.RadialBlur = RadialBlurCheck.IsChecked == true;
        _settings.DepthOfField = DepthOfFieldCheck.IsChecked == true;
        _settings.Ssao = Clamp(AmbientOcclusionCombo.SelectedIndex, 0, 6);
        _settings.GlareEffect = Clamp(GlareEffectCombo.SelectedIndex, 0, 2);
        _settings.WaterRefraction = Clamp(WaterRefractionCombo.SelectedIndex, 0, 2);
        _settings.CloudQuality = Clamp(CloudQualityCombo.SelectedIndex, 0, 2);

        _settings.PhysicsSelf = Clamp(MovementSelfCombo.SelectedIndex, 0, 2);
        _settings.PhysicsOther = Clamp(MovementOtherCombo.SelectedIndex, 0, 2);
    }

    /// <summary>Read the UI into the settings object and persist (called by the main
    /// window before launching, by Save, and on close — like the reference's save-on-quit).</summary>
    public void SaveFromUi()
    {
        ReadUi();
        _settings.Save();
    }

    private static int Clamp(int value, int min, int max) => Math.Clamp(value, min, max);

    private void Preset_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string tag } && int.TryParse(tag, out int preset))
        {
            ReadUi();
            EvercoldLauncher.ApplyPreset(_settings, preset);
            LoadToUi();
            SettingsStatus.Text = "Preset applied.";
        }
    }

    private void ResScale_ValueChanged(object? sender, RangeBaseValueChangedEventArgs e)
    {
        if (ResScaleValue is not null)
            ResScaleValue.Text = ((int)e.NewValue) + "%";
    }

    private async void BrowseUmuRun_Click(object? sender, RoutedEventArgs e)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            AllowMultiple = false,
        });

        if (files.Count > 0)
            UmuRunPathBox.Text = files[0].Path.LocalPath;
    }

    private void Save_Click(object? sender, RoutedEventArgs e)
    {
        SaveFromUi();
        SettingsStatus.Text = "Saved.";
    }

    private void Close_Click(object? sender, RoutedEventArgs e) => Close();

    protected override void OnClosed(EventArgs e)
    {
        // The reference launcher saves its config on quit; do the same.
        SaveFromUi();
        base.OnClosed(e);
    }
}