using System.Diagnostics;
using WorkFlow;

using static Jirka.Store.StoreText;

namespace Jirka.Store.Desktop;

internal static class Program
{
    // Same trusted package path as the Install button, without running MSI or replacing existing files.
    static async Task<int> DownloadMsiAsync(Library library, string id, string directory)
    {
        if (!Directory.Exists(directory) || library.Settings.Source != CatalogIO.DesktopSource) return 2;
        using var limit = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        await library.RefreshAsync(CatalogIO.DesktopSource, limit.Token);
        var entry = library.Entries.SingleOrDefault(e => e.WindowsApp && e.App.Id == id);
        if (entry == null) return 3;
        var pkg = WindowsPackage.Require(entry, library.LoadedSource);
        if (pkg.Setup) return 4;
        await pkg.WithInstallerAsync(entry, library.LoadedSource, _ => {}, limit.Token, file =>
        {
            pkg.VerifyMsi(file, entry.App.Version);
            File.Copy(file, Path.Combine(directory, pkg.FileName(entry.App.Version)), false);
            return Task.FromResult(true);
        });
        return 0;
    }

    [STAThread]
    static int Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        try
        {
            if (args is ["--verify-ui", var folder]) return Verification.Run(Path.GetFullPath(folder));
            var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "JirkaStore");
            if (args is ["--update-app", ..])
            {
                if (args.Length != 3) return 2;
                return Task.Run(() => WindowsPackage.UpdateInstalledAsync(new Library(root), args[1], args[2]))
                    .GetAwaiter().GetResult();
            }
            if (args is ["--download-msi", var id, var folderPath])
                return Task.Run(() => DownloadMsiAsync(new Library(root), id, folderPath)).GetAwaiter().GetResult();
            Func<bool>? handshake=null;
            if (args is ["--after-update",var nonce,var expected])
                handshake=()=>WindowsUpdate.ConfirmStartup(nonce,expected);
            using var form = new StoreWindow(new Library(root), afterUpdate:handshake);
            Application.Run(form);
            return 0;
        }
        catch (Exception ex)
        {
            if (args.Length != 0) { Debug.WriteLine(ex); return 1; }
            MessageBox.Show(ex.Message, "Jirka Hub", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
    }
}

internal sealed partial class StoreWindow : Form
{
    readonly Library library;
    Options Prefs => library.Settings;
    readonly SearchBox search = new() { BorderStyle = BorderStyle.None, AccessibleName = T("Hledat aplikaci", "Search for an app"), MaxLength = 140 };
    readonly ToolTip tips = new() { InitialDelay = 600, ReshowDelay = 160 };
    readonly TextBox address = new() { BorderStyle = BorderStyle.None, Visible = false };
    readonly System.Windows.Forms.Timer pulse = new() { Interval = 100 };
    readonly System.Windows.Forms.Timer refresh = new() { Interval = 30 * 60 * 1000 };
    readonly bool testing;
    string tab = "all", selected = "", status = T("Načítám katalog…", "Loading catalog…");
    Transfer? progress, activeTransfer;
    CancellationTokenSource? catalogCheck;
    CancellationTokenSource? operation;
    bool closing, zoomImage;
    List<Entry> results = [];
    string searchText => search.Text.Trim();
    Entry? Detail => library.Entries.Find(x => x.App.Id == selected);
    bool Busy => operation != null;
    volatile bool applyingWindows;

    internal StoreWindow(Library data, bool test = false, Func<bool>? afterUpdate=null)
    {
        testing = test;
        library = data;
        if (Prefs.Language == "")
        {
            Prefs.Language = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "cs" ? "cs" : "en";
            StoreText.Language = Prefs.Language;
        }
        Style.Window(this, "Jirka Hub");
        ApplyTheme();
        AutoScaleMode = AutoScaleMode.None;
        using var ico = Library.Resource("store.ico");
        Icon = new Icon(ico);
        MinimumSize = new(850, 560);
        var bounds = Screen.FromPoint(Cursor.Position).WorkingArea;
        ClientSize = new(Math.Min(bounds.Width - 48, (int)(1280 * DeviceDpi / 96f)),
            Math.Min(bounds.Height - 64, (int)(820 * DeviceDpi / 96f)));
        DoubleBuffered = true;
        SetStyle(ControlStyles.ResizeRedraw, true);
        Controls.AddRange([search, address]);
        search.AccessibleName = T("Hledat aplikaci", "Search for an app");
        search.MouseDown += (_, _) => Dismiss();
        Deactivate += (_, _) => Dismiss();
        search.TextChanged += (_, _) =>
        {
            if (restoring) return;
            ResetScroll();
            UpdateResults();
        };
        search.GotFocus += (_, _) => { focusId = ""; Invalidate(); };
        search.LostFocus += (_, _) => Invalidate();
        address.TextChanged += (_, _) => Invalidate();
        pulse.Tick += (_, _) =>
        {
            if (queue.Count > 0) RefreshQueueStatus();
            else FlushProgress();
        };
        refresh.Tick += (_, _) => { if (!Busy && !zoomImage && !settings && popup==null) Reload(); };
        library.StartOffline();
        Activated += (_, _) =>
        {
            if (!testing && !Busy)
            {
                library.Reread();
                UpdateResults();
            }
        };
        status = library.LoadedSource == "embedded" ? T("Přibalený katalog", "Bundled catalog") : T("Uložený katalog", "Saved catalog");
        UpdateResults();
        Shown += (_, _) =>
        {
            ActiveControl = null;
            if (afterUpdate!=null)
            {
                Refresh();
                if (!afterUpdate()) { Close(); return; }
                Message(T("Jirka Hub byl aktualizován na verzi ", "Jirka Hub has been updated to version ")+WindowsUpdate.Version+".");
            }
            StartUpdates();
        };
        FormClosing += (_, e) =>
        {
            StopCatalogCheck();
            if (Busy)
            {
                closing = true;
                e.Cancel = true;
                operation?.Cancel();
            }
        };
        FormClosed += (_, _) => { refresh.Stop(); pulse.Stop(); };
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            refresh.Dispose(); pulse.Dispose();
            StopCatalogCheck();
            tips.Dispose();
            ClearImages();
            foreach (var font in fonts.Values) font.Dispose();
        }
        base.Dispose(disposing);
    }

    void StartUpdates()
    {
        if (testing || refresh.Enabled) return;
        refresh.Start();
        Reload();
    }

    void UpdateResults()
    {
        Dismiss();
        if (pendingScroll<0 && offset>0 && !settings && selected=="")
            pendingPosition??=CapturePosition();
        results = library.Filter(tab, searchText);
        if (packageType != "") results.RemoveAll(e => e.PackageType != packageType);
        results = OrderResults(results);
        var clientUpdate=library.StoreUpdate;
        updates=library.Entries.Where(e=>e.Update || e==clientUpdate).ToList();
        RefreshSelection();
        if (selected != "" && Detail == null) { Navigate(tab); return; }
        if (selected == "") ReleasePreview();
        search.Visible = !settings && selected == "" && !zoomImage;
        Invalidate();
    }

    void ResetScroll(int y = 0)
    {
        pendingPosition=null;
        pendingScroll = y;
        hover = focusId = "";
        Invalidate();
    }
    void ShowEntry(Entry entry)
    {
        RememberSection(entry.App.Id);
        ActiveControl = null;
        selected = entry.App.Id; zoomImage = false; ResetScroll(); UpdateResults();
    }
    void Back()
    {
        if (popup != null) { Dismiss(); return; }
        if (settings) { FinishSettings(); return; }
        if (zoomImage) { zoomImage = false; Invalidate(); return; }
        if (Detail != null) Navigate(tab);
        else if (search.Text.Length > 0) search.Clear();
        else if (packageType != "") FilterType("");
        else Navigate("all");
    }
    void Message(string value) { status = value; Invalidate(); }
    void WriteSettings()
    {
        try { library.Save(); }
        catch (Exception e) { Message(T("Nastavení se nepodařilo uložit. ", "Could not save your settings. ") + e.Message); }
        UpdateResults();
    }
    void Favorite(Entry entry)
    {
        if (!Prefs.Favorites.Add(entry.App.Id)) Prefs.Favorites.Remove(entry.App.Id);
        WriteSettings();
    }

    void Fail(Exception ex)
    {
        Message(ex.Message);
        if (!testing && !closing) MessageBox.Show(this, ex.Message, "Jirka Hub", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }
    void Act(Action action)
    {
        try { action(); } catch (Exception ex) { Fail(ex); }
    }

    async void Run(string label, Func<CancellationToken, Task<string>> job, bool transfer = false, Action? onSuccess = null, bool hubCheck = false)
    {
        if (Busy) { Message(T("Nejprve dokončete nebo zrušte aktuální operaci.", "Finish or cancel the current operation first.")); return; }
        using var cts = new CancellationTokenSource();
        StopCatalogCheck();
        operation = cts; Message(label);
        if (transfer) pulse.Start();
        bool success=false;
        try { Message(await job(cts.Token)); success=true; }
        catch (OperationCanceledException) when (cts.IsCancellationRequested)
        { Message(T("Operace zrušena.", "Operation canceled.")); }
        catch (Exception ex)
        {
            if (hubCheck) Message(T("Kontrola Jirka Hub selhala. ","Jirka Hub check failed. ")+ex.Message);
            else if (transfer) Fail(ex);
            else Message(T("Stávající katalog zůstal dostupný. ", "Your existing catalog is still available. ") + (ex is OperationCanceledException ? T("Vypršel časový limit.", "The request timed out.") : ex.Message));
        }
        finally
        {
            pulse.Stop(); Interlocked.Exchange(ref progress, null);
            operation = null;
            activeTransfer = null;
            applyingWindows = false;
            if (transfer) library.Reread();
            UpdateResults();
            if (closing) BeginInvoke(Close);
        }
        if (success && !closing && !IsDisposed) onSuccess?.Invoke();
    }
    void Reload(string? source = null)
    {
        if (Busy) return;
        if (source == null)
        {
            if (catalogCheck == null) _ = CheckCatalogAsync(ct => library.RefreshAsync(Prefs.Source, ct));
            return;
        }
        // A deliberate source change is exclusive, unlike checking the active catalog.
        Run(T("Měním zdroj katalogu…", "Changing catalog source…"), ct => library.RefreshAsync(source, ct, true),
            onSuccess:() => { ClearImages(); ForgetSections(); OfferStoreUpdate(); });
    }

    void StopCatalogCheck()
    {
        var old=catalogCheck;
        catalogCheck=null;
        old?.Cancel();
    }

    async Task CheckCatalogAsync(Func<CancellationToken,Task<string>> load,
        Func<CancellationToken,Task<string>>? detectHub = null)
    {
        using var check=new CancellationTokenSource();
        catalogCheck=check;
        Message(T("Kontroluji aktualizace…", "Checking for updates…"));
        verifiedRelease=false;
        if (!testing && library.Source==CatalogIO.DesktopSource) detectHub=StoreRelease.LatestWindowsAsync;
        // A slow or unreachable index must not suppress a verified Hub release.
        var release=detectHub==null ? null : ProbeHubAsync(detectHub,check.Token);
        try
        {
            // Library commits on the UI thread after a final cancellation check.
            // A superseded request cannot overwrite a subsequent operation's status.
            string result;
            try { result=await load(check.Token); }
            catch (Exception ex) when (release!=null && !check.IsCancellationRequested)
            {
                result=T("Používám uložený katalog. ", "Using the saved catalog. ")+ex.Message;
            }
            if (catalogCheck!=check) return;
            if (release!=null && !library.Custom)
            {
                var latest=await release;
                if (catalogCheck!=check) return;
                if (latest!=null)
                {
                    UseHubRelease(latest);
                    verifiedRelease=true;
                }
                else result+=T(" · Kontrola Hubu nedostupná", " · Hub check unavailable");
            }
            ClearImages();
            UpdateResults();
            Message(result);
            OfferStoreUpdate();
        }
        catch (OperationCanceledException) when (check.IsCancellationRequested) { }
        catch (Exception ex)
        {
            if(catalogCheck==check)
                Message(T("Používám uložený katalog. ", "Using the saved catalog. ")+ex.Message);
        }
        finally
        {
            if(catalogCheck==check) { catalogCheck=null; Invalidate(); }
        }
    }

    bool Confirm(string message)
    {
        if (testing) return false;
        using var dialog = new Confirmation(Icon!, message);
        StyleDialog(dialog);
        return dialog.ShowDialog(this) == DialogResult.Yes;
    }

    void Install(params Entry[] entries)
    {
        if (testing || closing || entries.Length == 0 || entries.Any(e => !library.Entries.Contains(e) || !(e.WindowsApp || e.Portable))) return;
        if (Busy && queue.Count == 0) return;
        entries = entries.Where(e => !Queued(e)).DistinctBy(e => e.App.Id).ToArray();
        if (entries.Length == 0) return;
        if (!library.Custom)
        {
            InstallVerified(entries);
            return;
        }
        var list = string.Join(Environment.NewLine, entries.Select(e =>
            $"{e.App.DisplayName}   {e.Version}   ·   {(Uri.TryCreate(e.App.Url, UriKind.Absolute, out var u) ? u.Host : T("z katalogu", "from the catalog"))}"));
        string origin = library.Custom ? T($"\n\nVlastní zdroj\n{library.LoadedSource}\nPokračujte jen u zdroje, kterému důvěřujete.", $"\n\nCustom source\n{library.LoadedSource}\nContinue only if you trust this source.") : "";
        var question = entries.Any(e => e.WindowsApp)
            ? T($"Aktualizovat vybrané aplikace?\n\n{list}\n\nStore ověří SHA-256. Spuštěné aplikace Windows se mohou restartovat.",
                $"Update the selected apps?\n\n{list}\n\nThe Store verifies SHA-256. Running Windows apps may restart.")
            : T($"Nainstalovat do místní knihovny?\n\n{list}{origin}\n\nPřed aktivací se ověří SHA-256. Aplikace se sama nespustí.",
                $"Install in your local library?\n\n{list}{origin}\n\nThe SHA-256 checksum will be verified before activation. The app will not start automatically.");
        if (!Confirm(question)) return;
        if (entries.Any(e=>!library.Entries.Contains(e)))
        {
            Message(T("Katalog se změnil. Zvolte aplikaci znovu.", "The catalog changed. Select the app again."));
            return;
        }
        InstallVerified(entries);
    }

    void Uninstall(Entry entry)
    {
        if (testing || Busy || !entry.CanUninstall || !library.Entries.Contains(entry)) return;
        var source = library.LoadedSource;
        var package = entry.WindowsApp ? WindowsPackage.Require(entry, source) : null;
        var report = new Reporter(this,entry);
        focusId = hover = "";
        applyingWindows = true;
        Run(T("Odebírám…", "Uninstalling…"), async ct =>
        {
            report.Stage(T("Odebírám…", "Uninstalling…"));
            bool restart = false;
            if (package != null)
                restart = await Task.Run(() => package.UninstallAsync(entry, source, report.Stage, ct), ct);
            else
                await Task.Run(() => library.Installer.UninstallAsync(entry.App.Id, entry.Installed, ct), ct);
            return restart ? T("Odebrání dokončíte restartováním Windows.", "Restart Windows to finish uninstalling.") :
                entry.App.DisplayName + T(" · Odinstalováno", " · Uninstalled");
        }, true);
    }

    void Download(Entry entry)
    {
        if (Busy) return;
        bool apk = entry.App.Kind == "apk";
        using var dialog = new SaveFileDialog
        {
            Title = T("Uložit ověřený balíček", "Save verified package"), FileName = apk ? entry.App.Id + ".apk" : entry.App.EntryPoint,
            Filter = apk ? "Android (*.apk)|*.apk" : T("Instalátor Windows (*.exe)|*.exe", "Windows installer (*.exe)|*.exe"),
            AddExtension = true, OverwritePrompt = true
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        if (!library.Entries.Contains(entry)) { Message(T("Katalog se změnil. Zvolte aplikaci znovu.", "The catalog changed. Select the app again.")); return; }
        var file = dialog.FileName;
        var report = new Reporter(this, entry);
        var source = library.LoadedSource;
        Run(T("Stahuji balíček…", "Downloading package…"), async ct =>
        {
            await Task.Run(async () =>
            {
                var tmp = file + "." + Guid.NewGuid().ToString("N") + ".part";
                try
                {
                    report.Stage(T("Stahuji balíček…", "Downloading package…"));
                    await CatalogIO.DownloadAsync(entry.App, source, tmp, report.Stage, ct, report.Download);
                    ct.ThrowIfCancellationRequested();
                    File.Move(tmp, file, true);
                }
                finally { if (File.Exists(tmp)) File.Delete(tmp); }
            }, ct);
            return T($"Ověřeno a uloženo do {file}", $"Verified and saved to {file}");
        }, true);
    }

    void Open(string url)
    {
        var address = CatalogIO.Https(url);
        if (testing || (library.Custom && !Confirm(T($"Otevřít odkaz z vlastního katalogu?\n\n{address.AbsoluteUri}", $"Open this link from a custom catalog?\n\n{address.AbsoluteUri}")))) return;
        Process.Start(new ProcessStartInfo(address.AbsoluteUri) { UseShellExecute = true });
    }
    void Folder(Entry? entry = null)
    {
        if (entry == null && tab == "installed" && results.Count > 0 && results.All(e => e.WindowsApp))
            entry = results[0];
        var path = entry == null ? library.Installer.Root : entry.WindowsApp ?
            WindowsPackage.Require(entry, library.LoadedSource).DirectoryPath : CatalogIO.Inside(library.Installer.Root, entry.App.Id);
        if (entry?.WindowsApp != true) Directory.CreateDirectory(path);
        else if (!Directory.Exists(path)) throw new IOException(T("Chybí složka aplikace.", "The application folder is missing."));
        if (!testing) Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }
    ProcessStartInfo LaunchInfo(Entry e)
    {
        var file = OwnCard(e) ? Environment.ProcessPath : e.WindowsApp ?
            WindowsPackage.Require(e, library.LoadedSource).Executable : library.Installer.Executable(e.App.Id);
        if (!File.Exists(file)) throw new IOException(T("Chybí instalace.", "The installed application is missing."));
        return new ProcessStartInfo(file, e.WindowsApp && e.App.Id == "jirka-launcher" ? "--settings" : "")
            { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(file)! };
    }
    void Launch(Entry e)
    {
        var info = LaunchInfo(e);
        if (!testing) Process.Start(info);
    }
    bool CanAddShortcut(Entry e) => !e.Broken && !Queued(e) && (OwnCard(e) ||
        (e.WindowsApp || e.Portable) && e.Installed != "");

    void AddShortcut(Entry e)
    {
        if (!CanAddShortcut(e) || !library.Entries.Contains(e))
            throw new IOException(T("Otevřete nabídku aplikace znovu.", "Open the app menu again."));
        var info = LaunchInfo(e);
        var desktop = testing ? Path.Combine(library.Root, "test-desktop") :
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        var shared = testing ? "" : Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);
        var created = DesktopShortcut.Create(e.App, info, desktop, shared);
        Message(e.App.DisplayName + " · " + (created
            ? T("Zástupce byl přidán na plochu.", "Desktop shortcut added.")
            : T("Zástupce už na ploše je.", "Desktop shortcut already exists.")));
    }
    void Primary(Entry entry)
    {
        if (!CanAct(entry)) return;
        if (entry==library.StoreUpdate) AskForStoreUpdate(entry);
        else if (OwnCard(entry)) CheckHub();
        else if (entry.Portable || entry.WindowsApp)
        {
            if (entry.Installed != "" && !entry.Update && !entry.Broken) Launch(entry);
            else Install(entry);
        }
        else if (entry.App.Kind == "apk" || entry.Setup) Download(entry);
        else if (entry.App.Kind == "ha-addon" && string.IsNullOrEmpty(entry.App.InstallUrl)) Open(Library.RepositoryAction(entry.App));
        else if (entry.App.Kind != "draft") Open(entry.App.InstallUrl);
    }
}
