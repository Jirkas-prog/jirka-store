using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using static Jirka.Store.StoreText;

namespace Jirka.Store;

// This publisher ships the desktop client and encoder as a managed resource.
// Read it as data. Never load the assembly, run its UI, or invoke install.ps1.
public static class ExpanderPackage
{
    const string Repo = "https://github.com/Jirkas-prog/immich-expander-clients";

    static bool Matches(StoreApp app, string source) =>
        source is CatalogIO.DesktopSource or "embedded" &&
        app is { Category: "pc", Id: "immich-windows", SourceRepo: "immich-expander-clients", Repository: Repo } &&
        Version.TryParse(app.Version, out var version) && version.Build >= 0 && version.ToString(3) == app.Version &&
        app.Sha256 is { Length: 64 } && app.Sha256.All(Uri.IsHexDigit) &&
        app.Url == $"{Repo}/releases/download/immich-expander-desktop-v{app.Version}/Immich-Expander-{app.Version}-Windows-x64-Setup.exe";

    public static StoreApp ForHub(StoreApp app, string source) =>
        app.Kind == "link" && Matches(app, source) && app.EntryPoint == Path.GetFileName(app.Url)
        ? app with
        {
            Kind = "portable-zip", EntryPoint = "VideoTunnel.exe",
            Description = "Převádějte videa z Immichu na procesoru nebo grafické kartě. Po instalaci otevřete aplikaci a spárujte počítač s doplňkem v Home Assistantu.",
            DescriptionEn = "Encode Immich videos on the CPU or GPU. Open the installed app and pair your PC with the Home Assistant add-on."
        } : app;

    internal static bool IsPayload(StoreApp app, string source) =>
        app is { Kind: "portable-zip", EntryPoint: "VideoTunnel.exe" } && Matches(app, source);

    static InvalidDataException Unsupported() => new(T("Neznámý formát balíčku Immich Expander. Instalace se nezměnila.",
        "Unsupported Immich Expander package. Your installation was not changed."));

    internal static async Task InstallAsync(string package, string staging, CancellationToken ct)
    {
        using var file = File.OpenRead(package);
        using var pe = new PEReader(file, PEStreamOptions.LeaveOpen);
        var resources = pe.PEHeaders.CorHeader?.ResourcesDirectory ?? throw Unsupported();
        if (!pe.PEHeaders.TryGetDirectoryOffset(resources, out int start)) throw Unsupported();
        var md = pe.GetMetadataReader();
        var payload = md.ManifestResources.Select(h => md.GetManifestResource(h))
            .Single(r => r.Implementation.IsNil && md.GetString(r.Name) == "Payload.zip");
        if (payload.Offset > resources.Size - 4) throw Unsupported();
        file.Position = start + payload.Offset;
        using var reader = new BinaryReader(file);
        int size = reader.ReadInt32();
        if (size <= 0 || size > resources.Size - payload.Offset - 4 || size > file.Length - file.Position) throw Unsupported();

        Directory.CreateDirectory(staging);
        using (var temp = new FileStream(Path.Combine(staging, ".payload.zip"), FileMode.CreateNew,
            FileAccess.ReadWrite, FileShare.None, 81920, FileOptions.DeleteOnClose))
        {
            var data = new byte[81920];
            while (size > 0)
            {
                int count = Math.Min(data.Length, size);
                await file.ReadExactlyAsync(data.AsMemory(0,count), ct);
                await temp.WriteAsync(data.AsMemory(0,count), ct);
                size -= count;
            }
            temp.Position = 0;
            await PortableInstaller.ExtractAsync(temp, staging, ct);
        }
        string At(string name) => Path.Combine(staging, name);
        var encoder = At("encoder-v7.zip");
        using (var stream = File.OpenRead(encoder))
            await PortableInstaller.ExtractAsync(stream, staging, ct);
        foreach (string name in new[] { "VideoTunnel.exe", "ffmpeg.exe", "ffprobe.exe", "ffmpeg-over-ip-server.exe", "LICENSE", "LICENSE.ffmpeg" })
            if (!File.Exists(At(name)) || new FileInfo(At(name)).Length == 0) throw Unsupported();
        File.Move(At("ffmpeg.exe"), At("ffmpeg-real.exe"));
        File.Copy(At("VideoTunnel.exe"), At("ffmpeg.exe"));
        File.Delete(encoder);
        File.Delete(At("install.ps1"));
    }
}
