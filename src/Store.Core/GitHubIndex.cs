using System.Buffers.Binary;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

using static Jirka.Store.StoreText;

namespace Jirka.Store;

/// <summary>Anonymous, read-only discovery. A project publishes its own jirka-store.json.</summary>
public static class GitHubIndex
{
    const string Owner = "Jirkas-prog";
    const int MediaLimit = 3 * 1024 * 1024;
    internal delegate Task<byte[]> Reader(string url, int limit, CancellationToken token);

    static async Task<byte[]> Get(string url, int limit, CancellationToken ct)
    {
        using var response = await CatalogIO.GetAsync(CatalogIO.Https(url), ct);
        if (response.Content.Headers.ContentLength > limit) throw new InvalidDataException(T("Soubor je příliš velký.", "The file is too large."));
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var buffer = new MemoryStream();
        await CatalogIO.CopyLimited(stream, buffer, limit, ct);
        return buffer.ToArray();
    }

    static bool IsOwnAsset(string url, string repo)
    {
        var uri = CatalogIO.Https(url);
        return uri.IsDefaultPort && uri.Host == "raw.githubusercontent.com" &&
            uri.AbsolutePath.StartsWith($"/{Owner}/{repo}/", StringComparison.OrdinalIgnoreCase) &&
            uri.Query == "" && uri.Fragment == "";
    }

    public static Catalog ReadManifest(string repo, byte[] bytes)
    {
        if (!Regex.IsMatch(repo, @"^[A-Za-z0-9._-]{1,100}$")) throw new InvalidDataException(T("Neplatný repozitář.", "Invalid repository."));
        var catalog = JsonSerializer.Deserialize<Catalog>(bytes, CatalogIO.Json) ?? throw new InvalidDataException(T("Prázdný manifest.", "Empty manifest."));
        CatalogIO.Validate(catalog);
        if (catalog.Apps.Count is < 1 or > 200) throw new InvalidDataException(T("Neplatný počet aplikací.", "Invalid app count."));
        var project = $"https://github.com/{Owner}/{repo}";
        var rows = new List<StoreApp>();
        foreach (var app in catalog.Apps)
        {
            if (string.IsNullOrWhiteSpace(app.Description) || app.Description.Length > 3000 ||
                app.IconUrl == null || app.ScreenshotUrl == null || app.Repository == null ||
                app.Url == null || app.InstallUrl == null || app.EntryPoint == null || app.Sha256 == null ||
                app.PackageName == null || app.SourceRepo == null)
                throw new InvalidDataException(T("Chybí metadata aplikace ", "Missing app metadata for ") + app.Id);
            if (app.SourceRepo != "" && app.SourceRepo != repo) throw new InvalidDataException(T("Neplatný původ položky.", "Invalid app origin."));
            if (app.Kind != "draft" && app.Id != "esphome-installer" &&
                !project.Equals(app.Repository.TrimEnd('/'),StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException(T("Nesprávný zdroj ", "Incorrect source for ") + app.Id);
            if (app.Id == "esphome-installer" && repo != "jirka-store")
                throw new InvalidDataException(T("Nepovolená externí aplikace.", "Unexpected external application."));
            if (app.Kind != "draft" && (app.IconUrl == "" || app.ScreenshotUrl == ""))
                throw new InvalidDataException(T("Chybí ikona nebo náhled ", "Missing icon or preview for ") + app.Id);
            foreach (string asset in new[] {app.IconUrl, app.ScreenshotUrl})
                if (asset != "" && !IsOwnAsset(asset,repo)) throw new InvalidDataException(T("Obrázek mimo repozitář.", "The image is outside the repository."));
            if (app.Kind=="ha-addon" &&
                (repo!="home-assistant-addons" || CatalogIO.Https(app.InstallUrl).Host!="my.home-assistant.io"))
                throw new InvalidDataException(T("Neplatný doplněk.", "Invalid add-on."));
            if (app.Kind=="link" && app.Category=="pc" && app.EntryPoint!="")
                CatalogIO.Validate(new Catalog { Apps=[app with {Kind="portable-exe"}] });
            if (app.Kind is "portable-zip" or "portable-exe" or "apk" || app.Url!="")
            {
                var release=CatalogIO.Https(app.Url);
                var prefix=$"/{Owner}/{repo}/releases/download/";
                bool releaseFile=release.Host=="github.com" &&
                    release.AbsolutePath.StartsWith(prefix,StringComparison.OrdinalIgnoreCase) &&
                    Regex.IsMatch(release.AbsolutePath[prefix.Length..], @"^[^/]+/[^/]+\z") &&
                    !Regex.IsMatch(release.AbsolutePath, @"(?i)%(2f|5c|00|25)");
                // Craft Hub distributes its versioned APKs from the same repository as its catalog.
                bool craftFile=app.Kind=="apk" && repo=="artcraft_android" && IsOwnAsset(app.Url,repo) &&
                    Regex.IsMatch(release.AbsolutePath, @"^/Jirkas-prog/artcraft_android/main/apk/[a-z0-9-]+-"
                        +app.VersionCode.ToString(System.Globalization.CultureInfo.InvariantCulture)+@"\.apk\z");
                if (!release.IsDefaultPort || release.Query!="" || release.Fragment!="" ||
                    release.AbsoluteUri!=app.Url || !(releaseFile || craftFile) ||
                    !Regex.IsMatch(app.Sha256, @"^[0-9a-fA-F]{64}\z"))
                    throw new InvalidDataException(T("Balíček musí mít ověřitelnou adresu vydání a SHA-256.", "A verifiable release URL and SHA-256 are required."));
            }
            rows.Add(app with {SourceRepo=repo});
        }
        return new Catalog {Apps=rows};
    }

    public static Task<Catalog> RefreshAsync(Catalog baseline, CancellationToken ct) => RefreshAsync(baseline,ct,Get);
    internal static async Task<Catalog> RefreshAsync(Catalog baseline, CancellationToken ct, Reader read)
    {
        CatalogIO.Validate(baseline);
        ct.ThrowIfCancellationRequested();
        var repos=new SortedDictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        for (int page=1; page<=20; page++)
        {
            string url=$"https://api.github.com/users/{Owner}/repos?type=owner&sort=full_name&per_page=100&page={page}";
            using var json=JsonDocument.Parse(await read(url, 4*1024*1024, ct));
            foreach (var row in json.RootElement.EnumerateArray())
            {
                if (row.GetProperty("private").GetBoolean() || row.GetProperty("archived").GetBoolean() ||
                    row.GetProperty("fork").GetBoolean() || row.GetProperty("owner").GetProperty("login").GetString()!=Owner)
                    continue;
                string name=row.GetProperty("name").GetString()!;
                if (name==Owner || !Regex.IsMatch(name,@"^[A-Za-z0-9._-]+$")) continue;
                string branch=row.GetProperty("default_branch").GetString()!;
                if (string.IsNullOrWhiteSpace(branch)) continue;
                repos[name]=string.Join("/",branch.Split('/').Select(Uri.EscapeDataString));
            }
            if(json.RootElement.GetArrayLength()<100)break;
            if(page==20)throw new InvalidDataException(T("Příliš mnoho repozitářů.", "Too many repositories."));
        }
        if(repos.Count==0) throw new InvalidDataException(T("Nedostupný seznam projektů.", "The project list is unavailable."));
        using var gate=new SemaphoreSlim(5);
        var tasks=repos.Select(async pair=>
        {
            await gate.WaitAsync(ct);
            try
            {
                using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeout.CancelAfter(TimeSpan.FromSeconds(9));
                string url=$"https://raw.githubusercontent.com/{Owner}/{pair.Key}/{pair.Value}/jirka-store.json";
                return ReadManifest(pair.Key,await read(url,512*1024,timeout.Token));
            }
            catch(HttpRequestException e) when (e.StatusCode==HttpStatusCode.NotFound) { return new Catalog(); }
            catch(Exception e) when(!ct.IsCancellationRequested && e is HttpRequestException or JsonException or IOException
                or InvalidDataException or OperationCanceledException or ArgumentException or OverflowException)
            { return null; } // A single unavailable or malformed project must not hide the rest.
            finally {gate.Release();}
        });
        var batches=await Task.WhenAll(tasks);
        ct.ThrowIfCancellationRequested();
        var merged=Merge(baseline,repos.Keys.Zip(batches));
        if(merged.Apps.Count==0) throw new InvalidDataException(T("Chybějí všechna data katalogu.", "No catalog data is available."));
        return merged;
    }

    // Only the original app ID can move from each former repository to its new address.
    // Once migrated, an entry cannot be claimed by a repository at the old address.
    static bool IsRenamedSource(StoreApp prior, string repo) => (prior.Id, prior.SourceRepo, repo) switch
    {
        ("esp-termostat", "esp-termostat", "esp-thermostat") => true,
        ("esp-termostat-solo", "esp-termostat-solo", "esp-thermostat-solo") => true,
        ("rozcestnik-android", "rozcestnik-android", "app-launcher-android") => true,
        ("cooltakt", "workflow-teploty", "workflow-thermal-control") => true,
        _ => false
    };

    internal static Catalog Merge(Catalog baseline, IEnumerable<(string Repo, Catalog? Data)> sources)
    {
        var previous=baseline.Apps.ToDictionary(a=>a.Id,StringComparer.OrdinalIgnoreCase);
        var current=new Dictionary<string,StoreApp>(StringComparer.OrdinalIgnoreCase);
        foreach (var (repo,data) in sources)
        {
            // Reserve existing IDs for their original publishers. Retain the last good
            // rows only on transient failures, never on a deliberate manifest removal.
            var apps=data?.Apps ?? baseline.Apps.Where(a=>a.SourceRepo==repo || IsRenamedSource(a,repo));
            foreach (var app in apps)
            {
                if(previous.TryGetValue(app.Id,out var prior))
                {
                    if(prior.SourceRepo!="" && prior.SourceRepo!=repo && !IsRenamedSource(prior,repo)) continue;
                    if(CatalogIO.IsNewer(prior.Version,app.Version) ||
                        prior.Kind=="apk" && prior.VersionCode>app.VersionCode)
                    { current.TryAdd(prior.Id,prior);continue; }
                }
                current.TryAdd(app.Id,app);
            }
        }
        var result=new Catalog { Apps=baseline.Apps.Where(a=>current.ContainsKey(a.Id)).Select(a=>current[a.Id])
            .Concat(current.Values.Where(a=>!previous.ContainsKey(a.Id)).OrderBy(a=>a.Name,StringComparer.Ordinal)).ToList() };
        CatalogIO.Validate(result);
        if(JsonSerializer.SerializeToUtf8Bytes(result,CatalogIO.Json).Length>2*1024*1024)
            throw new InvalidDataException(T("Index překračuje velikost katalogu.", "The index exceeds the catalog size limit."));
        return result;
    }

    public static string? MediaPath(StoreApp app, string profileRoot, bool icon)
    {
        // Always use the icon bundled with this build, even with an older online catalog.
        if (icon && app.IsHub) return null;
        var url=icon?app.IconUrl:app.ScreenshotUrl;
        if(string.IsNullOrWhiteSpace(url) || string.IsNullOrWhiteSpace(app.SourceRepo)) return null;
        var key=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(url+"\n"+app.Version)));
        return Path.Combine(profileRoot,"media",key+(icon?".png":".jpg"));
    }

    public static Task CacheMediaAsync(Catalog catalog,string profileRoot,CancellationToken ct) =>
        CacheMediaAsync(catalog,profileRoot,ct,Get);
    internal static async Task CacheMediaAsync(Catalog catalog,string profileRoot,CancellationToken ct,Reader read)
    {
        Directory.CreateDirectory(Path.Combine(profileRoot,"media"));
        using var gate=new SemaphoreSlim(6);
        async Task Cache(StoreApp app,bool icon)
        {
            string? path=MediaPath(app,profileRoot,icon);
            if(path==null||File.Exists(path))return;
            await gate.WaitAsync(ct);
            string temp=path+"."+Guid.NewGuid().ToString("N")+".part";
            try
            {
                string url=icon?app.IconUrl:app.ScreenshotUrl;
                if(!IsOwnAsset(url,app.SourceRepo))return;
                using var deadline=CancellationTokenSource.CreateLinkedTokenSource(ct);
                deadline.CancelAfter(TimeSpan.FromSeconds(7));
                var bytes=await read(url,MediaLimit,deadline.Token);
                if(!ValidImage(bytes,icon))return;
                await File.WriteAllBytesAsync(temp,bytes,ct);
                File.Move(temp,path,false);
            }
            catch(Exception e) when(!ct.IsCancellationRequested && e is HttpRequestException or IOException or
                InvalidDataException or OperationCanceledException or UnauthorizedAccessException) { }
            finally
            {
                gate.Release();
                try { File.Delete(temp); } catch (IOException) { }
            }
        }
        await Task.WhenAll(catalog.Apps.SelectMany(a=>new[]{Cache(a,true),Cache(a,false)}));
    }

    internal static bool ValidImage(ReadOnlySpan<byte> b,bool png)
    {
        static bool Size(long w,long h)=>w>0&&h>0&&w<=4096&&h<=4096&&w*h<=10000000;
        if(png) return b.Length>=33 && b[..8].SequenceEqual(new byte[]{137,80,78,71,13,10,26,10}) &&
            b[12..16].SequenceEqual("IHDR"u8) &&
            Size(BinaryPrimitives.ReadUInt32BigEndian(b[16..]),BinaryPrimitives.ReadUInt32BigEndian(b[20..]));
        if(b.Length<12||b[0]!=255||b[1]!=216)return false;
        int pos=2;
        while(pos+9<b.Length && b[pos]==255)
        {
            int m=b[pos+1],n=BinaryPrimitives.ReadUInt16BigEndian(b[(pos+2)..]);
            if(n<2||pos+2+n>b.Length)return false;
            if(m is 192 or 193 or 194) return n>=8 && Size(BinaryPrimitives.ReadUInt16BigEndian(b[(pos+7)..]),
                BinaryPrimitives.ReadUInt16BigEndian(b[(pos+5)..]));
            pos+=2+n;
        }
        return false;
    }
}
