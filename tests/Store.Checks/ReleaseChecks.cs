using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Jirka.Store;

internal static class ReleaseChecks
{
    const string Version = "2.1.0";
    const string Api = "https://api.github.com/repos/Jirkas-prog/jirka-store/releases/tags/v2.1.0";
    const string Releases = "https://github.com/Jirkas-prog/jirka-store/releases/";
    const string WindowsFile = "JirkaStore.exe";
    static readonly byte[] Package = "offline release fixture"u8.ToArray();
    static readonly string Digest = "sha256:" + Convert.ToHexString(SHA256.HashData(Package)).ToLowerInvariant();

    // Both endpoints are in memory. An unexpected request must fail the test, even in a rejection case.
    sealed class Fixture(string file = WindowsFile)
    {
        public JsonObject Release { get; } = new()
        {
            ["tag_name"] = "v2.1.0", ["draft"] = false, ["prerelease"] = false,
            ["html_url"] = Releases + "tag/v2.1.0",
            ["assets"] = new JsonArray(new JsonObject
            {
                ["name"] = file, ["browser_download_url"] = Releases + "download/v2.1.0/" + file,
                ["digest"] = Digest, ["size"] = Package.Length, ["state"] = "uploaded"
            })
        };
        public JsonObject Asset => Release["assets"]![0]!.AsObject();
        public Func<HttpResponseMessage>? Metadata;
        public Func<HttpResponseMessage>? Download;
        public int Requests { get; private set; }

        public Task<HttpResponseMessage> Get(Uri uri, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            return Task.FromResult(++Requests switch
            {
                1 when uri.AbsoluteUri == Api => Metadata?.Invoke() ?? new() { Content = new StringContent(Release.ToJsonString()) },
                2 when uri.AbsoluteUri == Releases + "download/v2.1.0/" + file =>
                    Download?.Invoke() ?? new() { Content = new ByteArrayContent(Package) },
                _ => throw new Exception("Unexpected release request: " + uri)
            });
        }
    }

    public static async Task Run(string root, Action<bool, string> check)
    {
        var dir = Directory.CreateDirectory(Path.Combine(root, "releases")).FullName;
        var destination = Path.Combine(dir, WindowsFile);
        var latest = new Fixture();
        Task<HttpResponseMessage> Latest(Uri uri,CancellationToken ct)
        {
            if (uri.AbsoluteUri != "https://api.github.com/repos/Jirkas-prog/jirka-store/releases/latest")
                throw new Exception("Unexpected discovery URL");
            return Task.FromResult(new HttpResponseMessage {Content=new StringContent(latest.Release.ToJsonString())});
        }
        var stable = await StoreRelease.ResolveAsync(null,"windows",Architecture.X64,default,Latest);
        check(stable.Version==Version && stable.Hash==Digest[7..] && stable.Size==Package.Length,"Discover a stable Hub version independently of the catalog");
        foreach (var key in new[]{"draft","prerelease"})
        {
            latest.Release[key]=true;
            try { await StoreRelease.ResolveAsync(null,"windows",Architecture.X64,default,Latest); throw new Exception("Unstable update"); }
            catch (InvalidDataException) { check(true,"Reject "+key+" during Hub discovery"); }
            latest.Release[key]=false;
        }
        latest.Asset["digest"]=null;
        try { await StoreRelease.ResolveAsync(null,"windows",Architecture.X64,default,Latest); throw new Exception("Unchecked update"); }
        catch (InvalidDataException) { check(true,"Reject unverifiable latest package"); }

        foreach (var (platform, cpu, file) in new[]
        {
            ("windows", Architecture.X64, WindowsFile),
            ("linux", Architecture.X64, "JirkaStore-Linux-x64-2.1.0.tar.gz"),
            ("linux", Architecture.Arm64, "JirkaStore-Linux-arm64-2.1.0.tar.gz"),
            ("macos", Architecture.X64, "JirkaStore-macOS-x64-2.1.0.zip"),
            ("macos", Architecture.Arm64, "JirkaStore-macOS-arm64-2.1.0.zip")
        })
        {
            var f = new Fixture(file);
            f.Release["assets"]!.AsArray().Insert(0, new JsonObject { ["name"] = "SHA256SUMS.txt" });
            var path = await StoreRelease.DownloadAsync(Version, dir, platform, cpu, null, default, f.Get);
            check(f.Requests == 2 && path == Path.Combine(dir, file) && File.ReadAllBytes(path).SequenceEqual(Package),
                $"release selects and verifies {platform} {cpu}");
            File.Delete(path);
        }

        async Task Reject<T>(Fixture f, int requests, string label, string version = Version,
            string platform = "windows", Architecture cpu = Architecture.X64, CancellationToken ct = default,
            Action<string>? progress = null, bool occupied = false) where T : Exception
        {
            try { await StoreRelease.DownloadAsync(version, dir, platform, cpu, progress, ct, f.Get); }
            catch (Exception ex) when (ex is T || (ex is InvalidDataException &&
                (typeof(T) == typeof(KeyNotFoundException) || typeof(T) == typeof(JsonException))))
            {
                bool intact = occupied ? File.ReadAllText(destination) == "original" : !Directory.EnumerateFileSystemEntries(dir).Any();
                check(f.Requests == requests && intact, "release rejects " + label);
                return;
            }
            throw new Exception("Unexpected release success: " + label);
        }

        foreach (var bad in new[] { "v2.1.0", "2.1", "2.1.0-beta", "../2.1.0", "2.1.0\n" })
            await Reject<InvalidDataException>(new(), 0, "invalid version " + bad.Trim(), version: bad);
        foreach (var (os, cpu) in new[] { ("windows", Architecture.Arm64), ("linux", Architecture.X86), ("unknown", Architecture.X64) })
            await Reject<PlatformNotSupportedException>(new(), 0, $"{os} {cpu}", platform: os, cpu: cpu);

        foreach (var (label, edit) in new (string, Action<Fixture>)[]
        {
            ("draft", f => f.Release["draft"] = true),
            ("prerelease", f => f.Release["prerelease"] = true),
            ("wrong tag", f => f.Release["tag_name"] = "v2.1.1"),
            ("foreign release", f => f.Release["html_url"] = "https://github.com/other/jirka-store/releases/tag/v2.1.0"),
            ("wrong package", f => f.Asset["name"] = "Other.exe"),
            ("duplicate packages", f => f.Release["assets"]!.AsArray().Add(f.Asset.DeepClone())),
            ("foreign host", f => f.Asset["browser_download_url"] = "https://example.invalid/JirkaStore.exe"),
            ("wrong download tag", f => f.Asset["browser_download_url"] = Releases + "download/v2.0.0/" + WindowsFile),
            ("incomplete upload", f => f.Asset["state"] = "starter"),
            ("missing digest", f => f.Asset.Remove("digest")),
            ("null digest", f => f.Asset["digest"] = null),
            ("wrong digest algorithm", f => f.Asset["digest"] = Digest.Replace("sha256:", "sha512:")),
            ("truncated digest", f => f.Asset["digest"] = Digest[..^1]),
            ("non-hex digest", f => f.Asset["digest"] = Digest[..^1] + "z"),
            ("zero size", f => f.Asset["size"] = 0),
            ("negative size", f => f.Asset["size"] = -1),
            ("oversized package", f => f.Asset["size"] = CatalogIO.MaxPackageBytes + 1)
        })
        {
            var f = new Fixture();
            edit(f);
            await Reject<InvalidDataException>(f, 1, label);
        }

        foreach (var key in new[] { "tag_name", "draft", "prerelease", "html_url", "assets", "name", "state", "browser_download_url", "size" })
        {
            var f = new Fixture();
            if (!f.Release.Remove(key)) f.Asset.Remove(key);
            await Reject<KeyNotFoundException>(f, 1, "missing " + key);
        }

        await Reject<JsonException>(new() { Metadata = () => new() { Content = new StringContent("{") } }, 1, "broken JSON");
        // The metadata must otherwise be valid. A missing field must not mask a broken size limit.
        var oversized = new Fixture();
        oversized.Release["body"] = new string('x', 1024 * 1024);
        await Reject<InvalidDataException>(oversized, 1, "oversized release metadata");
        await Reject<HttpRequestException>(new() { Metadata = () => new(HttpStatusCode.NotFound) }, 1, "missing release");
        await Reject<HttpRequestException>(new() { Metadata = () => throw new HttpRequestException() }, 1, "unreachable API");
        await Reject<HttpRequestException>(new() { Download = () => throw new HttpRequestException() }, 2, "interrupted download");
        await Reject<HttpRequestException>(new() { Download = () => throw new TaskCanceledException() }, 2, "download timeout");
        await Reject<InvalidDataException>(new() { Download = () => new() { Content = new ByteArrayContent(new byte[Package.Length]) } },
            2, "corrupt payload of the correct length");
        var wrongSize = new Fixture();
        wrongSize.Asset["size"] = Package.Length + 1;
        await Reject<InvalidDataException>(wrongSize, 2, "correct digest but incorrect byte count");

        await Reject<OperationCanceledException>(new(), 0, "pre-cancelled request", ct: new CancellationToken(true));
        using var cancel = new CancellationTokenSource();
        var transfer = new Fixture();
        await Reject<OperationCanceledException>(transfer, 2, "cancellation during transfer", ct: cancel.Token,
            progress: _ => { if (transfer.Requests == 2) cancel.Cancel(); });

        File.WriteAllText(destination, "original");
        await Reject<IOException>(new(), 2, "overwriting an existing download", occupied: true);
    }
}
