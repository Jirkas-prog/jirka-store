using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Graphics;
using Android.Graphics.Drawables;
using System.Security.Cryptography;
using Android.OS;
using Android.Views;
using Android.Widget;
using Jirka.Store;
using Uri = Android.Net.Uri;
using Path = System.IO.Path;
using OperationCanceledException = System.OperationCanceledException;

namespace Jirka.Store.AndroidApp;

[Activity(Label = "Jirka Store", MainLauncher = true, Exported = true, ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.UiMode)]
public sealed partial class MainActivity : Activity
{
    static readonly Color Ink = Color.Rgb(28, 43, 57), Green = Color.Rgb(22, 110, 98);
    LinearLayout cards = null!;
    EditText source = null!, search = null!;
    TextView status = null!;
    Spinner filter = null!;
    Button reload = null!, cancel = null!, updates = null!, resetSource = null!;
    ScrollView scroll = null!;
    LinearLayout sourcePanel = null!;
    int restoreScroll;
    Catalog catalog = new();
    string loadedSource = "";
    CancellationTokenSource? operation;
    bool busy, destroyed, foreground;
    long nextCheck;
    string profileRoot = "";
    string? pendingProgress;
    Handler timer = null!;
    Action tick = null!;

    protected override void OnCreate(Bundle? state)
    {
        base.OnCreate(state);
        Window!.SetStatusBarColor(Green);
        Window.SetSoftInputMode(SoftInput.AdjustResize);
        profileRoot = FilesDir!.AbsolutePath;
        var page = new LinearLayout(this) { Orientation = Orientation.Vertical };
        page.SetPadding(Dp(16), Dp(20), Dp(16), Dp(20)); page.SetBackgroundColor(Color.Rgb(245, 248, 250));
        var heading = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        heading.SetGravity(GravityFlags.CenterVertical);
        var mark = new ImageView(this);
        mark.SetImageResource(Resource.Drawable.store_icon);
        heading.AddView(mark, new LinearLayout.LayoutParams(Dp(46), Dp(46)) { RightMargin = Dp(12) });
        heading.AddView(Text("Jirka Store", 28, true));
        page.AddView(heading);
        updates = Button("", () =>
        {
            search.Text = "";
            filter.SetSelection(2);
            Render();
            return Task.CompletedTask;
        });
        updates.Visibility = ViewStates.Gone;
        updates.AccessibilityLiveRegion = AccessibilityLiveRegion.Polite;
        updates.SetBackgroundColor(Green);
        updates.SetTextColor(Color.White);
        page.AddView(updates, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
            { TopMargin = Dp(12), BottomMargin = Dp(8) });
        sourcePanel = new LinearLayout(this) { Orientation = Orientation.Vertical, Visibility = state?.GetBoolean("sourceExpanded") == true ? ViewStates.Visible : ViewStates.Gone };
        var sourceToggle = Button("Zdroj katalogu", () => { sourcePanel.Visibility = sourcePanel.Visibility == ViewStates.Visible ? ViewStates.Gone : ViewStates.Visible; return Task.CompletedTask; });
        sourcePanel.AddView(Text("HTTPS adresa katalogu", 14));
        source = new EditText(this) { TextSize = 14, Hint = "https://…/catalog.json", ContentDescription = "Adresa katalogu" };
        source.SetSingleLine(true);
        var savedSource = state?.GetString("source") ?? GetPreferences(FileCreationMode.Private)!.GetString("catalog", CatalogIO.DesktopSource);
        source.Text = savedSource == CatalogIO.DefaultSource ? CatalogIO.DesktopSource : savedSource;
        sourcePanel.AddView(source);
        resetSource = Button("Výchozí katalog", async () => { source.Text = CatalogIO.DesktopSource; await Refresh(); });
        sourcePanel.AddView(resetSource);
        page.AddView(sourcePanel);
        reload = Button("Obnovit katalog", async () => await Refresh());
        var tools = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        foreach (var control in new[] { sourceToggle, reload })
            tools.AddView(control, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1));
        page.AddView(tools);
        search = new EditText(this) { Hint = "Hledat aplikaci…", ContentDescription = "Hledat aplikaci", Text = state?.GetString("search") ?? "" }; search.SetSingleLine(true); page.AddView(search);
        filter = new Spinner(this, SpinnerMode.Dropdown) { ContentDescription = "Filtr aplikací" };
        var choices = new ArrayAdapter<string>(this, Resource.Layout.filter_item, ["Všechny aplikace", "Nainstalované", "Aktualizace"]);
        choices.SetDropDownViewResource(Resource.Layout.filter_item);
        filter.Adapter = choices; filter.SetSelection(state?.GetInt("filter") ?? 0);
        page.AddView(filter);
        status = Text("Načítám…", 12); page.AddView(status);
        cancel = Button("Zrušit stahování", () => { operation?.Cancel(); return Task.CompletedTask; }); cancel.Visibility = ViewStates.Gone; page.AddView(cancel);
        cards = new LinearLayout(this) { Orientation = Orientation.Vertical };
        page.AddView(cards, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
        scroll = new ScrollView(this) { FillViewport = true };
        scroll.AddView(page, new ScrollView.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
        scroll.LayoutChange += (_, _) =>
        {
            int side = Math.Max(Dp(16), (scroll.Width - Dp(840)) / 2);
            if (page.PaddingLeft != side) page.SetPadding(side, Dp(20), side, Dp(20));
        };
        restoreScroll = state?.GetInt("scroll") ?? 0;
        SetContentView(scroll);
        search.TextChanged += (_, _) => Render(); filter.ItemSelected += (_, _) => Render();
        timer = new Handler(Looper.MainLooper!);
        tick = () =>
        {
            if (destroyed || !foreground) return;
            if (pendingProgress != null && pendingProgress != status.Text) status.Text = pendingProgress;
            if (!busy && updateDialog == null && SystemClock.ElapsedRealtime() >= nextCheck &&
                source.Text?.Trim() == CatalogIO.DesktopSource && sourcePanel.Visibility != ViewStates.Visible)
                _ = Refresh();
            timer.PostDelayed(tick!, busy ? 150 : 1000);
        };
        _ = Refresh(true);
    }

    protected override void OnResume()
    {
        base.OnResume();
        foreground = true;
        Render();
        NotifyInstalledVersion();
        ResumeStoreUpdate();
        timer.Post(tick);
    }

    protected override void OnPause()
    {
        foreground = false;
        timer.RemoveCallbacksAndMessages(null);
        base.OnPause();
    }
    protected override void OnSaveInstanceState(Bundle state)
    {
        state.PutString("search", search.Text); state.PutString("source", source.Text);
        state.PutInt("filter", filter.SelectedItemPosition); state.PutInt("scroll", scroll.ScrollY);
        state.PutBoolean("sourceExpanded", sourcePanel.Visibility == ViewStates.Visible);
        base.OnSaveInstanceState(state);
    }
    protected override void OnDestroy()
    {
        destroyed = true;
        updateDialog?.Dismiss();
        operation?.Cancel();
        mediaOperation?.Cancel();
        timer?.RemoveCallbacksAndMessages(null);
        foreach (var bitmap in pictures.Values) bitmap.Dispose();
        base.OnDestroy();
    }
    int Dp(int value) => (int)(value * Resources!.DisplayMetrics!.Density);
    TextView Text(string text, int size, bool bold = false)
    {
        var view = new TextView(this) { Text = text, TextSize = size };
        view.SetSingleLine(false); view.SetHorizontallyScrolling(false);
        view.SetTextColor(Ink); view.SetPadding(0, Dp(4), 0, Dp(6));
        if (bold) view.SetTypeface(null, TypefaceStyle.Bold);
        return view;
    }
    Button Button(string text, Func<Task> action)
    {
        var button = new Button(this) { Text = text, ContentDescription = text };
        button.SetTextColor(Green); button.SetAllCaps(false);
        button.SetSingleLine(false); button.SetHorizontallyScrolling(false); button.Ellipsize = null;
        button.SetMinHeight(Dp(48));
        button.Click += async (_, _) => { try { await action(); } catch (Exception ex) { if (!destroyed) { pendingProgress = ex.Message; new AlertDialog.Builder(this)!.SetTitle("Jirka Store")!.SetMessage(ex.Message)!.SetPositiveButton("OK", (_, _) => { })!.Show(); } } };
        return button;
    }

    // Persist the source together with the validated snapshot. Never apply the
    // public GitHub index, its media or another feed's cache to a custom source.
    sealed record SavedCatalog(string Source, Catalog Catalog);
    string SnapshotPath => Path.Combine(profileRoot, "android-index.json");

    async Task Refresh(bool startup = false)
    {
        if (busy || destroyed || updateDialog != null || awaitingPermission != null) return;
        pendingOffer = null;
        nextCheck = SystemClock.ElapsedRealtime() + 30 * 60 * 1000;
        using var cts = new CancellationTokenSource();
        operation = cts;
        SetBusy(true);
        var requested = source.Text!.Trim();
        if (requested == CatalogIO.DefaultSource) requested = CatalogIO.DesktopSource;
        try
        {
            if (startup || requested.Length == 0)
            {
                await LoadSavedCatalog(requested);
                if (destroyed || cts.IsCancellationRequested) return;
                Render();
                if (loadedSource == CatalogIO.DesktopSource) LoadPictures(catalog, false);
            }
            if (requested.Length == 0)
            {
                pendingProgress = "Uložený katalog · pro nové verze nastavte HTTPS adresu katalogu.";
                return;
            }
            pendingProgress = "Hledám aktualizace…";
            CatalogIO.Https(requested);
            bool trusted = requested == CatalogIO.DesktopSource;
            bool reuse = trusted && requested == loadedSource && catalog.Apps.Count != 0;
            var baseline = reuse ? catalog : await CatalogIO.LoadAsync(requested, cts.Token);
            var next = baseline;
            bool incomplete = false;
            if (trusted)
            {
                using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cts.Token);
                deadline.CancelAfter(TimeSpan.FromSeconds(35));
                try
                {
                    next = await Task.Run(() => GitHubIndex.RefreshAsync(baseline, deadline.Token), deadline.Token);
                    CatalogIO.Validate(next);
                }
                catch (Exception) when (!cts.IsCancellationRequested)
                {
                    next = baseline;
                    incomplete = true;
                }
            }
            cts.Token.ThrowIfCancellationRequested();
            if (destroyed) return;
            catalog = next;
            loadedSource = requested;
            source.Text = requested;
            GetPreferences(FileCreationMode.Private)!.Edit()!.PutString("catalog", requested)!.Apply();
            pendingProgress = incomplete ? "Katalog načten. Kontrola vydání na GitHubu se nezdařila."
                : "Katalog obnoven · " + DateTime.Now.ToString("HH:mm");
            if (trusted) LoadPictures(next, !incomplete);
            else ClearPictures();
            try { CatalogIO.WriteAtomic(SnapshotPath, new SavedCatalog(requested, next)); }
            catch (Exception) { pendingProgress = "Načteno. Nepodařilo se uložit kopii pro režim offline."; }
            if (trusted && !incomplete) pendingOffer = StoreUpdate.FreshOffer(baseline, next, requested);
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested) { pendingProgress = "Načítání zrušeno."; }
        catch (Exception)
        {
            pendingProgress = catalog.Apps.Count != 0
                ? "Zdroj je nedostupný nebo neplatný. Ponechána poslední dostupná verze katalogu."
                : "Katalog není dostupný. Zkontrolujte připojení nebo adresu zdroje.";
        }
        finally
        {
            operation = null;
            nextCheck = SystemClock.ElapsedRealtime() + 30 * 60 * 1000;
            if (!destroyed)
            {
                SetBusy(false);
                ResumeStoreUpdate();
                if (restoreScroll > 0) { int y = restoreScroll; restoreScroll = 0; scroll.Post(() => scroll.ScrollTo(0, y)); }
            }
        }
    }

    async Task LoadSavedCatalog(string requested)
    {
        var path = SnapshotPath;
        if (File.Exists(path) && new FileInfo(path).Length < 6_000_000)
        {
            try
            {
                var saved = System.Text.Json.JsonSerializer.Deserialize<SavedCatalog>(await File.ReadAllTextAsync(path), CatalogIO.Json);
                if (saved != null && (requested == "" || saved.Source == requested))
                {
                    CatalogIO.Https(saved.Source);
                    CatalogIO.Validate(saved.Catalog);
                    catalog = saved.Catalog;
                    loadedSource = saved.Source;
                    return;
                }
            }
            catch (Exception) { /* A damaged snapshot must not prevent offline startup. */ }
        }
        var previous = Path.Combine(profileRoot, "catalog-cache.json");
        var origin = GetPreferences(FileCreationMode.Private)!.GetString("cacheSource", CatalogIO.DefaultSource)!;
        if (File.Exists(previous) && (requested == "" || requested == origin))
        {
            try
            {
                CatalogIO.Https(origin);
                catalog = await CatalogIO.LoadAsync(previous);
                loadedSource = origin;
                return;
            }
            catch (Exception) { /* Fall back to the catalog shipped in this APK. */ }
        }
        using var asset = Assets!.Open("catalog.json");
        using var reader = new StreamReader(asset);
        var bundled = System.Text.Json.JsonSerializer.Deserialize<Catalog>(await reader.ReadToEndAsync(), CatalogIO.Json)!;
        CatalogIO.Validate(bundled);
        catalog = bundled;
        loadedSource = CatalogIO.DesktopSource;
    }

    long InstalledVersion(StoreApp app, out string? installedName)
    {
        installedName = null;
        try
        {
            using var info = PackageManager!.GetPackageInfo(app.PackageName, PackageInfoFlags.MetaData)!;
            installedName = info.VersionName;
            return info.LongVersionCode;
        }
        catch (PackageManager.NameNotFoundException) { return 0; }
    }

    void Render()
    {
        if (destroyed || cards == null) return;
        cards.RemoveAllViews();
        int count = 0, updateCount = 0;
        bool selfUpdate = false;
        foreach (var app in catalog.Apps.Where(a => a.Category == "android"))
        {
            if (app.Kind == "apk" && app.PackageName == PackageName && !StoreUpdate.IsOfficial(app, loadedSource)) continue;
            string? installedName = null;
            var installed = app.Kind == "apk" ? InstalledVersion(app, out installedName) : 0;
            bool available = installed > 0 && installed < app.VersionCode && app.Kind == "apk";
            if (available)
            {
                updateCount++;
                if (app.PackageName == PackageName) selfUpdate = true;
            }
            if (!(app.Name + " " + app.Description).Contains(search.Text ?? "", StringComparison.CurrentCultureIgnoreCase)) continue;
            if (filter.SelectedItemPosition == 1 && installed == 0 || filter.SelectedItemPosition == 2 && !available) continue;
            count++;
            var card = new LinearLayout(this) { Orientation = Orientation.Vertical };
            var border = new GradientDrawable();
            border.SetCornerRadius(Dp(15));
            border.SetColor(Color.White);
            border.SetStroke(Dp(1), available ? Green : Color.Rgb(220, 228, 233));
            card.Background = border;
            card.SetPadding(Dp(16), Dp(14), Dp(16), Dp(14));
            cards.AddView(card, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { TopMargin = Dp(12) });
            var header = new LinearLayout(this) { Orientation = Orientation.Horizontal };
            header.SetGravity(GravityFlags.CenterVertical);
            if (pictures.TryGetValue((app.Id, true), out var icon))
            {
                var image = new ImageView(this);
                image.SetImageBitmap(icon);
                header.AddView(image, new LinearLayout.LayoutParams(Dp(46), Dp(46)) { RightMargin = Dp(12) });
            }
            var identity = new LinearLayout(this) { Orientation = Orientation.Vertical };
            identity.AddView(Text(app.Name, 20, true));
            string description = available ? "Verze " + app.Version + " · Dostupná aktualizace"
                : installed <= 0 ? "Verze " + app.Version
                : string.IsNullOrWhiteSpace(installedName) ? "Nainstalováno" : "Nainstalováno · " + installedName;
            var subtitle = Text(description, 13, available);
            if (available) subtitle.SetTextColor(Green);
            identity.AddView(subtitle);
            header.AddView(identity, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1));
            card.AddView(header);
            card.AddView(Text(app.Description, 14));
            if (pictures.TryGetValue((app.Id, false), out var preview))
            {
                var image = new ImageView(this) { ContentDescription = "Náhled aplikace " + app.Name };
                image.SetAdjustViewBounds(true);
                image.SetMaxHeight(Dp(230));
                image.SetScaleType(ImageView.ScaleType.FitCenter!);
                image.SetImageBitmap(preview);
                card.AddView(image, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
                    { TopMargin = Dp(6), BottomMargin = Dp(10) });
            }
            if (app.Kind == "apk" && installed < app.VersionCode)
            {
                string label = installed == 0 ? "Instalovat" : app.PackageName == PackageName ? "Aktualizovat Jirka Store" : "Aktualizovat";
                var action = Button(label, () =>
                {
                    if (app.PackageName != PackageName) return Install(app);
                    OfferStoreUpdate(app, manual: true);
                    return Task.CompletedTask;
                });
                action.Enabled = !busy;
                action.SetBackgroundColor(busy ? Color.Rgb(218, 227, 231) : Green);
                action.SetTextColor(busy ? Ink : Color.White);
                card.AddView(action);
            }
            if (installed > 0 && app.PackageName != PackageName)
                card.AddView(Button("Spustit", () => { var intent = PackageManager!.GetLaunchIntentForPackage(app.PackageName); if (intent == null) throw new InvalidOperationException("Aplikace nemá spouštěcí aktivitu."); StartActivity(intent); return Task.CompletedTask; }));
            if (app.Kind == "link") card.AddView(Button("Otevřít odkaz", () => { OpenLink(app.InstallUrl); return Task.CompletedTask; }));
            if (!string.IsNullOrEmpty(app.Repository)) card.AddView(Button("Projekt na Gitu", () => { OpenLink(app.Repository); return Task.CompletedTask; }));
            if (app.Kind == "draft") card.AddView(Text("Instalační balíček se připravuje.", 12));
        }
        if (count == 0) cards.AddView(Text(filter.SelectedItemPosition == 2 && updateCount == 0
            ? "V tomto katalogu nejsou dostupné žádné aktualizace." : "V tomto pohledu nejsou žádné aplikace.", 16));
        string summary = selfUpdate && updateCount == 1 ? "Jirka Store má novou verzi · Zobrazit"
            : $"Dostupné aktualizace ({updateCount}) · Zobrazit";
        if (summary != updates.Text) updates.Text = updates.ContentDescription = summary;
        updates.Visibility = updateCount > 0 ? ViewStates.Visible : ViewStates.Gone;
    }

    void OpenLink(string address) => StartActivity(new Intent(Intent.ActionView, Uri.Parse(CatalogIO.Https(address).AbsoluteUri)));
    void SetBusy(bool value) { busy = value; reload.Enabled = !value; source.Enabled = resetSource.Enabled = !value; cancel.Visibility = value ? ViewStates.Visible : ViewStates.Gone; Render(); }

    static HashSet<string> SigningCertificates(PackageInfo info)
    {
        var signers = info.SigningInfo?.GetApkContentsSigners();
        if (signers == null || signers.Length == 0) throw new InvalidDataException("Nepodařilo se ověřit podpis aplikace.");
        return signers.Select(s => Convert.ToHexString(SHA256.HashData(s.ToByteArray()
            ?? throw new InvalidDataException("Chybí podpis aplikace.")))).ToHashSet(StringComparer.Ordinal);
    }

    static void CheckPackage(PackageManager manager, StoreApp app, string path)
    {
        using var archive = manager.GetPackageArchiveInfo(path, PackageInfoFlags.SigningCertificates)
            ?? throw new InvalidDataException("Stažený soubor není platné podepsané APK.");
        if (archive.PackageName != app.PackageName || archive.LongVersionCode != app.VersionCode ||
            app.PackageName == StoreUpdate.Package && archive.VersionName != app.Version)
            throw new InvalidDataException("Identita nebo verze APK nesouhlasí s katalogem.");
        var incoming = SigningCertificates(archive);
        try
        {
            using var current = manager.GetPackageInfo(app.PackageName, PackageInfoFlags.SigningCertificates);
            if (current == null) throw new InvalidDataException("Nepodařilo se ověřit místní verzi.");
            if (current.LongVersionCode >= app.VersionCode)
                throw new InvalidOperationException("Stejná nebo novější verze je již nainstalovaná.");
            if (!SigningCertificates(current).SetEquals(incoming))
                throw new InvalidDataException("Podpis aktualizace se liší od nainstalované aplikace. Aktualizace byla zastavena.");
        }
        catch (PackageManager.NameNotFoundException) when (app.PackageName != StoreUpdate.Package)
        { /* First install. Android still requires user confirmation. */ }
    }

    async Task Install(StoreApp app)
    {
        if (busy || !foreground || destroyed) return;
        bool self = app.PackageName == PackageName;
        if (self && !CanUpdateStore(app)) return;
        if (!PackageManager!.CanRequestPackageInstalls())
        {
            if (self)
            {
                awaitingPermission = app;
                permissionDeadline = SystemClock.ElapsedRealtime() + 5 * 60 * 1000;
                pendingProgress = "Povolte instalace z Jirka Store a vraťte se do obchodu.";
            }
            else pendingProgress = "Povolte instalace z Jirka Store, vraťte se a znovu klepněte na Instalovat.";
            StartActivity(new Intent(global::Android.Provider.Settings.ActionManageUnknownAppSources, Uri.Parse("package:" + PackageName)));
            return;
        }
        SetBusy(true); operation = new CancellationTokenSource();
        pendingProgress = "Připravuji stažení…";
        scroll.Post(() => scroll.SmoothScrollTo(0, Math.Max(0, status.Top - Dp(10))));
        var apk = Path.Combine(CacheDir!.AbsolutePath, Guid.NewGuid().ToString("N") + ".apk");
        bool handedToAndroid = false;
        try
        {
            await CatalogIO.DownloadAsync(app, loadedSource, apk, text => pendingProgress = text, operation.Token);
            var manager = PackageManager!;
            await Task.Run(() => CheckPackage(manager, app, apk), operation.Token);
            operation.Token.ThrowIfCancellationRequested();
            if (destroyed || !foreground)
            {
                pendingProgress = "Instalaci spusťte znovu s otevřeným obchodem.";
                return;
            }
            var uri = Uri.Parse("content://cz.jirkas.store.files/" + Path.GetFileName(apk))!;
            var intent = new Intent(Intent.ActionView);
            intent.SetDataAndType(uri, "application/vnd.android.package-archive");
            intent.AddFlags(ActivityFlags.GrantReadUriPermission);
            intent.ClipData = ClipData.NewRawUri("APK", uri);
            StartActivity(intent); handedToAndroid = true;
            pendingProgress = self
                ? "Potvrďte aktualizaci v Androidu. Pak případně klepněte na „Otevřít“ nebo na ikonu Jirka Store."
                : "Balíček ověřen. Dokončete instalaci v systémovém dialogu Androidu.";
        }
        catch (OperationCanceledException) { pendingProgress = "Stahování zrušeno."; }
        finally
        {
            if (!handedToAndroid && File.Exists(apk)) File.Delete(apk);
            operation.Dispose(); operation = null; if (!destroyed) SetBusy(false);
        }
    }
}
