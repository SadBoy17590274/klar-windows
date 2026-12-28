using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace KlarPrototype.Services;

public sealed record UpdateInfo(
    string Version,
    string CurrentVersion,
    string TagName,
    string ReleaseName,
    string ReleaseNotes,
    string ReleaseUrl,
    string InstallerUrl,
    string InstallerFileName,
    string Sha256,
    long InstallerSize);

public sealed record UpdateCheckResult(
    bool IsUpdateAvailable,
    UpdateInfo? Update,
    Version CurrentVersion,
    Version LatestVersion);

public sealed record UpdateDownloadProgress(long BytesReceived, long? TotalBytes);

public sealed class UpdaterException : Exception
{
    public UpdaterException(string message) : base(message) { }
    public UpdaterException(string message, Exception innerException) : base(message, innerException) { }
}

/// <summary>
/// Prüft die neuesten stabilen GitHub-Releases, lädt den Installer und
/// verifiziert ihn gegen SHA256SUMS.txt sowie – falls von GitHub geliefert –
/// gegen den Asset-Digest der Release-API.
/// </summary>
public sealed class GitHubUpdater
{
    public const string Owner = "SadBoy17590274";
    public const string Repository = "klar-windows";
    public const string LatestReleaseApiUrl =
        "https://api.github.com/repos/SadBoy17590274/klar-windows/releases/latest";
    public const string LatestChecksumsUrl =
        "https://github.com/SadBoy17590274/klar-windows/releases/latest/download/SHA256SUMS.txt";
    public const string TrustedReleasePathPrefix = "/SadBoy17590274/klar-windows/releases/download/";

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private readonly string _apiUrl;

    public GitHubUpdater(string? apiUrl = null)
    {
        _apiUrl = string.IsNullOrWhiteSpace(apiUrl) ? LatestReleaseApiUrl : apiUrl.Trim();
    }

    public static string UpdatesDirectory
    {
        get
        {
            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return Path.Combine(local, "Klar", "Updates");
        }
    }

    public static Version GetCurrentVersion()
    {
        var assembly = Assembly.GetEntryAssembly() ?? typeof(GitHubUpdater).Assembly;
        var informational = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (TryParseVersion(informational, out var version)) return version;

        var assemblyVersion = assembly.GetName().Version ?? new Version(1, 0, 0);
        return new Version(assemblyVersion.Major, Math.Max(assemblyVersion.Minor, 0), Math.Max(assemblyVersion.Build, 0));
    }

    public static string FormatVersion(Version version)
        => $"{version.Major}.{Math.Max(version.Minor, 0)}.{Math.Max(version.Build, 0)}";

    /// <summary>Parst Tag- oder Produktversionen wie v1.2.3, 1.2.3+sha oder 1.2.3-rc.1.</summary>
    public static bool TryParseVersion(string? text, out Version version)
    {
        version = new Version(0, 0, 0);
        if (string.IsNullOrWhiteSpace(text)) return false;

        var value = text.Trim();
        if (value.StartsWith('v') || value.StartsWith('V')) value = value[1..];
        var suffix = value.IndexOfAny(new[] { '-', '+' });
        if (suffix >= 0) value = value[..suffix];

        var parts = value.Split('.');
        if (parts.Length is < 2 or > 3) return false;
        if (!int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var major) ||
            !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var minor))
            return false;

        var patch = 0;
        if (parts.Length == 3 &&
            !int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out patch))
            return false;

        version = new Version(major, minor, patch);
        return true;
    }

    public static bool IsTrustedReleaseUrl(string? url, out Uri? uri)
    {
        uri = null;
        if (!Uri.TryCreate(url, UriKind.Absolute, out var candidate)) return false;
        if (!candidate.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)) return false;
        if (!candidate.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase)) return false;
        if (!candidate.AbsolutePath.StartsWith(TrustedReleasePathPrefix, StringComparison.OrdinalIgnoreCase)) return false;
        uri = candidate;
        return true;
    }

    public static Uri RequireTrustedReleaseUrl(string? url, string what = "Download")
    {
        if (!IsTrustedReleaseUrl(url, out var uri) || uri is null)
            throw new UpdaterException($"{what}: Die GitHub-Adresse ist ungültig oder nicht vertrauenswürdig.");
        return uri;
    }

    public static string? ExtractInstallerChecksum(string? checksumText, string installerFileName)
    {
        if (string.IsNullOrWhiteSpace(checksumText) || string.IsNullOrWhiteSpace(installerFileName)) return null;

        foreach (var raw in checksumText.Split('\n'))
        {
            var line = raw.Trim();
            var match = Regex.Match(line, @"^([0-9a-fA-F]{64})\s+\*?(.+)$");
            if (!match.Success) continue;
            var candidateName = Path.GetFileName(match.Groups[2].Value.Trim());
            if (candidateName.Equals(installerFileName, StringComparison.OrdinalIgnoreCase))
                return match.Groups[1].Value.ToLowerInvariant();
        }
        return null;
    }

    /// <summary>
    /// Liest den neuesten stabilen Windows-Installer direkt aus SHA256SUMS.txt.
    /// Diese Datei wird über /releases/latest/download bereitgestellt und ist
    /// nicht vom auf 60 Abfragen pro Stunde begrenzten REST-API-Kontingent abhängig.
    /// </summary>
    public static bool TryExtractLatestInstaller(
        string? checksumText, out Version version, out string installerFileName, out string sha256)
    {
        version = new Version(0, 0, 0);
        installerFileName = string.Empty;
        sha256 = string.Empty;
        if (string.IsNullOrWhiteSpace(checksumText)) return false;

        var found = false;
        foreach (var raw in checksumText.Split('\n'))
        {
            var match = Regex.Match(raw.Trim(),
                @"^([0-9a-fA-F]{64})\s+\*?(Klar-Setup-(\d+\.\d+\.\d+)-win-x64\.exe)$",
                RegexOptions.IgnoreCase);
            if (!match.Success || !TryParseVersion(match.Groups[3].Value, out var candidate)) continue;
            if (found && candidate <= version) continue;

            version = candidate;
            installerFileName = match.Groups[2].Value;
            sha256 = match.Groups[1].Value.ToLowerInvariant();
            found = true;
        }
        return found;
    }

    public async Task<UpdateCheckResult> CheckForUpdatesAsync(Version currentVersion, CancellationToken cancellationToken = default)
    {
        using var client = CreateClient(TimeSpan.FromSeconds(20));
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, _apiUrl);
            request.Headers.Accept.ParseAdd("application/vnd.github+json");
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);

            if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests)
            {
                try
                {
                    return await CheckForUpdatesFromLatestAssetsAsync(client, currentVersion, cancellationToken);
                }
                catch (Exception ex) when (ex is UpdaterException or HttpRequestException)
                {
                    throw new UpdaterException(BuildRateLimitMessage(response), ex);
                }
            }
            if (!response.IsSuccessStatusCode)
                throw new UpdaterException($"GitHub antwortet auf die Update-Abfrage mit HTTP {(int)response.StatusCode}.");

            await using var jsonStream = await response.Content.ReadAsStreamAsync(cancellationToken);
            var release = await JsonSerializer.DeserializeAsync<ReleaseDto>(jsonStream, JsonOptions, cancellationToken)
                ?? throw new UpdaterException("GitHub hat keine lesbare Release-Antwort geliefert.");

            return await BuildResultAsync(client, release, currentVersion, cancellationToken);
        }
        catch (UpdaterException)
        {
            throw;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new UpdaterException("Die Update-Abfrage hat zu lange gedauert. Bitte versuche es erneut.");
        }
        catch (HttpRequestException ex)
        {
            throw new UpdaterException("GitHub ist gerade nicht erreichbar. Bitte prüfe deine Internetverbindung.", ex);
        }
        catch (JsonException ex)
        {
            throw new UpdaterException("Die Update-Antwort von GitHub konnte nicht gelesen werden.", ex);
        }
    }

    private static async Task<UpdateCheckResult> CheckForUpdatesFromLatestAssetsAsync(
        HttpClient client, Version currentVersion, CancellationToken cancellationToken)
    {
        var checksumText = await client.GetStringAsync(LatestChecksumsUrl, cancellationToken);
        if (!TryExtractLatestInstaller(checksumText, out var latestVersion, out var installerName, out var checksum))
            throw new UpdaterException("Im neuesten GitHub-Release wurde kein kompatibler Windows-Installer gefunden.");

        if (latestVersion <= currentVersion)
            return new UpdateCheckResult(false, null, currentVersion, latestVersion);

        var versionText = FormatVersion(latestVersion);
        var tagName = $"v{versionText}";
        var installerUrl = RequireTrustedReleaseUrl(
            $"https://github.com/{Owner}/{Repository}/releases/download/{tagName}/{installerName}", "Installer");
        var releaseUrl = $"https://github.com/{Owner}/{Repository}/releases/tag/{tagName}";
        var info = new UpdateInfo(
            versionText,
            FormatVersion(currentVersion),
            tagName,
            $"Klar {versionText}",
            "Die Update-Prüfung hat die Release-Dateien direkt von GitHub geladen. Die vollständigen Hinweise stehen auf der GitHub-Release-Seite.",
            releaseUrl,
            installerUrl.ToString(),
            installerName,
            checksum,
            0);
        return new UpdateCheckResult(true, info, currentVersion, latestVersion);
    }

    private static string BuildRateLimitMessage(HttpResponseMessage response)
    {
        var reset = string.Empty;
        if (response.Headers.TryGetValues("X-RateLimit-Reset", out var values) &&
            long.TryParse(values.FirstOrDefault(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var unix))
        {
            try
            {
                var local = DateTimeOffset.FromUnixTimeSeconds(unix).ToLocalTime();
                reset = $" Das Limit wird voraussichtlich um {local:HH:mm} Uhr zurückgesetzt.";
            }
            catch (ArgumentOutOfRangeException)
            {
                // Kein verwertbarer Zeitstempel; die allgemeine Meldung bleibt gültig.
            }
        }
        return "GitHub hat das stündliche API-Limit für nicht angemeldete Anfragen erreicht (60 Anfragen pro Stunde und IP)." +
               reset + " Bitte versuche es später erneut.";
    }

    private async Task<UpdateCheckResult> BuildResultAsync(
        HttpClient client, ReleaseDto release, Version currentVersion, CancellationToken cancellationToken)
    {
        // /releases/latest liefert bereits nur stabile Releases. Die Prüfung bleibt
        // trotzdem hier, falls die API-Antwort etwa aus einem Test stammt.
        if (release.Draft || release.Prerelease || !TryParseVersion(release.TagName, out var latestVersion))
            return new UpdateCheckResult(false, null, currentVersion, currentVersion);

        if (latestVersion <= currentVersion)
            return new UpdateCheckResult(false, null, currentVersion, latestVersion);

        var versionText = FormatVersion(latestVersion);
        var tagName = release.TagName?.Trim() ?? $"v{versionText}";
        var installerName = $"Klar-Setup-{versionText}-win-x64.exe";
        var assets = release.Assets ?? new List<AssetDto>();
        var installer = assets.FirstOrDefault(a => a.Name.Equals(installerName, StringComparison.OrdinalIgnoreCase));
        if (installer is null || string.IsNullOrWhiteSpace(installer.BrowserDownloadUrl))
            throw new UpdaterException($"Im Release {tagName} wurde kein kompatibler Installer gefunden.");

        var checksumsAsset = assets.FirstOrDefault(a => a.Name.Equals("SHA256SUMS.txt", StringComparison.OrdinalIgnoreCase));
        if (checksumsAsset is null || string.IsNullOrWhiteSpace(checksumsAsset.BrowserDownloadUrl))
            throw new UpdaterException($"Im Release {tagName} fehlt die SHA256SUMS.txt.");

        var installerUri = RequireTrustedReleaseUrl(installer.BrowserDownloadUrl, "Installer");
        var checksumsUri = RequireTrustedReleaseUrl(checksumsAsset.BrowserDownloadUrl, "Prüfsummen");
        string checksumText;
        try
        {
            checksumText = await client.GetStringAsync(checksumsUri, cancellationToken);
        }
        catch (HttpRequestException ex)
        {
            throw new UpdaterException("Die Prüfsummen des Updates konnten nicht geladen werden.", ex);
        }

        var checksum = ExtractInstallerChecksum(checksumText, installerName)
            ?? throw new UpdaterException($"Für {installerName} wurde keine SHA-256-Prüfsumme gefunden.");

        if (!string.IsNullOrWhiteSpace(installer.Digest))
        {
            const string prefix = "sha256:";
            if (!installer.Digest.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                throw new UpdaterException("Der von GitHub gemeldete Datei-Digest hat ein unbekanntes Format.");
            var apiDigest = installer.Digest[prefix.Length..].Trim().ToLowerInvariant();
            if (!apiDigest.Equals(checksum, StringComparison.Ordinal))
                throw new UpdaterException("Die Prüfsumme in SHA256SUMS.txt stimmt nicht mit GitHubs Datei-Digest überein.");
        }

        var releaseUrl = !string.IsNullOrWhiteSpace(release.HtmlUrl)
            ? release.HtmlUrl
            : $"https://github.com/{Owner}/{Repository}/releases/tag/{tagName}";

        var info = new UpdateInfo(
            versionText,
            FormatVersion(currentVersion),
            tagName,
            string.IsNullOrWhiteSpace(release.Name) ? $"Klar {versionText}" : release.Name,
            release.Body ?? string.Empty,
            releaseUrl,
            installerUri.ToString(),
            installerName,
            checksum,
            installer.Size);

        return new UpdateCheckResult(true, info, currentVersion, latestVersion);
    }

    public async Task<string> DownloadInstallerAsync(
        UpdateInfo update, IProgress<UpdateDownloadProgress>? progress = null, CancellationToken cancellationToken = default)
    {
        var expectedSha = update.Sha256;
        if (string.IsNullOrEmpty(expectedSha) || !Regex.IsMatch(expectedSha, "^[0-9a-f]{64}$"))
            throw new UpdaterException("Die erwartete Prüfsumme des Updates ist ungültig.");

        var fileName = Path.GetFileName(update.InstallerFileName);
        if (string.IsNullOrWhiteSpace(fileName) ||
            !fileName.Equals(update.InstallerFileName, StringComparison.Ordinal) ||
            !fileName.StartsWith("Klar-Setup-", StringComparison.OrdinalIgnoreCase) ||
            !fileName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            throw new UpdaterException("Der Dateiname des Updates ist ungültig.");

        var installerUri = RequireTrustedReleaseUrl(update.InstallerUrl, "Installer");
        var directory = UpdatesDirectory;
        Directory.CreateDirectory(directory);
        var finalPath = Path.Combine(directory, fileName);

        if (File.Exists(finalPath) &&
            (await ComputeSha256Async(finalPath, cancellationToken)).Equals(expectedSha, StringComparison.OrdinalIgnoreCase))
        {
            var length = new FileInfo(finalPath).Length;
            progress?.Report(new UpdateDownloadProgress(length, length));
            CleanupOtherInstallers(directory, finalPath);
            return finalPath;
        }

        var partialPath = finalPath + ".part";
        try
        {
            using var client = CreateClient(TimeSpan.FromMinutes(15));
            using var response = await client.GetAsync(installerUri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (!response.IsSuccessStatusCode)
                throw new UpdaterException($"Der Download von GitHub ist fehlgeschlagen (HTTP {(int)response.StatusCode}).");

            var totalBytes = response.Content.Headers.ContentLength;
            long received = 0;
            var buffer = new byte[81920];

            await using (var source = await response.Content.ReadAsStreamAsync(cancellationToken))
            await using (var destination = new FileStream(
                             partialPath, FileMode.Create, FileAccess.Write, FileShare.None, buffer.Length, useAsync: true))
            {
                int read;
                while ((read = await source.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken)) > 0)
                {
                    await destination.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                    received += read;
                    progress?.Report(new UpdateDownloadProgress(received, totalBytes));
                }
                await destination.FlushAsync(cancellationToken);
            }

            var actual = await ComputeSha256Async(partialPath, cancellationToken);
            if (!FixedTimeEqualsHex(actual, expectedSha))
                throw new UpdaterException("Die heruntergeladene Datei hat eine falsche Prüfsumme. Das Update wurde nicht installiert.");

            File.Move(partialPath, finalPath, overwrite: true);
            progress?.Report(new UpdateDownloadProgress(received, totalBytes));
            CleanupOtherInstallers(directory, finalPath);
            return finalPath;
        }
        catch (UpdaterException)
        {
            throw;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new UpdaterException("Der Download hat zu lange gedauert. Bitte versuche es erneut.");
        }
        catch (HttpRequestException ex)
        {
            throw new UpdaterException("Der Download konnte nicht abgeschlossen werden. Bitte prüfe deine Internetverbindung.", ex);
        }
        catch (IOException ex)
        {
            throw new UpdaterException("Die Update-Datei konnte nicht gespeichert werden.", ex);
        }
        finally
        {
            try
            {
                if (File.Exists(partialPath)) File.Delete(partialPath);
            }
            catch
            {
                // Ein zurückbleibender .part-Rest ist unkritisch und wird beim nächsten Lauf ersetzt.
            }
        }
    }

    public static void LaunchInstaller(string installerPath)
    {
        if (!File.Exists(installerPath))
            throw new UpdaterException("Der heruntergeladene Installer wurde nicht gefunden.");

        var startInfo = new ProcessStartInfo
        {
            FileName = installerPath,
            Arguments = "/SILENT /SUPPRESSMSGBOXES /NORESTART /CURRENTUSER /CLOSEAPPLICATIONS",
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(installerPath) ?? string.Empty
        };

        try
        {
            Process.Start(startInfo);
        }
        catch (Exception ex)
        {
            throw new UpdaterException("Der Installer konnte nicht gestartet werden.", ex);
        }
    }

    public static string ComputeSha256(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }

    private static async Task<string> ComputeSha256Async(string path, CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(
            path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, FileOptions.Asynchronous | FileOptions.SequentialScan);
        var hash = await SHA256.HashDataAsync(stream, cancellationToken);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static bool FixedTimeEqualsHex(string leftHex, string rightHex)
    {
        try
        {
            var left = Convert.FromHexString(leftHex);
            var right = Convert.FromHexString(rightHex);
            return left.Length == right.Length && CryptographicOperations.FixedTimeEquals(left, right);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static void CleanupOtherInstallers(string directory, string keepPath)
    {
        try
        {
            foreach (var file in Directory.EnumerateFiles(directory, "Klar-Setup-*.exe"))
            {
                if (!Path.GetFullPath(file).Equals(Path.GetFullPath(keepPath), StringComparison.OrdinalIgnoreCase))
                    File.Delete(file);
            }
            foreach (var file in Directory.EnumerateFiles(directory, "*.part"))
                File.Delete(file);
        }
        catch
        {
            // Aufräumen ist optional und darf ein gültiges Update nicht verhindern.
        }
    }

    private static HttpClient CreateClient(TimeSpan timeout)
    {
        var client = new HttpClient { Timeout = timeout };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Klar-Updater/1.2");
        return client;
    }

    private sealed class ReleaseDto
    {
        [JsonPropertyName("tag_name")] public string? TagName { get; set; }
        [JsonPropertyName("name")] public string? Name { get; set; }
        [JsonPropertyName("body")] public string? Body { get; set; }
        [JsonPropertyName("html_url")] public string? HtmlUrl { get; set; }
        [JsonPropertyName("draft")] public bool Draft { get; set; }
        [JsonPropertyName("prerelease")] public bool Prerelease { get; set; }
        [JsonPropertyName("assets")] public List<AssetDto>? Assets { get; set; }
    }

    private sealed class AssetDto
    {
        [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
        [JsonPropertyName("browser_download_url")] public string? BrowserDownloadUrl { get; set; }
        [JsonPropertyName("size")] public long Size { get; set; }
        [JsonPropertyName("digest")] public string? Digest { get; set; }
    }
}
