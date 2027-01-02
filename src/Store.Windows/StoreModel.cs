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
    // Preserve legacy layout preferences when upgrading an existing profile.
    public string Theme { get; set; } = "system";
    public int SortOrder { get; set; }
    public string Skin { get; set; } = "";
    public int Tone { get; set; }
    public bool Compact { get; set; }
    public bool Dark { get; set; }
    public bool Alphabetical { get; set; }
    public bool ShowDrafts { get; set; }
    public int Zoom { get; set; } = 100;
}

internal sealed record StoredCatalog(string Source, Catalog Catalog);
internal sealed record Entry(StoreApp App, string Installed, bool Broken, bool WindowsApp = false)
{
    public bool Portable => App.Kind is "portable-zip" or "portable-exe";
    public bool Update => (Portable || WindowsApp) && Installed != "" && CatalogIO.IsNewer(App.Version, Installed);
    public string PackageType => WindowsApp ? "managed" : Portable ? "portable" : Setup ? "installer"
        : App.Kind == "draft" ? "draft" : "link";
    public bool CanUninstall => (WindowsApp || Portable) && Installed != "";
    public bool Setup => !WindowsApp && App.Kind == "link" && App.EntryPoint.EndsWith("-Setup.exe", StringComparison.OrdinalIgnoreCase);
    public string Status => Broken ? T("Opravit", "Repair") : Update ? T("Aktualizovat", "Update") : Installed != "" ? T("Spustit", "Open") :
        Portable || WindowsApp ? T("Nainstalovat", "Install") : Setup ? T("Uložit instalátor", "Save installer") : App.Kind switch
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
    public string Type => App.Kind == "draft" ? T("Připravujeme", "Coming soon") : WindowsApp ? T("Aplikace Windows", "Windows app") : Setup ? T("Instalátor EXE", "EXE installer") : App.Kind switch
    {
        "portable-zip" => T("Přenosný ZIP", "Portable ZIP"), "portable-exe" => T("Přenosné EXE", "Portable EXE"),
        "apk" => T("Balíček APK", "APK package"), "ha-addon" => T("Doplněk", "Add-on"), "esp-web" => T("Webový instalátor", "Web installer"),
        "draft" => T("Ve vývoji", "In development"), _ => T("Web projektu", "Project website")
    };
}

internal sealed partial class Library
{
    // The target follows the published binary, including cross-builds and offline UI tests.
#if STORE_MACOS
    public const string Target = "macos";
#elif STORE_LINUX
    public const string Target = "linux";
#else
    public const string Target = "pc";
#endif
    public static readonly string StoreId = ClientCatalog.StoreId(Target);
    public readonly string Root;
    readonly bool testProfile;
    public readonly PortableInstaller Installer;
    public readonly string Bundle;
    public Options Settings { get; }
    public string LoadedSource { get; private set; } = "";
    public bool LiveOfficialRefresh { get; private set; }
    public bool UsedSavedEntries { get; private set; } = true;
    public string Source => File.Exists(Bundle) && Settings.Source == CatalogIO.DesktopSource ? Bundle : Settings.Source;
    public List<Entry> Entries { get; private set; } = [];
    public bool Custom => LoadedSource != CatalogIO.DesktopSource && LoadedSource != "embedded";
    public Entry? StoreUpdate
    {
        get
        {
            if (Custom) return null;
            var version = Assembly.GetExecutingAssembly().GetName().Version!.ToString(3);
            return Entries.Find(e=>e.App.Id==StoreId && e.App.SourceRepo=="jirka-store" && e.App.Kind=="link"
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
        testProfile = test;
        Root = root;
        Installer = new(Path.Combine(root, "apps"));
        Bundle = Path.Combine(test ? root : AppContext.BaseDirectory, "catalog", "catalog.json");
        Settings = Load<Options>(Preferences) ?? Load<Options>(Path.Combine(Root, "settings.json")) ?? new();
        if (string.IsNullOrWhiteSpace(Settings.Source) || Settings.Source == CatalogIO.DefaultSource)
            Settings.Source = CatalogIO.DesktopSource;
        Settings.Favorites ??= [];
        Settings.Zoom = Math.Clamp(Settings.Zoom, 85, 125);
        if (Settings.Theme is not ("light" or "dark")) Settings.Theme = "system";
        if (Settings.SortOrder is not (2 or 3)) Settings.SortOrder = 0;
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
        if (a.Category is "linux" or "macos" && a.Kind == "link" &&
            a.Url?.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) == true)
        {
            if (Uri.TryCreate(a.Url, UriKind.Absolute, out _)) CatalogIO.Https(a.Url);
            else CatalogIO.SafeRelative(a.Url);
        }
        if (a.Kind == "ha-addon" && !string.IsNullOrEmpty(a.InstallUrl))
        {
            var uri = CatalogIO.Https(a.InstallUrl);
            if (uri.Host != "my.home-assistant.io") throw new InvalidDataException(T("Neplatný odkaz My Home Assistant.", "Invalid My Home Assistant link."));
        }
        return a;
    }

    // The shared Unix model has no Windows package handler.
    partial void ReadWindowsState(StoreApp app, string source, bool test, ref Entry? entry);

    Entry ReadState(StoreApp a, string source)
    {
        a = ExpanderPackage.ForHub(a, source);
        Entry? windows = null;
        ReadWindowsState(a, source, testProfile, ref windows);
        if (windows != null) return windows;
        if (a.Kind is not ("portable-zip" or "portable-exe")) return new(a, "", false);
        try { return new(a, Installer.GetInstalled(a.Id)?.Version ?? "", false); }
        catch (Exception) { return new(a, "", true); }
    }

    static Catalog SelectCatalog(Catalog catalog, string source)
    {
        var scoped = catalog.ForClient(Target);
        if (source == CatalogIO.DesktopSource &&
            (scoped.Apps.Find(a => a.Id == StoreId) is not { } store ||
             CatalogIO.IsNewer("2.1.0", store.Version)))
            throw new InvalidDataException(T("Na serveru je ještě katalog předchozí verze.", "The server still has the previous catalog."));
        return scoped;
    }

    public List<Entry> Prepare(Catalog catalog, string source) => PrepareSelected(SelectCatalog(catalog,source), source);

    List<Entry> PrepareSelected(Catalog catalog, string source)
    {
        var apps = catalog.Apps.Select(ForDesktop).ToList();
        if (source == "embedded" && apps.Any(a => a.Url is { Length: > 0 } && !Uri.TryCreate(a.Url, UriKind.Absolute, out _)))
            throw new InvalidDataException(T("Přibalený katalog obsahuje místní balíček.", "The bundled catalog contains a local package."));
        return apps.Select(a => ReadState(a, source)).ToList();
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
        UsedSavedEntries=true;
        requested = requested.Trim();
        if (requested.Length == 0 || requested == CatalogIO.DefaultSource) requested = CatalogIO.DesktopSource;
        if (!Path.IsPathFullyQualified(requested)) requested = CatalogIO.Https(requested).AbsoluteUri;
        var source = requested == CatalogIO.DesktopSource && File.Exists(Bundle) ? Bundle : requested;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(55));
        bool indexed=false, freshStore=false, retained=false;
        var result = await Task.Run(async () =>
        {
            Catalog next;
            if (source != CatalogIO.DesktopSource) next=SelectCatalog(await CatalogIO.LoadAsync(source,timeout.Token),source);
            else
            {
                var previous = Load<StoredCatalog>(Cache);
                Catalog? seed = null;
                if (previous?.Source == source && previous.Catalog != null)
                {
                    try { seed = SelectCatalog(previous.Catalog, source); }
                    catch (InvalidDataException) { /* Start again with the public or bundled snapshot. */ }
                }
                try
                {
                    var snapshot = SelectCatalog(await CatalogIO.LoadAsync(source,timeout.Token),source);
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
                        seed=SelectCatalog(JsonSerializer.Deserialize<Catalog>(bundled,CatalogIO.Json)!,source);
                    }
                }
                try
                {
                    next=SelectCatalog(await GitHubIndex.RefreshAsync(seed, timeout.Token),source);
                    indexed=true;
                    var saved=new HashSet<StoreApp>(seed.Apps,ReferenceEqualityComparer.Instance);
                    retained=next.Apps.Any(saved.Contains);
                    freshStore=next.Apps.Any(a=>a.SourceRepo=="jirka-store" && a.Id==StoreId
                        && !saved.Contains(a));
                }
                catch (Exception ex) when (ex is IOException or HttpRequestException or JsonException or InvalidDataException)
                { next=seed; }
                using var media=CancellationTokenSource.CreateLinkedTokenSource(timeout.Token);
                media.CancelAfter(TimeSpan.FromSeconds(18));
                try { await GitHubIndex.CacheMediaAsync(next,Root,media.Token); }
                catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or OperationCanceledException) { }
            }
            var view = PrepareSelected(next, source);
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
        UsedSavedEntries=!indexed || retained;
        try { CatalogIO.WriteAtomic(Cache, new StoredCatalog(source, result.next)); }
        catch (Exception) { return T("Katalog načten. Nepodařilo se uložit kopii pro režim offline.", "Catalog loaded. Could not save a copy for offline use."); }
        var count=Entries.Count(e=>e.Update)+(StoreUpdate==null?0:1);
        var label=Custom ? T("Vlastní katalog", "Custom catalog") :
            !indexed ? T("Záložní katalog", "Backup catalog") :
            retained ? T("GitHub · část údajů z mezipaměti", "GitHub · some cached entries") : "GitHub";
        return (count>0?T($"Dostupné aktualizace: {count} · ", $"Updates available: {count} · "):"") + $"{label} · {DateTime.Now:HH:mm}";
    }

    public void Reread() => Entries = Entries.Select(e => ReadState(e.App, LoadedSource)).ToList();

    public static string SearchKey(string text)
    {
        var chars = text.Normalize(NormalizationForm.FormD).Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark);
        return new string(chars.ToArray()).ToUpperInvariant();
    }

    public bool Match(Entry e, string tab) => Match(e,tab,tab=="updates" ? StoreUpdate : null);
    bool Match(Entry e, string tab,Entry? clientUpdate) => tab switch
    {
        "all" => true, "favorites" => Settings.Favorites.Contains(e.App.Id),
        "installed" => e.Installed != "" || e.Broken, "updates" => e.Update || e==clientUpdate,
        "draft" => e.App.Kind == "draft",
        _ => e.App.Category == tab
    };

    public List<Entry> Filter(string tab, string query)
    {
        var words = SearchKey(query).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var clientUpdate=tab=="updates" ? StoreUpdate : null;
        var items = Entries.Where(e => Match(e, tab, clientUpdate) && (tab == "draft" || Settings.ShowDrafts || e.App.Kind != "draft"));
        if (words.Length > 0) items = items.Where(e =>
        {
            var haystack = SearchKey($"{e.App.DisplayName} {e.App.Name} {e.App.NameEn} {e.Platform} {e.App.Description} {e.App.DescriptionEn ?? e.App.DisplayDescription} {e.App.Id} {e.Type} {e.App.Version} {e.Installed} {Summary(e)}");
            return words.All(haystack.Contains);
        });
        if (Settings.Alphabetical) items = items.OrderBy(e => e.App.DisplayName,
            StringComparer.Create(CultureInfo.GetCultureInfo(StoreText.English ? "en-US" : "cs-CZ"), true));
        return items.ToList();
    }

    public string Brand(Entry entry, bool dark, string fallback)
    {
        if(Custom) return fallback;
        return entry.App.Id switch
        {
            "jirka-launcher" => dark?"C5A3FF":"733BB7",
            "desktop-guardian" => dark?"64D2FF":"006E98",
            "immich-windows" => dark?"FFA389":"A14120",
            "webdeck" or "freecad-fusion" or "photocraft" or "immich-linux" or "immich-macos" => dark?"80B7FF":"1358B4",
            "deskimo" => dark?"FFAACA":"A52C6D",
            "diskrest" => dark?"FFBA90":"A13B12",
            "laptop-power" or "oleaf-ha" or "workflow-media" or "workflow-timers-ha" => dark?"5DD6BB":"00725E",
            "orca-bridge" or "soundcraft" or "cooltakt" or "fastshare-play-ha" => dark?"52CBE2":"006981",
            "lightcraft" or "fakturocel-ha" or "knowledge-atlas-ha" => dark?"FFBD55":"945500",
            "pdfcraft" or "vectorcraft" or "video-tunnel-ha" => dark?"FF8F92":"B22546",
            "jirka-store-windows" or "jirka-store-android" or "jirka-store-macos" or "jirka-store-linux" => dark?"54E8C6":"006963",
            "mybrowser-ha" => dark?"C3A6FF":"6A3EB4",
            _ => fallback
        };
    }

    public string Summary(Entry e) => Custom ? e.App.DisplayDescription : e.App.Id switch
    {
        "desktop-guardian" => T("Rozložení ikon a pozadí monitorů","Desktop layouts and wallpapers"),
        "deskimo" => T("Čas a výkon počítače na displeji MIMO","PC stats and clock on your MIMO"),
        "diskrest" => T("Odpojení a připojení datových disků","Offline controls for data drives"),
        "laptop-power" => T("Živý graf spotřeby a výdrže baterie","Live power usage and battery life"),
        "jirka-launcher" => T("Spouštění aplikací ve dvojicích","Launch apps in pairs"),
        "webdeck" => T("Náhled webů a historie Git","Local site previews and Git history"),
        "orca-bridge" => T("Propojení OrcaSliceru s Bambu Studio","Connect OrcaSlicer to Bambu Studio"),
        "workflow-media" => T("Fronta stahování a přehrávání médií", "Media downloads and playback"),
        "cooltakt" => T("Teploty a výkon notebooku", "Laptop temperatures and performance"),
        "immich-linux" => T("Převod videí pomocí CPU nebo GPU", "CPU or GPU video conversion"),
        "immich-macos" => T("Převod videí pomocí CPU", "CPU video conversion"),
        "immich-windows" => T("Převod videí pomocí GPU", "GPU video conversion"),
        "freecad-fusion" => T("Pás karet a časová osa", "Ribbon and timeline"),
        "oleaf-ha" => T("LaTeX editor s náhledem PDF", "LaTeX editor with PDF preview"),
        "fastshare-play-ha" => T("Stahování a filmová knihovna", "Downloads and movie library"),
        "knowledge-atlas-ha" => T("Prostorová mapa poznámek a úkolů", "3D map of notes and tasks"),
        "fakturocel-ha" => T("Nabídky, faktury a export PDF", "Quotes, invoices and PDF export"),
        "video-tunnel-ha" => T("Server pro převod videí", "Video conversion server"),
        "mybrowser-ha" => T("Weby a offline stránky v HA", "Websites and offline pages in HA"),
        "workflow-timers-ha" => T("Chytré plánování podle slunce", "Scheduling based on sunrise and sunset"),
        "uceni-domacnosti-ha" => T("Vlastní hlasové povely pro osvětlení", "Custom voice commands for lighting"),
        "ai-prehled-ha" => T("Spotřeba a limity AI služeb", "AI service usage and limits"),
        "resource-limits-ha" => T("Paměť a limity jednotlivých doplňků", "Add-on memory usage and limits"),
        "reality-twins-ha" => T("Plánování příspěvků na Instagram", "Schedule Instagram posts"),
        "ntfs-auto-repair-ha" => T("Kontrola a oprava disků NTFS", "Check and repair NTFS drives"),
        "zephyr-lab-ha" => T("Zephyr a QEMU v prohlížeči", "Zephyr and QEMU in your browser"),
        "freecad-android" => T("Modelování na tabletu · alpha", "Tablet modeling · alpha"),
        "zephyr-termux" => T("Vývoj pro Zephyr bez rootu", "Develop for Zephyr without root"),
        "jirka-store-android" => T("Katalog aplikací v telefonu", "Mobile app catalog"),
        "esphome-installer" => T("Nahrání firmwaru přes USB", "Flash firmware over USB"),
        "jirka-store-windows" => T("Knihovna aplikací pro počítač", "Desktop app library"),
        "jirka-store-linux" => T("Katalog pro Linux x64 a ARM64", "Catalog for Linux x64 and ARM64"),
        "jirka-store-macos" => T("Katalog pro Mac · Apple a Intel", "Catalog for Mac · Apple and Intel"),
        "wifi-scope" => T("Diagnostika bezdrátových sítí", "Wireless network diagnostics"),
        "esp32-s3-ukoly" => T("Přehled úkolů na ESP32-S3", "Task list on ESP32-S3"),
        "esp-termostat" => T("Regulace teploty", "Temperature control"),
        "vanocni-svetylka" => T("Světelná výzdoba s ESP32", "Decorative lighting with ESP32"),
        _ => e.App.DisplayDescription
    };

    public static string RepositoryAction(StoreApp a) =>
        "https://my.home-assistant.io/redirect/supervisor_add_addon_repository/?repository_url=" + Uri.EscapeDataString(a.Repository);
}
