using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.Json;

using static Jirka.Store.StoreText;

namespace Jirka.Store.Desktop;

internal sealed record Options
{
    public string Source { get; set; } = CatalogIO.DesktopSource;
    public HashSet<string> Favorites { get; set; } = [];
    public string Language { get; set; } = "";
    // Older preferences have no skin. Ask once without resetting the existing profile.
    public string Skin { get; set; } = "";
    public int Tone { get; set; }
    public bool Compact { get; set; }
    public bool Dark { get; set; }
    public bool Alphabetical { get; set; }
    public bool ShowDrafts { get; set; }
    public int Zoom { get; set; } = 100;
}

internal sealed record StoredCatalog(string Source, Catalog Catalog);
internal sealed record Entry(StoreApp App, string Installed, bool Broken)
{
    public bool Portable => App.Kind is "portable-zip" or "portable-exe";
    public bool Update => Portable && Installed != "" && CatalogIO.IsNewer(App.Version, Installed);
    public bool Setup => App.Kind == "link" && App.EntryPoint.EndsWith("-Setup.exe", StringComparison.OrdinalIgnoreCase);
    public string Status => Broken ? T("Opravit", "Repair") : Update ? T("Aktualizovat", "Update") : Installed != "" ? T("Spustit", "Open") :
        Portable ? T("Nainstalovat", "Install") : Setup ? T("Uložit instalátor", "Save installer") : App.Kind switch
        {
            "apk" => T("Stáhnout APK", "Download APK"), "esp-web" => T("Otevřít instalátor", "Open installer"), "draft" => T("Připravujeme", "Coming soon"),
            "ha-addon" => T("Otevřít v HA", "Open in HA"), _ when App.Id == "freecad-fusion" => T("Otevřít návod", "Open guide"),
        _ when App.Id is "jirka-store-windows" or "jirka-store-linux" or "jirka-store-macos" => T("Zobrazit vydání", "View release"), _ => T("Otevřít web", "Open website")
        };
    public string Version => App.Version == "0.0.0" ? "" : "v" + App.Version;
    public string Platform => App.Category switch
    {
        "pc" => "Windows", "homeassistant" => "Home Assistant",
        _ => CatalogIO.CategoryName(App.Category)
    };
    public string Type => Setup ? T("Instalátor EXE", "EXE installer") : App.Kind switch
    {
        "portable-zip" => T("Přenosný ZIP", "Portable ZIP"), "portable-exe" => T("Přenosné EXE", "Portable EXE"),
        "apk" => T("Balíček APK", "APK package"), "ha-addon" => T("Doplněk", "Add-on"), "esp-web" => T("Webový instalátor", "Web installer"),
        "draft" => T("Ve vývoji", "In development"), _ => T("Web projektu", "Project website")
    };
}

internal sealed class Library
{
    public readonly string Root;
    public readonly PortableInstaller Installer;
    public readonly string Bundle;
    public Options Settings { get; }
    public string LoadedSource { get; private set; } = "";
    public bool LiveOfficialRefresh { get; private set; }
    public string Source => File.Exists(Bundle) && Settings.Source == CatalogIO.DesktopSource ? Bundle : Settings.Source;
    public List<Entry> Entries { get; private set; } = [];
    public bool Custom => LoadedSource != CatalogIO.DesktopSource && LoadedSource != "embedded";
    public Entry? StoreUpdate
    {
        get
        {
            if (Custom) return null;
            string id = OperatingSystem.IsMacOS() ? "jirka-store-macos" :
                OperatingSystem.IsLinux() ? "jirka-store-linux" : "jirka-store-windows";
            var version = Assembly.GetExecutingAssembly().GetName().Version!.ToString(3);
            return Entries.Find(e=>e.App.Id==id && e.App.SourceRepo=="jirka-store" && e.App.Kind=="link"
                && e.App.Repository=="https://github.com/Jirkas-prog/jirka-store" && CatalogIO.IsNewer(e.App.Version, version));
        }
    }

    public string? MediaPath(string resource)
    {
        if (Custom || !resource.StartsWith("icon/") && !resource.StartsWith("screen/")) return null;
        var id = Path.GetFileNameWithoutExtension(resource);
        if (Entries.Find(e=>e.App.Id==id) is not { } entry) return null;
        var file = GitHubIndex.MediaPath(entry.App, Root, resource.StartsWith("icon/"));
        return File.Exists(file) ? file : null;
    }
    public static Stream Resource(string name) => Assembly.GetExecutingAssembly().GetManifestResourceStream(name)
        ?? throw new InvalidDataException(T("Chybí prostředek ", "Missing resource ") + name);
    string Preferences => Path.Combine(Root, "desktop.json");
    string Cache => Path.Combine(Root, "catalog-cache.json");

    public Library(string root, bool test = false)
    {
        Root = root;
        Installer = new(Path.Combine(root, "apps"));
        Bundle = Path.Combine(test ? root : AppContext.BaseDirectory, "catalog", "catalog.json");
        Settings = Load<Options>(Preferences) ?? Load<Options>(Path.Combine(Root, "settings.json")) ?? new();
        if (string.IsNullOrWhiteSpace(Settings.Source) || Settings.Source == CatalogIO.DefaultSource)
            Settings.Source = CatalogIO.DesktopSource;
        Settings.Favorites ??= [];
        Settings.Zoom = Math.Clamp(Settings.Zoom, 85, 125);
        Settings.Tone = Math.Clamp(Settings.Tone, 0, 2);
        if (Settings.Skin is not ("dock" or "desk")) Settings.Skin = "";
        if (Settings.Language is not ("cs" or "en")) Settings.Language = "";
        StoreText.Language = Settings.Language == "en" ? "en" : "cs";
    }

    public void SetLanguage(string language)
    {
        if (language is not ("cs" or "en")) throw new ArgumentOutOfRangeException(nameof(language));
        string previous = Settings.Language;
        Settings.Language = language;
        try { Save(); }
        catch { Settings.Language = previous; throw; }
        StoreText.Language = language;
    }
    static T? Load<T>(string file) where T : class
    {
        try
        {
            if (File.Exists(file) && new FileInfo(file).Length <= 5_000_000)
                return JsonSerializer.Deserialize<T>(File.ReadAllText(file), CatalogIO.Json);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { }
        return null;
    }
    public void Save() => CatalogIO.WriteAtomic(Preferences, Settings);

    public static StoreApp ForDesktop(StoreApp a)
    {
        if (a.Kind == "link" && a.Category == "pc" && !string.IsNullOrEmpty(a.EntryPoint))
        {
            var executable = a with { Kind = "portable-exe" };
            CatalogIO.Validate(new Catalog { Apps = [executable] });
            if (!a.EntryPoint.EndsWith("-Setup.exe", StringComparison.OrdinalIgnoreCase)) return executable;
        }
        if (a.Kind == "ha-addon" && !string.IsNullOrEmpty(a.InstallUrl))
        {
            var uri = CatalogIO.Https(a.InstallUrl);
            if (uri.Host != "my.home-assistant.io") throw new InvalidDataException(T("Neplatný odkaz My Home Assistant.", "Invalid My Home Assistant link."));
        }
        return a;
    }

    public Entry ReadState(StoreApp a)
    {
        if (a.Kind is not ("portable-zip" or "portable-exe")) return new(a, "", false);
        try { return new(a, Installer.GetInstalled(a.Id)?.Version ?? "", false); }
        catch (Exception) { return new(a, "", true); }
    }

    public List<Entry> Prepare(Catalog catalog, string source)
    {
        CatalogIO.Validate(catalog);
        if (source == CatalogIO.DesktopSource &&
            (catalog.Apps.Find(a => a.Id == "jirka-store-windows") is not { } store ||
             CatalogIO.IsNewer("2.1.0", store.Version)))
            throw new InvalidDataException(T("Na serveru je ještě katalog předchozí verze.", "The server still has the previous catalog."));
        var apps = catalog.Apps.Select(ForDesktop).ToList();
        if (source == "embedded" && apps.Any(a => a.Url is { Length: > 0 } && !Uri.TryCreate(a.Url, UriKind.Absolute, out _)))
            throw new InvalidDataException(T("Přibalený katalog obsahuje místní balíček.", "The bundled catalog contains a local package."));
        return apps.Select(ReadState).ToList();
    }

    public void StartOffline()
    {
        var cached = Load<StoredCatalog>(Cache);
        if (cached != null && cached.Source == Source)
        {
            try
            {
                Entries = Prepare(cached.Catalog, cached.Source);
                LoadedSource = cached.Source;
                return;
            }
            catch (Exception) { /* A partial or incompatible cache must not prevent startup. */ }
        }
        using var stream = Resource("catalog.json");
        var catalog = JsonSerializer.Deserialize<Catalog>(stream, CatalogIO.Json)!;
        Entries = Prepare(catalog, "embedded");
        LoadedSource = "embedded";
    }

    public async Task<string> RefreshAsync(string requested, CancellationToken ct, bool change = false)
    {
        LiveOfficialRefresh=false;
        requested = requested.Trim();
        if (requested.Length == 0 || requested == CatalogIO.DefaultSource) requested = CatalogIO.DesktopSource;
        if (!Path.IsPathFullyQualified(requested)) requested = CatalogIO.Https(requested).AbsoluteUri;
        var source = requested == CatalogIO.DesktopSource && File.Exists(Bundle) ? Bundle : requested;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(55));
        bool indexed=false, freshStore=false;
        var result = await Task.Run(async () =>
        {
            Catalog next;
            if (source != CatalogIO.DesktopSource) next=await CatalogIO.LoadAsync(source,timeout.Token);
            else
            {
                var previous = Load<StoredCatalog>(Cache);
                var seed = previous?.Source==source ? previous.Catalog : null;
                try
                {
                    var snapshot = await CatalogIO.LoadAsync(source,timeout.Token);
                    Prepare(snapshot,source);
                    if (seed==null) seed=snapshot;
                    else
                    {
                        // Keep newly discovered rows when the public API is temporarily unavailable.
                        var ids = seed.Apps.Select(a=>a.Id).ToHashSet();
                        seed.Apps.AddRange(snapshot.Apps.Where(a=>!ids.Contains(a.Id)));
                    }
                }
                catch (Exception ex) when (ex is IOException or HttpRequestException or JsonException or InvalidDataException)
                {
                    if(seed==null)
                    {
                        using var bundled=Resource("catalog.json");
                        seed=JsonSerializer.Deserialize<Catalog>(bundled,CatalogIO.Json)!;
                    }
                }
                try
                {
                    next=await GitHubIndex.RefreshAsync(seed, timeout.Token);
                    Prepare(next,source);
                    indexed=true;
                    freshStore=next.Apps.Any(a=>a.SourceRepo=="jirka-store" && a.Id=="jirka-store-windows"
                        && !seed.Apps.Any(cached=>ReferenceEquals(cached,a)));
                }
                catch (Exception ex) when (ex is IOException or HttpRequestException or JsonException or InvalidDataException)
                { next=seed; }
                using var media=CancellationTokenSource.CreateLinkedTokenSource(timeout.Token);
                media.CancelAfter(TimeSpan.FromSeconds(18));
                try { await GitHubIndex.CacheMediaAsync(next,Root,media.Token); }
                catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or OperationCanceledException) { }
            }
            var view = Prepare(next, source);
            timeout.Token.ThrowIfCancellationRequested();
            return (next, view);
        }, timeout.Token);
        ct.ThrowIfCancellationRequested();
        if (change)
        {
            string previous = Settings.Source;
            Settings.Source = requested;
            try { Save(); } catch { Settings.Source = previous; throw; }
        }
        Entries = result.view;
        LoadedSource = source;
        LiveOfficialRefresh = indexed && freshStore && !Custom;
        try { CatalogIO.WriteAtomic(Cache, new StoredCatalog(source, result.next)); }
        catch (Exception) { return T("Katalog načten. Nepodařilo se uložit kopii pro režim offline.", "Catalog loaded. Could not save a copy for offline use."); }
        var count=Entries.Count(e=>e.Update)+(StoreUpdate==null?0:1);
        var label=Custom ? T("Vlastní katalog", "Custom catalog") : indexed ? "GitHub" : T("Záložní katalog", "Backup catalog");
        return (count>0?T($"Dostupné aktualizace: {count} · ", $"Updates available: {count} · "):"") + $"{label} · {DateTime.Now:HH:mm}";
    }

    public void Reread() => Entries = Entries.Select(e => ReadState(e.App)).ToList();

    public static string SearchKey(string text)
    {
        var chars = text.Normalize(NormalizationForm.FormD).Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark);
        return new string(chars.ToArray()).ToUpperInvariant();
    }

    public bool Match(Entry e, string tab) => tab switch
    {
        "all" => true, "favorites" => Settings.Favorites.Contains(e.App.Id),
        "installed" => e.Installed != "" || e.Broken, "updates" => e.Update || e==StoreUpdate,
        "draft" => e.App.Kind == "draft",
        _ => e.App.Category == tab
    };

    public List<Entry> Filter(string tab, string query)
    {
        var words = SearchKey(query).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var items = Entries.Where(e => Match(e, tab) && (tab == "draft" || Settings.ShowDrafts || e.App.Kind != "draft"));
        if (words.Length > 0) items = items.Where(e =>
        {
            var haystack = SearchKey($"{e.App.DisplayName} {e.App.Name} {e.Platform} {e.App.DisplayDescription} {e.App.Id} {e.Type}");
            return words.All(haystack.Contains);
        });
        if (Settings.Alphabetical) items = items.OrderBy(e => e.App.DisplayName,
            StringComparer.Create(CultureInfo.GetCultureInfo(StoreText.English ? "en-US" : "cs-CZ"), true));
        return items.ToList();
    }

    public static string RepositoryAction(StoreApp a) =>
        "https://my.home-assistant.io/redirect/supervisor_add_addon_repository/?repository_url=" + Uri.EscapeDataString(a.Repository);
}
