using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Platform.Storage;

namespace XIVBench;

public partial class MainWindow : Window
{
    private readonly BenchmarkSettings _settings;
    private SettingsWindow? _settingsWindow;
    private Process? _process;
    private bool _running;

    public MainWindow()
    {
        InitializeComponent();
        BenchmarkDefaults.EnsureCreated();
        _settings = BenchmarkSettings.Load();
        BenchmarkPathBox.Text = _settings.BenchmarkPath;
        PrefixPathBox.Text = _settings.PrefixPath;
        ConfigPathBox.Text = _settings.ConfigPath;
        _ = EnsureUmuAsync();
    }

    /// <summary>
    /// Keeps the bundled umu-launcher up to date (downloads it when missing or
    /// outdated). Launches fall back to the system umu-run when this fails.
    /// </summary>
    private async Task EnsureUmuAsync()
    {
        var tag = await UmuInstaller.EnsureInstalledAsync();
        if (_running)
            return;
        if (tag is not null)
            SetStatus($"umu-launcher {tag} ready.");
        else
            SetStatus("umu-launcher not installed — falling back to the system umu-run.", error: true);
    }

    private async void BrowseBenchmark_Click(object? sender, RoutedEventArgs e) =>
        await BrowseFolderAsync(BenchmarkPathBox, validate: true);

    private async void BrowsePrefix_Click(object? sender, RoutedEventArgs e) =>
        await BrowseFolderAsync(PrefixPathBox, validate: false);

    private async void BrowseConfig_Click(object? sender, RoutedEventArgs e) =>
        await BrowseFolderAsync(ConfigPathBox, validate: false);

    private async Task BrowseFolderAsync(TextBox box, bool validate)
    {
        // Avalonia 12 folder picking goes through the platform storage provider
        // (same pattern as XIVonLinux).
        var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions());
        if (folders.Count == 0)
            return;

        box.Text = folders[0].Path.LocalPath;
        if (!validate)
            return;

        var (ok, errors, warnings) = EvercoldLauncher.ValidateBenchmarkDir(folders[0].Path.LocalPath);
        if (!ok)
            SetStatus(string.Join(" ", errors), error: true);
        else if (warnings.Count > 0)
            SetStatus(string.Join(" ", warnings));
        else
            SetStatus("Benchmark folder OK.");
    }

    private void OpenSettings_Click(object? sender, RoutedEventArgs e)
    {
        if (_settingsWindow is null)
        {
            _settingsWindow = new SettingsWindow();
            _settingsWindow.Bind(_settings);
            _settingsWindow.Closed += (_, _) => _settingsWindow = null;
            _settingsWindow.Show();
        }
        else
        {
            _settingsWindow.Activate();
        }
    }

    private async void Launch_Click(object? sender, RoutedEventArgs e) => await LaunchAsync(characterCreation: false);

    private async void CharCreation_Click(object? sender, RoutedEventArgs e) => await LaunchAsync(characterCreation: true);

    private async Task LaunchAsync(bool characterCreation)
    {
        if (_running)
        {
            SetStatus("Benchmark is still running.", error: true);
            return;
        }

        // Pick up any settings-window edits, then persist the folder choices.
        _settingsWindow?.SaveFromUi();
        PersistFolders();

        var (ok, errors, warnings) = EvercoldLauncher.ValidateBenchmarkDir(_settings.BenchmarkPath);
        if (!ok)
        {
            SetStatus(string.Join(" ", errors), error: true);
            return;
        }
        if (warnings.Count > 0)
            SetStatus(string.Join(" ", warnings));

        if (UmuResolver.Resolve(_settings) is null)
        {
            SetStatus("umu-run not found — it downloads automatically on startup; check Settings or your network.", error: true);
            return;
        }

        // Borderless runs at the screen's size (reference launcher behavior).
        int width = _settings.ResX;
        int height = _settings.ResY;
        if (_settings.DisplayMode == 2)
        {
            var screen = Screens.Primary;
            if (screen is not null)
            {
                width = screen.Bounds.Width;
                height = screen.Bounds.Height;
            }
        }

        // Copy the selected game config into the prefix's My Games folder.
        UmuLauncher.DeployGameConfig(_settings);

        EvercoldLauncher.UpdateBenchmarkIni(_settings.BenchmarkPath, width, height);

        var cmdline = EvercoldLauncher.BuildLaunchArgs(_settings, characterCreation);
        string exe = EvercoldLauncher.BenchmarkExePath(_settings.BenchmarkPath);
        string logPath = Path.Combine(XdgStorage.LogsRoot,
            $"evercold-{DateTime.Now:yyyyMMdd-HHmmss}.log");

        SetRunning(true);
        SetStatus(characterCreation ? "Starting character creation…" : "Running benchmark…");

        try
        {
            _process = UmuLauncher.Start(_settings, exe, cmdline);
            var stdoutTask = _process.StandardOutput.ReadToEndAsync();
            var stderrTask = _process.StandardError.ReadToEndAsync();
            await _process.WaitForExitAsync();
            var stdout = await stdoutTask;
            var stderr = await stderrTask;

            UmuLauncher.WriteLog(logPath, UmuLauncher.DescribeLaunch(_settings, characterCreation), stdout, stderr);

            int exitCode = _process.ExitCode;
            _process.Dispose();
            _process = null;
            SetRunning(false);

            if (exitCode != 0)
            {
                SetStatus($"Command execution failed with return code {exitCode}. Log: {logPath}", error: true);
                return;
            }

            var score = EvercoldLauncher.ReadScore(_settings.BenchmarkPath);
            if (score is not null)
            {
                ScoreText.Text = score.Value.Score;
                FpsText.Text = $"{score.Value.FpsAverage} fps avg.";
                ScoreGroup.IsVisible = true;
                SetStatus($"Done. Log: {logPath}");
            }
            else
            {
                SetStatus($"Finished (no score written). Log: {logPath}");
            }
        }
        catch (Exception ex)
        {
            if (_process is not null)
            {
                _process.Dispose();
                _process = null;
            }
            SetRunning(false);
            SetStatus($"Launch failed: {ex.Message}", error: true);
        }
    }

    private void SetRunning(bool running)
    {
        _running = running;
        LaunchButton.IsEnabled = !running;
        CharCreationButton.IsEnabled = !running;
    }

    private void SetStatus(string message, bool error = false)
    {
        StatusText.Text = message;
        StatusText.Foreground = error ? Brushes.Red : Brushes.Gray;
    }

    private void PersistFolders()
    {
        _settings.BenchmarkPath = ExpandPath(TextOf(BenchmarkPathBox));
        _settings.PrefixPath = ExpandPath(TextOf(PrefixPathBox));
        _settings.ConfigPath = ExpandPath(TextOf(ConfigPathBox));
        _settings.Save();
    }

    private static string TextOf(TextBox box) => box.Text ?? "";

    private static string ExpandPath(string path)
    {
        path = path.Trim();
        if (path.StartsWith('~'))
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            path = Path.Combine(home, path.TrimStart('~').TrimStart('/', '\\'));
        }
        return path;
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        PersistFolders();
        if (_running && _process is not null)
        {
            try
            {
                _process.Kill(entireProcessTree: true);
            }
            catch (Exception)
            {
                try
                {
                    _process.Kill();
                }
                catch (Exception)
                {
                    // Already gone.
                }
            }
        }
        base.OnClosing(e);
    }
}