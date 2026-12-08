using System;
using System.Formats.Tar;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace XIVBench;

/// <summary>
/// Downloads the umu-launcher zipapp release into $XDG_DATA_HOME/XIVBench/umu/
/// (umu-run + umu_run.py) and uses it as the umu runtime. Mirrors XIVonLinux's
/// UmuManager: Open-Wine-Components/umu-launcher ships a
/// umu-launcher-&lt;tag&gt;-zipapp.tar asset that unpacks to umu-run + umu_run.py
/// (a zipapp running on the system Python). GitHub's REST API rejects requests
/// without a User-Agent (403), so the client carries one.
/// </summary>
public static class UmuInstaller
{
    private const string ReleasesApi =
        "https://api.github.com/repos/Open-Wine-Components/umu-launcher/releases?per_page=10";

    private static readonly HttpClient Http = CreateHttp();

    private static HttpClient CreateHttp()
    {
        var http = new HttpClient();
        http.DefaultRequestHeaders.UserAgent.ParseAdd("XIVBench (FFXIV benchmark launcher)");
        return http;
    }

    /// <summary>The release tag recorded for the installed umu/ directory, or null.</summary>
    public static string? InstalledTag()
    {
        var marker = Path.Combine(XdgStorage.UmuRoot, ".version");
        return File.Exists(marker) ? File.ReadAllText(marker).Trim() : null;
    }

    /// <summary>
    /// Ensures the latest stable umu-launcher is installed under umu/. Downloads
    /// when umu-run is missing or the recorded tag is older than the latest
    /// release. Returns the installed tag, or null when nothing could be
    /// installed (offline, etc.) — callers fall back to the system umu-run.
    /// </summary>
    public static async Task<string?> EnsureInstalledAsync()
    {
        (string Tag, string Url)? latest = null;
        try
        {
            latest = await FetchLatestStableAsync();
        }
        catch (Exception)
        {
            // Offline or API hiccup: keep whatever is installed.
        }

        var installed = InstalledTag();
        if (latest is null)
            return File.Exists(XdgStorage.BundledUmuRun) ? installed : null;
        if (File.Exists(XdgStorage.BundledUmuRun) && installed == latest.Value.Tag)
            return installed;

        try
        {
            await DownloadAndExtractAsync(latest.Value.Tag, latest.Value.Url);
            return latest.Value.Tag;
        }
        catch (Exception)
        {
            return File.Exists(XdgStorage.BundledUmuRun) ? installed : null;
        }
    }

    private static async Task<(string, string)?> FetchLatestStableAsync()
    {
        using var resp = await Http.GetAsync(ReleasesApi);
        resp.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
        foreach (var release in doc.RootElement.EnumerateArray())
        {
            var tag = release.GetProperty("tag_name").GetString() ?? "";
            if (tag.Length == 0
                || tag.Contains("rc", StringComparison.OrdinalIgnoreCase)
                || tag.Contains("beta", StringComparison.OrdinalIgnoreCase)
                || tag.Contains("alpha", StringComparison.OrdinalIgnoreCase))
                continue;

            string? url = null;
            foreach (var asset in release.GetProperty("assets").EnumerateArray())
            {
                var name = asset.GetProperty("name").GetString() ?? "";
                if (name.EndsWith("-zipapp.tar"))
                    url = asset.GetProperty("browser_download_url").GetString();
            }
            if (url is not null)
                return (tag, url);
        }
        return null;
    }

    private static async Task DownloadAndExtractAsync(string tag, string url)
    {
        Directory.CreateDirectory(XdgStorage.DataRoot);
        var tarPath = Path.Combine(XdgStorage.DataRoot, $"{tag}-zipapp.tar");

        using (var fileStream = File.Create(tarPath))
        {
            await using var stream = await Http.GetStreamAsync(url);
            await stream.CopyToAsync(fileStream);
        }

        // The tar packs a top-level umu/ directory (umu-run + umu_run.py);
        // extract to a staging dir, then move its contents up so umu/umu-run
        // sits flat under XIVBench/umu/.
        var staging = Path.Combine(XdgStorage.DataRoot, $"{tag}-staging");
        Directory.CreateDirectory(staging);
        TarFile.ExtractToDirectory(tarPath, staging, true);
        var packed = Path.Combine(staging, "umu");
        var src = Directory.Exists(packed) ? packed : staging;
        foreach (var file in Directory.GetFiles(src, "*", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(src, file);
            var outPath = Path.Combine(XdgStorage.UmuRoot, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
            File.Move(file, outPath, overwrite: true);
        }
        Directory.Delete(staging, true);
        File.Delete(tarPath);

        if (OperatingSystem.IsLinux())
            File.SetUnixFileMode(XdgStorage.BundledUmuRun,
                UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
                UnixFileMode.GroupRead | UnixFileMode.GroupExecute |
                UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
        File.WriteAllText(Path.Combine(XdgStorage.UmuRoot, ".version"), tag + "\n");
    }
}