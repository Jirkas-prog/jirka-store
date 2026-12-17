using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Views;
using Android.Webkit;
using Jirka.Store;
using System.Security.Cryptography;
using Uri = Android.Net.Uri;
using Path = System.IO.Path;
using OperationCanceledException = System.OperationCanceledException;
using L = Jirka.Store.AndroidApp.PhoneText;

namespace Jirka.Store.AndroidApp;

[Activity(Label = "Jirka Store", MainLauncher = true, Exported = true, ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.UiMode)]
public sealed partial class MainActivity : Activity
{
    WebView page = null!;
    Catalog catalog = new();
    string profileRoot = "", source = "", loadedSource = "", version = "";
    CancellationTokenSource? operation;
    bool started, busy, destroyed, foreground, pageReady;
    long nextCheck;
    volatile string? pendingProgress;
    string? shownProgress;
    Handler timer = null!;
    Action tick = null!;

    protected override void OnCreate(Bundle? state)
    {
        base.OnCreate(state);
        profileRoot = FilesDir!.AbsolutePath;
        using var info = PackageManager!.GetPackageInfo(StoreUpdate.Package, PackageInfoFlags.MetaData)!;
        version = info.VersionName ?? "";
        LoadPreferences();
        Window!.SetSoftInputMode(SoftInput.AdjustResize);
        timer = new Handler(Looper.MainLooper!);
        tick = () =>
        {
            if (destroyed || !foreground || !started || !pageReady) return;
            // Reuse the foreground tick for live system changes. Do not start a second timer.
            if (lastReducedMotion != PrefersReducedMotion) Render();
            if (pendingProgress != shownProgress) Progress();
            if (!busy && updateDialog == null && confirmation == null && source == CatalogIO.DesktopSource
                && SystemClock.ElapsedRealtime() >= nextCheck) _ = Refresh();
            timer.PostDelayed(tick!, busy ? 150 : 1000);
        };
        CreateLocalPage();
    }

    protected override void OnResume()
    {
        base.OnResume();
        foreground = true;
        page.OnResume();
        EnterStore();
    }

    void EnterStore()
    {
        if (destroyed || IsFinishing || !foreground || !pageReady) return;
        if (!Configured) { Render(); return; }
        if (!started)
        {
            started = true;
            // Mark the model busy before the first home screen is drawn.
            pendingProgress = L.Checking;
            Evaluate(PhoneBridge.Progress(pendingProgress, true));
            NotifyInstalledVersion();
            _ = Refresh(startup: true);
        }
        else { ResumeStoreUpdate(); Render(); }
        timer.RemoveCallbacksAndMessages(null);
        timer.Post(tick);
    }

    protected override void OnPause()
    {
        foreground = false;
        timer.RemoveCallbacksAndMessages(null);
        page.OnPause();
        base.OnPause();
    }

    protected override void OnDestroy()
    {
        destroyed = true;
        updateDialog?.Dismiss();
        confirmation?.Dismiss();
        operation?.Cancel();
        ClearPictures();
        timer.RemoveCallbacksAndMessages(null);
        DestroyLocalPage();
        base.OnDestroy();
    }

    void SetBusy(bool value)
    {
        busy = value;
        Render();
        if (foreground && started)
        {
            timer.RemoveCallbacksAndMessages(null);
            timer.PostDelayed(tick, busy ? 150 : 1000);
        }
    }

    bool Current(StoreApp item) => !destroyed && !IsFinishing && foreground && Configured && pageReady &&
        source == loadedSource && catalog.Apps.Any(a => ReferenceEquals(a, item)) && Visible(item);

    bool Visible(StoreApp app) => app.Category == "android" && app.Kind is "apk" or "link" or "draft"
        && (app.PackageName != PackageName || StoreUpdate.IsOfficial(app, loadedSource));

    // Persist the source together with the validated snapshot. Never apply the
    // public GitHub index, its media or another feed's cache to a custom source.
    sealed record SavedCatalog(string Source, Catalog Catalog);
    string SnapshotPath => Path.Combine(profileRoot, "android-index.json");

    async Task Refresh(bool startup = false, string? newSource = null)
    {
        if (!started || busy || destroyed || updateDialog != null || awaitingPermission != null) return;
        pendingOffer = null;
        nextCheck = SystemClock.ElapsedRealtime() + 30 * 60 * 1000;
        using var cts = new CancellationTokenSource();
        operation = cts;
        pendingProgress = L.Checking;
        SetBusy(true);
        var requested = newSource ?? source;
        try
        {
            if (startup)
            {
                await LoadSavedCatalog(requested);
                if (destroyed || cts.IsCancellationRequested) return;
                Render();
                if (loadedSource == CatalogIO.DesktopSource) LoadPictures(catalog, false);
            }
            if (!PhoneBridge.IsHttps(requested)) throw new InvalidDataException(L.NoCatalog);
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
            source = requested;
            GetPreferences(FileCreationMode.Private)!.Edit()!.PutString("catalog", requested)!.Apply();
            pendingProgress = incomplete ? L.Incomplete : L.Refreshed + " · " + DateTime.Now.ToString("HH:mm");
            if (trusted) LoadPictures(next, !incomplete);
            else ClearPictures();
            try { CatalogIO.WriteAtomic(SnapshotPath, new SavedCatalog(requested, next)); }
            catch (Exception) { pendingProgress = L.OfflineCopyFailed; }
            if (trusted && !incomplete) pendingOffer = StoreUpdate.FreshOffer(baseline, next, requested);
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested) { pendingProgress = L.LoadingCancelled; }
        catch (Exception)
        {
            pendingProgress = catalog.Apps.Count != 0 ? L.UseSaved : L.NoCatalog;
        }
        finally
        {
            operation = null;
            nextCheck = SystemClock.ElapsedRealtime() + 30 * 60 * 1000;
            if (!destroyed)
            {
                SetBusy(false);
                ResumeStoreUpdate();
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
                if (saved != null && saved.Source == requested)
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
        if (File.Exists(previous) && requested == origin)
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
        if (requested != CatalogIO.DesktopSource) return;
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
            using var info = PackageManager!.GetPackageInfo(app.PackageName, PackageInfoFlags.MetaData);
            if (info == null) return 0;
            installedName = string.IsNullOrWhiteSpace(info.VersionName) ? PackageVersion(info).ToString() : info.VersionName;
            return PackageVersion(info);
        }
        catch (PackageManager.NameNotFoundException) { return 0; }
    }

    // Android 7 and 8 expose the original version and certificate APIs only.
#pragma warning disable CS0618, CA1422
    static long PackageVersion(PackageInfo info) => OperatingSystem.IsAndroidVersionAtLeast(28)
        ? info.LongVersionCode : (long)info.VersionCode;

    static PackageInfoFlags CertificateFlags => OperatingSystem.IsAndroidVersionAtLeast(28)
        ? PackageInfoFlags.SigningCertificates : PackageInfoFlags.Signatures;

    static HashSet<string> SigningCertificates(PackageInfo info)
    {
        var signers = OperatingSystem.IsAndroidVersionAtLeast(28)
            ? info.SigningInfo?.GetApkContentsSigners() : info.Signatures;
#pragma warning restore CS0618, CA1422
        if (signers == null || !signers.Any()) throw new InvalidDataException(L.BadSignature);
        return signers.Select(s => Convert.ToHexString(SHA256.HashData(s.ToByteArray()
            ?? throw new InvalidDataException(L.MissingSignature)))).ToHashSet(StringComparer.Ordinal);
    }

    static void CheckPackage(PackageManager manager, StoreApp app, string path)
    {
        using var archive = manager.GetPackageArchiveInfo(path, CertificateFlags)
            ?? throw new InvalidDataException(L.InvalidPackage);
        if (archive.PackageName != app.PackageName || PackageVersion(archive) != app.VersionCode ||
            app.PackageName == StoreUpdate.Package && archive.VersionName != app.Version)
            throw new InvalidDataException(L.WrongPackage);
        var incoming = SigningCertificates(archive);
        try
        {
            using var current = manager.GetPackageInfo(app.PackageName, CertificateFlags);
            if (current == null) throw new InvalidDataException(L.CurrentVersionUnknown);
            if (PackageVersion(current) >= app.VersionCode)
                throw new InvalidOperationException(L.AlreadyInstalled);
            if (!SigningCertificates(current).SetEquals(incoming))
                throw new InvalidDataException(L.SignerMismatch);
        }
        catch (PackageManager.NameNotFoundException) when (app.PackageName != StoreUpdate.Package)
        { /* First install. Android still requires user confirmation. */ }
    }

    async Task Install(StoreApp app)
    {
        if (busy || !Current(app) || app.Kind != "apk" || InstalledVersion(app, out _) >= app.VersionCode) return;
        bool self = app.PackageName == PackageName;
        if (self && !CanUpdateStore(app)) return;
        if (OperatingSystem.IsAndroidVersionAtLeast(26) && !InstallSourceAllowed)
        {
            awaitingPermission = app;
            permissionDeadline = SystemClock.ElapsedRealtime() + 5 * 60 * 1000;
            pendingProgress = L.AllowStore;
            try
            {
                StartActivity(new Intent(global::Android.Provider.Settings.ActionManageUnknownAppSources,
                    Uri.Parse("package:" + PackageName)));
            }
            catch (Exception ex) when (ex is ActivityNotFoundException or Java.Lang.SecurityException)
            {
                awaitingPermission = null;
                ShowInstallRestriction();
            }
            return;
        }
        pendingProgress = L.Preparing;
        operation = new CancellationTokenSource();
        SetBusy(true);
        var apk = Path.Combine(CacheDir!.AbsolutePath, Guid.NewGuid().ToString("N") + ".apk");
        bool handedToAndroid = false;
        try
        {
            await CatalogIO.DownloadAsync(app, loadedSource, apk, text => pendingProgress = text, operation.Token);
            var manager = PackageManager!;
            await Task.Run(() => CheckPackage(manager, app, apk), operation.Token);
            operation.Token.ThrowIfCancellationRequested();
            if (!Current(app) || (self && !CanUpdateStore(app)))
            {
                pendingProgress = L.KeepOpen;
                return;
            }
            var uri = Uri.Parse("content://cz.jirkas.store.files/" + Path.GetFileName(apk))!;
            var intent = new Intent(Intent.ActionView);
            intent.SetDataAndType(uri, "application/vnd.android.package-archive");
            intent.AddFlags(ActivityFlags.GrantReadUriPermission);
            intent.ClipData = ClipData.NewRawUri("APK", uri);
            StartActivity(intent);
            handedToAndroid = true;
            awaitingInstaller = app;
            pendingProgress = self ? L.ConfirmUpdate : L.ConfirmInstall;
        }
        catch (ActivityNotFoundException) { ShowInstallRestriction(); }
        catch (Java.Lang.SecurityException) { ShowInstallRestriction(); }
        catch (OperationCanceledException) { pendingProgress = L.Cancelled; }
        finally
        {
            if (!handedToAndroid && File.Exists(apk)) File.Delete(apk);
            operation.Dispose(); operation = null;
            if (!destroyed) SetBusy(false);
        }
    }
}
