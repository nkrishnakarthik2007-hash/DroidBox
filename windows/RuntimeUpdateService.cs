using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.IO.Compression;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;

namespace DroidBox.Windows;

/// <summary>
/// Downloads NKK Runtime packages published as assets on the latest stable GitHub release.
/// Installs side-by-side and switches a small current.json pointer only after validation.
/// User APKs and runtime data are stored elsewhere and are never touched.
/// </summary>
internal sealed class RuntimeUpdateService
{
    private const string Repository = "nkrishnakarthik2007-hash/DroidBox";
    private const string RuntimeAssetName = "NKKRuntime-win-x64.zip";
    private const string ChecksumAssetName = "NKKRuntime-win-x64.sha256";
    private static readonly HttpClient Http = CreateClient();
    private readonly string _root = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "NKK", "NKKRuntime");

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(15) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("NKK-DroidBox-RuntimeUpdater/1.0");
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        return client;
    }

    public string? GetCurrentInstalledRuntime()
    {
        try
        {
            var pointer = Path.Combine(_root, "current.json");
            if (!File.Exists(pointer)) return null;
            using var json = JsonDocument.Parse(File.ReadAllText(pointer));
            var relative = json.RootElement.GetProperty("runtimeDirectory").GetString();
            if (string.IsNullOrWhiteSpace(relative)) return null;
            var full = Path.GetFullPath(Path.Combine(_root, relative));
            if (!full.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) return null;
            var exe = Path.Combine(full, "lunaria.exe");
            return File.Exists(exe) && File.Exists(Path.Combine(full, "runtime-info.json")) ? exe : null;
        }
        catch { return null; }
    }

    public async Task<string?> CheckAndInstallLatestAsync(
        string? currentRuntimePath,
        IProgress<string>? progress,
        CancellationToken cancellationToken)
    {
        using var response = await Http.GetAsync(
            $"https://api.github.com/repos/{Repository}/releases/latest",
            HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();
        using var releaseStream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var release = await JsonDocument.ParseAsync(releaseStream, cancellationToken: cancellationToken);
        var root = release.RootElement;
        var tag = root.GetProperty("tag_name").GetString() ?? throw new InvalidDataException("Release tag is missing.");
        if (!Version.TryParse(tag.TrimStart('v', 'V'), out var releaseVersion))
            throw new InvalidDataException("Runtime release tag is not a numeric version.");

        var currentVersion = ReadRuntimeVersion(currentRuntimePath);
        if (currentVersion is not null && releaseVersion <= currentVersion) return null;

        var assets = root.GetProperty("assets").EnumerateArray().ToDictionary(
            x => x.GetProperty("name").GetString() ?? "",
            x => x.GetProperty("browser_download_url").GetString() ?? "",
            StringComparer.OrdinalIgnoreCase);
        if (!assets.TryGetValue(RuntimeAssetName, out var packageUrl) ||
            !assets.TryGetValue(ChecksumAssetName, out var checksumUrl))
            return null; // Existing launcher-only releases are not runtime releases.

        progress?.Report($"NKK Runtime {releaseVersion} is available. Downloading…");
        using var packageResponse = await Http.GetAsync(packageUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        packageResponse.EnsureSuccessStatusCode();
        var stagingRoot = Path.Combine(_root, "staging");
        Directory.CreateDirectory(stagingRoot);
        var packagePath = Path.Combine(stagingRoot, Guid.NewGuid().ToString("N") + ".zip");
        if (packageResponse.Content.Headers.ContentLength is long length && length > 1_500_000_000)
            throw new InvalidDataException("Runtime package exceeds the 1.5 GB safety limit.");
        var extractDirectory = Path.Combine(stagingRoot, "extract-" + Guid.NewGuid().ToString("N"));

        try
        {
            // Enforce the limit while downloading too, including servers that omit Content-Length.
            await using (var input = await packageResponse.Content.ReadAsStreamAsync(cancellationToken))
            await using (var output = new FileStream(packagePath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                var buffer = new byte[81920];
                long totalBytes = 0;
                int read;
                while ((read = await input.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken)) > 0)
                {
                    totalBytes += read;
                    if (totalBytes > 1_500_000_000)
                        throw new InvalidDataException("Runtime package exceeds the 1.5 GB safety limit.");
                    await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                }
            }
            using var checksumResponse = await Http.GetAsync(checksumUrl, cancellationToken);
            checksumResponse.EnsureSuccessStatusCode();
            var checksumText = await checksumResponse.Content.ReadAsStringAsync(cancellationToken);
            var expected = checksumText.Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
            if (expected is null || expected.Length != 64 || !expected.All(Uri.IsHexDigit))
                throw new InvalidDataException("Runtime checksum asset is malformed.");
            await using var packageStream = File.OpenRead(packagePath);
            var actual = Convert.ToHexString(await SHA256.HashDataAsync(packageStream, cancellationToken));
            if (!CryptographicOperations.FixedTimeEquals(
                Convert.FromHexString(expected), Convert.FromHexString(actual)))
                throw new InvalidDataException("NKK Runtime package SHA-256 verification failed.");
            if (new FileInfo(packagePath).Length > 1_500_000_000)
                throw new InvalidDataException("Runtime package exceeds the 1.5 GB safety limit.");

            // Inspect archive limits BEFORE extracting any entry to disk.
            using (var entries = ZipFile.OpenRead(packagePath))
            {
                if (entries.Entries.Count > 20000 || entries.Entries.Sum(x => x.Length) > 2_000_000_000)
                    throw new InvalidDataException("Runtime archive exceeds extraction safety limits.");
            }

            var versionDirectoryName = "versions/" + releaseVersion;
            var versionDirectory = Path.Combine(_root, versionDirectoryName.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(extractDirectory);
            ZipFile.ExtractToDirectory(packagePath, extractDirectory, overwriteFiles: false);
            var runtimeExe = Path.Combine(extractDirectory, "lunaria.exe");
            var metadata = Path.Combine(extractDirectory, "runtime-info.json");
            if (!File.Exists(runtimeExe) || !File.Exists(metadata))
                throw new InvalidDataException("Runtime package is missing its executable or platform metadata.");

            using (var metadataJson = JsonDocument.Parse(await File.ReadAllTextAsync(metadata, cancellationToken)))
            {
                var platform = metadataJson.RootElement.GetProperty("androidApiLevel").GetInt32();
                var packageVersion = metadataJson.RootElement.GetProperty("runtimeVersion").GetString();
                if (platform < 1) throw new InvalidDataException("Runtime package has an invalid Android API level.");
                if (!Version.TryParse(packageVersion, out var metadataVersion) || metadataVersion != releaseVersion)
                    throw new InvalidDataException("Runtime package version does not match the release tag.");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(versionDirectory)!);
            if (Directory.Exists(versionDirectory)) Directory.Delete(versionDirectory, recursive: true);
            Directory.Move(extractDirectory, versionDirectory);

            var pointerTemp = Path.Combine(_root, "current.json.tmp");
            Directory.CreateDirectory(_root);
            await File.WriteAllTextAsync(pointerTemp, JsonSerializer.Serialize(new
            {
                runtimeVersion = releaseVersion.ToString(),
                runtimeDirectory = versionDirectoryName,
                installedUtc = DateTimeOffset.UtcNow
            }), cancellationToken);
            var pointer = Path.Combine(_root, "current.json");
            File.Move(pointerTemp, pointer, overwrite: true);
            progress?.Report($"NKK Runtime {releaseVersion} installed. It will be used the next time you launch an Android app.");
            return Path.Combine(versionDirectory, "lunaria.exe");
        }
        finally
        {
            try { File.Delete(packagePath); } catch { }
            try { if (Directory.Exists(extractDirectory)) Directory.Delete(extractDirectory, recursive: true); } catch { }
        }
    }

    private static Version? ReadRuntimeVersion(string? executablePath)
    {
        if (string.IsNullOrWhiteSpace(executablePath)) return null;
        try
        {
            var metadata = Path.Combine(Path.GetDirectoryName(executablePath)!, "runtime-info.json");
            if (!File.Exists(metadata)) return null;
            using var json = JsonDocument.Parse(File.ReadAllText(metadata));
            var value = json.RootElement.GetProperty("runtimeVersion").GetString();
            return Version.TryParse(value, out var version) ? version : null;
        }
        catch { return null; }
    }
}
