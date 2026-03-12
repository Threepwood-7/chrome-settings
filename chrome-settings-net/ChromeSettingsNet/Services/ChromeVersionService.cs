using System.Diagnostics;
using System.Text.Json;
using Microsoft.Win32;
using ChromeSettingsNet.Models;

namespace ChromeSettingsNet.Services;

public sealed class ChromeVersionService
{
    public async Task<ChromeVersionInfo> DetectAsync(CancellationToken cancellationToken = default)
    {
        var installed = DetectInstalled();
        var latest = await FetchLatestStableAsync(cancellationToken);

        var lag = string.Empty;
        if (!string.IsNullOrWhiteSpace(installed.version) && !string.IsNullOrWhiteSpace(latest))
        {
            if (TryParseVersion(installed.version, out var localVersion) && TryParseVersion(latest, out var latestVersion) && localVersion < latestVersion)
            {
                lag = $"Installed version {installed.version} is behind latest stable {latest}.";
            }
        }

        return new ChromeVersionInfo
        {
            InstalledVersion = string.IsNullOrWhiteSpace(installed.version) ? "Not detected" : installed.version,
            Source = installed.source,
            LatestStableVersion = latest,
            LagNote = lag,
            CheckedAtUtc = DateTimeOffset.UtcNow
        };
    }

    private static (string? version, string source) DetectInstalled()
    {
        var candidates = new List<(RegistryHive hive, string path, string source)>
        {
            (RegistryHive.CurrentUser, @"Software\Google\Chrome\BLBeacon", "HKCU BLBeacon"),
            (RegistryHive.LocalMachine, @"SOFTWARE\Google\Chrome\BLBeacon", "HKLM BLBeacon"),
            (RegistryHive.LocalMachine, @"SOFTWARE\WOW6432Node\Google\Chrome\BLBeacon", "HKLM WOW6432 BLBeacon")
        };

        foreach (var (hive, path, source) in candidates)
        {
            var version = ReadRegistryString(hive, path, "version");
            if (!string.IsNullOrWhiteSpace(version))
            {
                return (version, source);
            }
        }

        var chromePath = ReadRegistryString(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\chrome.exe", "")
                         ?? @"C:\Program Files\Google\Chrome\Application\chrome.exe";

        if (File.Exists(chromePath))
        {
            var fileVersion = FileVersionInfo.GetVersionInfo(chromePath).FileVersion;
            if (!string.IsNullOrWhiteSpace(fileVersion))
            {
                return (fileVersion, "chrome.exe file version");
            }
        }

        return (null, "Not found");
    }

    private static async Task<string?> FetchLatestStableAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var client = new HttpClient();
            var url = "https://chromiumdash.appspot.com/fetch_releases?channel=Stable&platform=Windows&num=1";
            var json = await client.GetStringAsync(url, cancellationToken);
            using var doc = JsonDocument.Parse(json);
            var first = doc.RootElement.EnumerateArray().FirstOrDefault();
            if (first.ValueKind == JsonValueKind.Object && first.TryGetProperty("version", out var versionElement))
            {
                return versionElement.GetString();
            }
        }
        catch
        {
            // Network issues are non-fatal.
        }

        return null;
    }

    private static string? ReadRegistryString(RegistryHive hive, string path, string name)
    {
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
            using var key = baseKey.OpenSubKey(path, writable: false);
            if (key is null)
            {
                return null;
            }

            var raw = string.IsNullOrEmpty(name) ? key.GetValue(null) : key.GetValue(name);
            return raw?.ToString();
        }
        catch
        {
            return null;
        }
    }

    private static bool TryParseVersion(string input, out Version version)
    {
        version = new Version(0, 0);
        var parts = input.Split('.', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2)
        {
            return false;
        }

        var normalized = string.Join('.', parts.Take(4));
        if (Version.TryParse(normalized, out var parsed) && parsed is not null)
        {
            version = parsed;
            return true;
        }

        version = new Version(0, 0);
        return false;
    }
}
