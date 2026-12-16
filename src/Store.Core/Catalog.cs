using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Jirka.Store;

public sealed record StoreApp
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Category { get; init; } = "";
    public string Description { get; init; } = "";
    public string Version { get; init; } = "0.0.0";
    public string Kind { get; init; } = "draft";
    public string Url { get; init; } = "";
    public string Sha256 { get; init; } = "";
    public string EntryPoint { get; init; } = "";
    public string Repository { get; init; } = "";
    public string PackageName { get; init; } = "";
    public long VersionCode { get; init; }
    public string InstallUrl { get; init; } = "";
    public string IconUrl { get; init; } = "";
    public string ScreenshotUrl { get; init; } = "";
    public string SourceRepo { get; init; } = "";
}

public sealed record Catalog
{
    public int SchemaVersion { get; init; } = 1;
    public List<StoreApp> Apps { get; init; } = [];
}

public static class CatalogIO
{
    public const string DefaultSource = "https://raw.githubusercontent.com/Jirkas-prog/jirka-store/main/catalog/catalog.json";
    public const string DesktopSource = "https://raw.githubusercontent.com/Jirkas-prog/jirka-store/main/catalog/desktop.json";
    public static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };
    public static readonly string[] Categories = ["pc", "linux", "macos", "esp32", "homeassistant", "android", "web", "other"];
    public static readonly HttpClient Http = new(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromMinutes(15) };
    public const long MaxPackageBytes = 1024L * 1024 * 1024;
    const int MaxCatalogBytes = 2 * 1024 * 1024;
    static readonly TimeSpan PackageIdleTimeout = TimeSpan.FromSeconds(60);

    public static string CategoryName(string category) => category switch
    {
        "pc" => "PC · Windows", "linux" => "Linux", "macos" => "macOS",
        "esp32" => "ESP32", "homeassistant" => "Home Assistant OS",
        "android" => "Android", "web" => "Web", _ => "Ostatní"
    };

    public static bool IsNewer(string offered, string installed) => ParseVersion(offered) > ParseVersion(installed);
    public static Version ParseVersion(string value)
    {
        if (!Regex.IsMatch(value ?? "", @"^\d+\.\d+\.\d+(\.\d+)?$") || !Version.TryParse(value, out var v))
            throw new InvalidDataException("Verze musí mít formát 1.2.3 nebo 1.2.3.4.");
        return new Version(v.Major, v.Minor, v.Build, Math.Max(v.Revision, 0));
    }

    public static Uri Https(string value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme != "https" || uri.UserInfo.Length > 0)
            throw new InvalidDataException("Je vyžadována HTTPS adresa bez přihlašovacích údajů.");
        return uri;
    }

    public static void Validate(Catalog catalog)
    {
        if (catalog.SchemaVersion != 1 || catalog.Apps == null || catalog.Apps.Count > 5000)
            throw new InvalidDataException("Nepodporovaný nebo příliš velký katalog.");
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var app in catalog.Apps)
        {
            if (app == null || app.Id == null || !Regex.IsMatch(app.Id, "^[a-z][a-z0-9-]{0,63}$") || !ids.Add(app.Id))
                throw new InvalidDataException("Neplatné nebo duplicitní ID aplikace.");
            if (string.IsNullOrWhiteSpace(app.Name) || app.Name.Length > 120 || !Categories.Contains(app.Category) || app.Description == null)
                throw new InvalidDataException($"Neplatný název nebo kategorie: {app.Id}");
            ParseVersion(app.Version);
            if (!string.IsNullOrEmpty(app.Repository)) Https(app.Repository);
            switch (app.Kind)
            {
                case "portable-exe":
                case "portable-zip":
                    if (app.Category != "pc" || string.IsNullOrWhiteSpace(app.EntryPoint) ||
                        !app.EntryPoint.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ||
                        (app.Kind == "portable-exe" && app.EntryPoint.Contains('/')))
                        throw new InvalidDataException("PC balíček musí mít EXE vstupní bod.");
                    SafeRelative(app.EntryPoint);
                    goto case "apk";
                case "apk":
                    if (string.IsNullOrWhiteSpace(app.Url) || !Regex.IsMatch(app.Sha256 ?? "", "^[a-fA-F0-9]{64}$"))
                        throw new InvalidDataException($"Chybí balíček nebo SHA-256: {app.Id}");
                    if (Uri.TryCreate(app.Url, UriKind.Absolute, out _)) Https(app.Url); else SafeRelative(app.Url);
                    if (app.Kind == "apk" && (app.Category != "android" || app.VersionCode < 1 || !Regex.IsMatch(app.PackageName ?? "", @"^[A-Za-z][\w]*(\.[A-Za-z][\w]*)+$")))
                        throw new InvalidDataException("APK musí mít packageName a kladný versionCode.");
                    break;
                case "esp-web":
                    if (app.Category != "esp32") throw new InvalidDataException("ESP instalátor patří do ESP32.");
                    Https(app.InstallUrl); break;
                case "ha-addon":
                    if (app.Category != "homeassistant") throw new InvalidDataException("HA aplikace patří do Home Assistant OS.");
                    Https(app.Repository); break;
                case "link": Https(app.InstallUrl); break;
                case "draft": break;
                default: throw new InvalidDataException($"Neznámý typ balíčku: {app.Kind}");
            }
        }
    }

    public static string SafeRelative(string relative)
    {
        if (string.IsNullOrWhiteSpace(relative) || Path.IsPathRooted(relative) || relative.Contains('\\'))
            throw new InvalidDataException("Neplatná relativní cesta.");
        foreach (var part in relative.Split('/'))
        {
            if (part.Length == 0 || part is "." or ".." || part.EndsWith('.') || part.EndsWith(' ') ||
                part.Any(c => c < 32 || "<>:\"|?*".Contains(c)) || Regex.IsMatch(part, @"^(CON|PRN|AUX|NUL|COM[0-9]|LPT[0-9])(\.|$)", RegexOptions.IgnoreCase))
                throw new InvalidDataException("Nebezpečná cesta v balíčku.");
        }
        return relative;
    }

    public static string Inside(string root, string relative)
    {
        SafeRelative(relative);
        var full = Path.GetFullPath(Path.Combine(root, relative));
        if (!full.StartsWith(Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Cesta opouští instalační složku.");
        return full;
    }

    public static async Task<HttpResponseMessage> GetAsync(Uri uri, CancellationToken ct)
    {
        for (var hop = 0; hop < 6; hop++)
        {
            Https(uri.AbsoluteUri);
            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            request.Headers.UserAgent.ParseAdd("JirkaStore/2.1");
            var response = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            if ((int)response.StatusCode is >= 300 and < 400)
            {
                var location = response.Headers.Location;
                response.Dispose();
                if (location == null) throw new HttpRequestException("Přesměrování bez adresy.");
                uri = new Uri(uri, location); continue;
            }
            if (!response.IsSuccessStatusCode) { var code = response.StatusCode; response.Dispose(); throw new HttpRequestException($"Server vrátil HTTP {(int)code}.",null,code); }
            return response;
        }
        throw new HttpRequestException("Příliš mnoho přesměrování.");
    }

    static string LocalPath(string source) =>
        source.StartsWith("file:", StringComparison.OrdinalIgnoreCase) && Uri.TryCreate(source, UriKind.Absolute, out var file) && file.IsFile
            ? file.LocalPath : source;

    public static Task<Catalog> LoadAsync(string source, CancellationToken ct = default) =>
        LoadAsync(source, ct, GetAsync);

    internal static async Task<Catalog> LoadAsync(string source, CancellationToken ct,
        Func<Uri, CancellationToken, Task<HttpResponseMessage>> get)
    {
        ct.ThrowIfCancellationRequested();
        using var buffer = new MemoryStream();
        if (Uri.TryCreate(source, UriKind.Absolute, out var uri) && !uri.IsFile)
        {
            // ResponseHeadersRead stops HttpClient's timer before the body is read.
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
            deadline.CancelAfter(TimeSpan.FromSeconds(15));
            try
            {
                using var response = await get(Https(source), deadline.Token);
                await using var stream = await response.Content.ReadAsStreamAsync(deadline.Token);
                await CopyLimited(stream, buffer, MaxCatalogBytes, deadline.Token);
            }
            catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
            {
                // Clients fall back to their cache on network errors but not on user cancellation.
                throw new HttpRequestException("Časový limit pro načtení katalogu vypršel.", ex);
            }
        }
        else
        {
            await using var stream = File.OpenRead(LocalPath(source));
            if (stream.Length > MaxCatalogBytes) throw new InvalidDataException("Katalog je příliš velký.");
            await CopyLimited(stream, buffer, MaxCatalogBytes, ct);
        }
        ct.ThrowIfCancellationRequested();
        var catalog = JsonSerializer.Deserialize<Catalog>(buffer.GetBuffer().AsSpan(0, (int)buffer.Length), Json) ?? throw new InvalidDataException("Prázdný katalog.");
        Validate(catalog);
        ct.ThrowIfCancellationRequested();
        return catalog;
    }

    public static Task DownloadAsync(StoreApp app, string source, string destination, Action<string>? progress, CancellationToken ct) =>
        DownloadAsync(app, source, destination, progress, ct, GetAsync);

    internal static async Task DownloadAsync(StoreApp app, string source, string destination, Action<string>? progress, CancellationToken ct,
        Func<Uri, CancellationToken, Task<HttpResponseMessage>> get)
    {
        ct.ThrowIfCancellationRequested();
        string? local = null; Uri? remote = null;
        bool created = false;
        if (Uri.TryCreate(app.Url, UriKind.Absolute, out var absolute)) remote = Https(absolute.AbsoluteUri);
        else if (Uri.TryCreate(source, UriKind.Absolute, out var origin) && !origin.IsFile) remote = Https(new Uri(origin, app.Url).AbsoluteUri);
        else local = Inside(Path.GetDirectoryName(Path.GetFullPath(LocalPath(source)))!, app.Url);
        using var idle = remote == null ? null : CancellationTokenSource.CreateLinkedTokenSource(ct);
        idle?.CancelAfter(PackageIdleTimeout);
        var transfer = idle?.Token ?? ct;
        try
        {
            using var response = remote == null ? null : await get(remote, transfer);
            long total = response?.Content.Headers.ContentLength ?? (local == null ? 0 : new FileInfo(local).Length);
            if (total > MaxPackageBytes) throw new InvalidDataException("Balíček přesahuje limit 1 GiB.");
            await using (var input = response == null ? File.OpenRead(local!) : await response.Content.ReadAsStreamAsync(transfer))
            await using (var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                created = true;
                await CopyLimited(input, output, MaxPackageBytes, transfer, bytes =>
                {
                    idle?.CancelAfter(PackageIdleTimeout);
                    progress?.Invoke($"Stahuji {bytes / 1048576.0:F1} MB" + (total > 0 ? $" / {total / 1048576.0:F1} MB" : ""));
                });
            }
            idle?.CancelAfter(Timeout.InfiniteTimeSpan);
            transfer.ThrowIfCancellationRequested();
            progress?.Invoke("Ověřuji SHA-256…");
            await using var verify = File.OpenRead(destination);
            var actual = Convert.ToHexString(await SHA256.HashDataAsync(verify, ct));
            ct.ThrowIfCancellationRequested();
            if (!actual.Equals(app.Sha256, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("SHA-256 nesouhlasí. Balíček nebyl nainstalován.");
        }
        catch (Exception ex)
        {
            if (created) File.Delete(destination);
            if (ex is OperationCanceledException && !ct.IsCancellationRequested && remote != null)
                throw new HttpRequestException("Časový limit pro stažení balíčku vypršel.", ex);
            throw;
        }
    }

    internal static async Task<long> CopyLimited(Stream input, Stream output, long limit, CancellationToken ct, Action<long>? progress = null, byte[]? buffer = null)
    {
        buffer ??= new byte[81920];
        long total = 0; int count;
        while ((count = await input.ReadAsync(buffer, ct)) > 0)
        {
            ct.ThrowIfCancellationRequested();
            total += count;
            if (total > limit) throw new InvalidDataException("Soubor překročil povolenou velikost.");
            await output.WriteAsync(buffer.AsMemory(0, count), ct); progress?.Invoke(total);
        }
        ct.ThrowIfCancellationRequested();
        return total;
    }

    public static void WriteAtomic<T>(string path, T value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try { File.WriteAllText(temp, JsonSerializer.Serialize(value, Json)); File.Move(temp, path, true); }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
