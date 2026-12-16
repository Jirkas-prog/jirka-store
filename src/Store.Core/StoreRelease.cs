using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Jirka.Store;

/// <summary>Resolve the exact stable desktop binary using GitHub's release metadata, never a catalog-supplied download URL.</summary>
public static class StoreRelease
{
    const string Project = "Jirkas-prog/jirka-store";

    internal static string AssetName(string version, string platform, Architecture architecture)
    {
        CatalogIO.ParseVersion(version);
        if (!Regex.IsMatch(version, @"^[0-9]+\.[0-9]+\.[0-9]+(?:\.[0-9]+)?\z"))
            throw new InvalidDataException("Neplatná verze vydání.");
        string cpu = architecture switch
        {
            Architecture.Arm64 => "arm64", Architecture.X64 => "x64",
            _ => throw new PlatformNotSupportedException("Pro tento procesor není aktualizační balíček.")
        };
        return platform switch
        {
            "windows" when cpu=="x64" => "JirkaStore.exe",
            "linux" => $"JirkaStore-Linux-{cpu}-{version}.tar.gz",
            "macos" => $"JirkaStore-macOS-{cpu}-{version}.zip",
            _ => throw new PlatformNotSupportedException("Pro tento systém není aktualizační balíček.")
        };
    }

    public static Task<string> DownloadAsync(string version, string directory, Action<string>? progress, CancellationToken ct)
    {
        var platform = OperatingSystem.IsWindows() ? "windows" : OperatingSystem.IsMacOS() ? "macos" :
            OperatingSystem.IsLinux() ? "linux" : "";
        return DownloadAsync(version, directory, platform, RuntimeInformation.ProcessArchitecture, progress, ct, CatalogIO.GetAsync);
    }

    internal static async Task<string> DownloadAsync(string version, string directory, string platform, Architecture architecture,
        Action<string>? progress, CancellationToken ct, Func<Uri, CancellationToken, Task<HttpResponseMessage>> get)
    {
        ct.ThrowIfCancellationRequested();
        string file = AssetName(version,platform,architecture);
        string tag = "v"+version;
        string url = $"https://github.com/{Project}/releases/download/{tag}/{file}";
        progress?.Invoke($"Ověřuji vydání {tag} na GitHubu…");
        using var buffer = new MemoryStream();
        using (var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct))
        {
            deadline.CancelAfter(TimeSpan.FromSeconds(25));
            using var response = await get(new Uri($"https://api.github.com/repos/{Project}/releases/tags/{tag}"),deadline.Token);
            response.EnsureSuccessStatusCode();
            await using var stream = await response.Content.ReadAsStreamAsync(deadline.Token);
            await CatalogIO.CopyLimited(stream, buffer, 1024*1024, deadline.Token);
        }
        using var result = JsonDocument.Parse(buffer.ToArray());
        var release = result.RootElement;
        if (release.GetProperty("draft").GetBoolean() || release.GetProperty("prerelease").GetBoolean() ||
            release.GetProperty("tag_name").GetString() != tag ||
            release.GetProperty("html_url").GetString() != $"https://github.com/{Project}/releases/tag/{tag}")
            throw new InvalidDataException("GitHub nepotvrdil požadované stabilní vydání.");
        var assets = release.GetProperty("assets").EnumerateArray().Where(a => a.GetProperty("name").GetString()==file).ToList();
        if (assets.Count!=1) throw new InvalidDataException("Ve vydání chybí jednoznačný balíček pro tento systém.");
        var asset=assets[0];
        var hash=asset.TryGetProperty("digest",out var token) ? token.GetString() : null;
        var size=asset.GetProperty("size").GetInt64();
        if (asset.GetProperty("browser_download_url").GetString()!=url || asset.GetProperty("state").GetString()!="uploaded"
            || size is <=0 or >CatalogIO.MaxPackageBytes || hash==null || !Regex.IsMatch(hash,@"^sha256:[a-fA-F0-9]{64}\z"))
            throw new InvalidDataException("Balíček nemá platnou adresu, velikost nebo ověřitelný SHA-256.");
        string destination = CatalogIO.Inside(directory,file);
        await CatalogIO.DownloadAsync(new StoreApp{Url=url,Sha256=hash[7..]},CatalogIO.DesktopSource,destination,progress,ct,get);
        if (new FileInfo(destination).Length!=size)
        {
            File.Delete(destination);
            throw new InvalidDataException("Velikost balíčku se liší od údajů GitHubu.");
        }
        return destination;
    }
}
