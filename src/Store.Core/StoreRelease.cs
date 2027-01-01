using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.RegularExpressions;

using static Jirka.Store.StoreText;

namespace Jirka.Store;

/// <summary>Resolve the exact stable desktop binary using GitHub's release metadata, never a catalog-supplied download URL.</summary>
public static class StoreRelease
{
    const string Project = "Jirkas-prog/jirka-store";

    internal static string AssetName(string version, string platform, Architecture architecture)
    {
        CatalogIO.ParseVersion(version);
        if (!Regex.IsMatch(version, @"^[0-9]+\.[0-9]+\.[0-9]+(?:\.[0-9]+)?\z"))
            throw new InvalidDataException(T("Neplatná verze vydání.", "Invalid release version."));
        string cpu = architecture switch
        {
            Architecture.Arm64 => "arm64", Architecture.X64 => "x64",
            _ => throw new PlatformNotSupportedException(T("Pro tento procesor není aktualizační balíček.", "No update package is available for this processor."))
        };
        return platform switch
        {
            "windows" when cpu=="x64" => "JirkaStore.exe",
            "linux" => $"JirkaStore-Linux-{cpu}-{version}.tar.gz",
            "macos" => $"JirkaStore-macOS-{cpu}-{version}.zip",
            _ => throw new PlatformNotSupportedException(T("Pro tento systém není aktualizační balíček.", "No update package is available for this operating system."))
        };
    }

    public static Task<string> DownloadAsync(string version, string directory, Action<string>? progress, CancellationToken ct,
        Action<long,long>? bytesReceived = null)
    {
        var platform = OperatingSystem.IsWindows() ? "windows" : OperatingSystem.IsMacOS() ? "macos" :
            OperatingSystem.IsLinux() ? "linux" : "";
        return DownloadAsync(version, directory, platform, RuntimeInformation.ProcessArchitecture, progress, ct, CatalogIO.GetAsync, bytesReceived);
    }

    internal static async Task<string> DownloadAsync(string version, string directory, string platform, Architecture architecture,
        Action<string>? progress, CancellationToken ct, Func<Uri, CancellationToken, Task<HttpResponseMessage>> get,
        Action<long,long>? bytesReceived = null)
    {
        ct.ThrowIfCancellationRequested();
        string file = AssetName(version,platform,architecture);
        string tag = "v"+version;
        string url = $"https://github.com/{Project}/releases/download/{tag}/{file}";
        progress?.Invoke(T($"Ověřuji vydání {tag} na GitHubu…", $"Verifying release {tag} on GitHub…"));
        var release = await ResolveAsync(version, platform, architecture, ct, get);
        string destination = CatalogIO.Inside(directory,file);
        await CatalogIO.DownloadAsync(new StoreApp{Url=url,Sha256=release.Hash},CatalogIO.DesktopSource,destination,progress,ct,get,bytesReceived);
        if (new FileInfo(destination).Length!=release.Size)
        {
            File.Delete(destination);
            throw new InvalidDataException(T("Velikost balíčku se liší od údajů GitHubu.", "The package size differs from the size reported by GitHub."));
        }
        return destination;
    }

    public static async Task<string> LatestWindowsAsync(CancellationToken ct) =>
        (await ResolveAsync(null, "windows", RuntimeInformation.ProcessArchitecture, ct, CatalogIO.GetAsync)).Version;

    internal static async Task<(string Version, string Hash, long Size)> ResolveAsync(string? version, string platform, Architecture architecture,
        CancellationToken ct, Func<Uri, CancellationToken, Task<HttpResponseMessage>> get)
    {
        if (version != null) AssetName(version,platform,architecture);
        string endpoint=version==null ? "latest" : "tags/v"+version;
        using var buffer = new MemoryStream();
        using (var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct))
        {
            deadline.CancelAfter(TimeSpan.FromSeconds(25));
            using var response = await get(new Uri($"https://api.github.com/repos/{Project}/releases/{endpoint}"),deadline.Token);
            response.EnsureSuccessStatusCode();
            await using var stream = await response.Content.ReadAsStreamAsync(deadline.Token);
            await CatalogIO.CopyLimited(stream, buffer, 1024*1024, deadline.Token);
        }
        using var result = JsonDocument.Parse(buffer.ToArray());
        var release = result.RootElement;
        string? published=release.GetProperty("tag_name").GetString();
        if (published is not { Length: > 1 } || published[0]!='v')
            throw new InvalidDataException(T("Neplatná značka vydání.", "Invalid release tag."));
        version ??= published[1..];
        string file=AssetName(version,platform,architecture);
        string tag="v"+version;
        string url=$"https://github.com/{Project}/releases/download/{tag}/{file}";
        if (release.GetProperty("draft").GetBoolean() || release.GetProperty("prerelease").GetBoolean() ||
            release.GetProperty("tag_name").GetString() != tag ||
            release.GetProperty("html_url").GetString() != $"https://github.com/{Project}/releases/tag/{tag}")
            throw new InvalidDataException(T("GitHub nepotvrdil požadované stabilní vydání.", "GitHub could not confirm the requested stable release."));
        var assets = release.GetProperty("assets").EnumerateArray().Where(a => a.GetProperty("name").GetString()==file).ToList();
        if (assets.Count!=1) throw new InvalidDataException(T("Ve vydání chybí jednoznačný balíček pro tento systém.", "The release must include exactly one package for this system."));
        var asset=assets[0];
        var hash=asset.TryGetProperty("digest",out var token) ? token.GetString() : null;
        var size=asset.GetProperty("size").GetInt64();
        if (asset.GetProperty("browser_download_url").GetString()!=url || asset.GetProperty("state").GetString()!="uploaded"
            || size is <=0 or >CatalogIO.MaxPackageBytes || hash==null || !Regex.IsMatch(hash,@"^sha256:[a-fA-F0-9]{64}\z"))
            throw new InvalidDataException(T("Balíček nemá platnou adresu, velikost nebo ověřitelný SHA-256.", "The package URL, size or SHA-256 is invalid."));
        return (version, hash[7..], size);
    }
}
