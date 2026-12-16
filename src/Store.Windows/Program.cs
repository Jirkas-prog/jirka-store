using System.Diagnostics;
using WorkFlow;

using static Jirka.Store.StoreText;

namespace Jirka.Store.Desktop;

internal static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        try
        {
            if (args is ["--verify-ui", var folder]) return Verification.Run(Path.GetFullPath(folder));
            var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "JirkaStore");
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
            MessageBox.Show(ex.Message, "Jirka Store", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
    }
}

internal sealed partial class StoreWindow : Form
{
    readonly Library library;
    Options Prefs => library.Settings;
    readonly SearchBox search = new() { BorderStyle = BorderStyle.None, AccessibleName = T("Hledat aplikaci", "Search for an app"), MaxLength = 140 };
    readonly VScrollBar scroll = new() { Visible = false, TabStop = false };
    readonly System.Windows.Forms.Timer pulse = new() { Interval = 100 };
    readonly System.Windows.Forms.Timer refresh = new() { Interval = 30 * 60 * 1000 };
    readonly bool testing;
    string tab = "all", selected = "", status = T("Načítám katalog…", "Loading catalog…");
    string? progress;
    CancellationTokenSource? operation;
    bool closing, zoomImage;
    int previousY;
    List<Entry> results = [];
    string searchText => search.Text.Trim();
    Entry? Detail => library.Entries.Find(x => x.App.Id == selected);
    bool Busy => operation != null;

    internal StoreWindow(Library data, bool test = false, Func<bool>? afterUpdate=null)
    {
        testing = test;
        library = data;
        choosing = PickingLanguage || Prefs.Skin == "";
        scroll.AccessibleName = T("Posunout obsah", "Scroll content");
        Style.Window(this, "Jirka Store");
        AutoScaleMode = AutoScaleMode.None;
        using var ico = Library.Resource("store.ico");
        Icon = new Icon(ico);
        MinimumSize = new(850, 560);
        var bounds = Screen.FromPoint(Cursor.Position).WorkingArea;
        ClientSize = new(Math.Min(bounds.Width - 48, (int)(1280 * DeviceDpi / 96f)),
            Math.Min(bounds.Height - 64, (int)(820 * DeviceDpi / 96f)));
        DoubleBuffered = true;
        SetStyle(ControlStyles.ResizeRedraw, true);
        Controls.AddRange([search, scroll]);
        search.Visible = !choosing;
        search.TextChanged += (_, _) => { dockPage = 0; ResetScroll(); UpdateResults(); };
        search.GotFocus += (_, _) => { focusId = ""; Invalidate(); };
        search.LostFocus += (_, _) => Invalidate();
        scroll.ValueChanged += (_, _) => Invalidate();
        pulse.Tick += (_, _) =>
        {
            var latest = Interlocked.Exchange(ref progress, null);
            if (latest != null) Message(latest);
        };
        refresh.Tick += (_, _) => { if (!choosing && !Busy && !zoomImage) Reload(); };
        library.StartOffline();
        status = library.LoadedSource == "embedded" ? T("Přibalený katalog", "Bundled catalog") : T("Uložený katalog", "Saved catalog");
        UpdateResults();
        if (!test) Shown += (_, _) =>
        {
            ActiveControl = null;
            if (afterUpdate!=null)
            {
                Refresh();
                if (!afterUpdate()) { Close(); return; }
                Message(T("Jirka Store byl aktualizován na verzi ", "Jirka Store has been updated to version ")+WindowsUpdate.Version+".");
            }
            if (!choosing) StartUpdates();
        };
        FormClosing += (_, e) =>
        {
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
            DisposeWallpaper();
            dockTip.Dispose();
            foreach (var image in art.Values) image?.Dispose();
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
        results = library.Filter(tab, searchText);
        if (Prefs.Skin == "desk") ApplyDeskOrder();
        dockPage = Math.Clamp(dockPage, 0, Math.Max(0, (results.Count - 1) / PageSize));
        if (selected != "" && Detail == null) { selected = ""; zoomImage = false; }
        search.Visible = !choosing && selected == "" && !zoomImage;
        Invalidate();
    }

    void ResetScroll(int y = 0)
    {
        pendingScroll = y;
        hover = focusId = "";
        Invalidate();
    }
    void Navigate(string target)
    {
        tab = target; zoomImage = false; selected = ""; dockPage = 0;
        ActiveControl = null;
        search.Clear(); ResetScroll(); UpdateResults();
    }
    void ShowEntry(Entry entry)
    {
        previousY = scroll.Value;
        ActiveControl = null;
        selected = entry.App.Id; zoomImage = false; ResetScroll(); UpdateResults();
    }
    void Back()
    {
        if (choosing)
        {
            if (!PickingLanguage && Prefs.Skin != "") { choosing = false; UpdateResults(); ResetScroll(previousY); }
            return;
        }
        if (zoomImage) { zoomImage = false; Invalidate(); return; }
        if (Detail != null) { selected = ""; ResetScroll(previousY); UpdateResults(); }
        else if (search.Text.Length > 0) search.Clear();
        else if (catalogOpen) { catalogOpen = false; Navigate("all"); }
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
        if (!testing && !closing) MessageBox.Show(this, ex.Message, "Jirka Store", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }
    void Act(Action action)
    {
        try { action(); } catch (Exception ex) { Fail(ex); }
    }

    async void Run(string label, Func<CancellationToken, Task<string>> job, bool transfer = false, Action? onSuccess = null)
    {
        if (Busy) { Message(T("Nejprve dokončete nebo zrušte aktuální operaci.", "Finish or cancel the current operation first.")); return; }
        using var cts = new CancellationTokenSource();
        operation = cts; Message(label); pulse.Start();
        bool success=false;
        try { Message(await job(cts.Token)); success=true; }
        catch (OperationCanceledException) when (cts.IsCancellationRequested)
        { Message(T("Operace zrušena. Dokončené instalace zůstaly zachované.", "Operation canceled. Completed installations have been kept.")); }
        catch (Exception ex)
        {
            if (transfer) Fail(ex);
            else Message(T("Stávající katalog zůstal dostupný. ", "Your existing catalog is still available. ") + (ex is OperationCanceledException ? T("Vypršel časový limit.", "The request timed out.") : ex.Message));
        }
        finally
        {
            pulse.Stop(); Interlocked.Exchange(ref progress, null);
            operation = null;
            if (transfer) library.Reread();
            UpdateResults();
            if (closing) BeginInvoke(Close);
        }
        if (success && !closing && !IsDisposed) onSuccess?.Invoke();
    }
    void Reload(string? source = null) =>
        Run(T("Aktualizuji katalog…", "Refreshing catalog…"), ct => library.RefreshAsync(source ?? Prefs.Source, ct, source != null),
            onSuccess:OfferStoreUpdate);

    bool Confirm(string message)
    {
        if (testing) return false;
        using var dialog = new Confirmation(Icon!, message);
        return dialog.ShowDialog(this) == DialogResult.Yes;
    }

    void Install(params Entry[] entries)
    {
        if (Busy || entries.Length == 0) return;
        var list = string.Join(Environment.NewLine, entries.Select(e =>
            $"{e.App.DisplayName}   {e.Version}   ·   {(Uri.TryCreate(e.App.Url, UriKind.Absolute, out var u) ? u.Host : T("z katalogu", "from the catalog"))}"));
        string origin = library.Custom ? T($"\n\nVlastní zdroj\n{library.LoadedSource}\nPokračujte jen u zdroje, kterému důvěřujete.", $"\n\nCustom source\n{library.LoadedSource}\nContinue only if you trust this source.") : "";
        if (!Confirm(T($"Nainstalovat do místní knihovny?\n\n{list}{origin}\n\nPřed aktivací se ověří SHA-256. Aplikace se sama nespustí.", $"Install in your local library?\n\n{list}{origin}\n\nThe SHA-256 checksum will be verified before activation. The app will not start automatically."))) return;
        var source = library.LoadedSource;
        Run(T("Připravuji instalaci…", "Preparing installation…"), async ct =>
        {
            int done = 0;
            foreach (var e in entries)
            {
                ct.ThrowIfCancellationRequested();
                var prefix = $"{done+1}/{entries.Length}   {e.App.DisplayName}   ·   ";
                void Progress(string s) => Interlocked.Exchange(ref progress, prefix + s);
                await Task.Run(() => library.Installer.InstallAsync(e.App, source, Progress, ct), ct);
                done++;
            }
            return done == 1 ? entries[0].App.DisplayName + T(" je připravena ke spuštění.", " is ready to launch.") : T($"Aktualizováno aplikací: {done}.", $"Apps updated: {done}.");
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
        var file = dialog.FileName;
        var source = library.LoadedSource;
        Run(T("Stahuji balíček…", "Downloading package…"), async ct =>
        {
            await Task.Run(async () =>
            {
                var tmp = file + "." + Guid.NewGuid().ToString("N") + ".part";
                try
                {
                    await CatalogIO.DownloadAsync(entry.App, source, tmp, s => Interlocked.Exchange(ref progress, s), ct);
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
    void Folder(string? id = null)
    {
        var path = id == null ? library.Installer.Root : CatalogIO.Inside(library.Installer.Root, id);
        Directory.CreateDirectory(path);
        if (!testing) Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }
    void Launch(Entry e)
    {
        var file = library.Installer.Executable(e.App.Id) ?? throw new IOException(T("Chybí instalace.", "The installed application is missing."));
        if (!testing) Process.Start(new ProcessStartInfo(file) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(file)! });
    }
    void Primary(Entry entry)
    {
        if (entry==library.StoreUpdate) AskForStoreUpdate(entry);
        else if (entry.Portable)
        {
            if (entry.Installed != "" && !entry.Update) Launch(entry);
            else Install(entry);
        }
        else if (entry.App.Kind == "apk" || entry.Setup) Download(entry);
        else if (entry.App.Kind == "ha-addon" && string.IsNullOrEmpty(entry.App.InstallUrl)) Open(Library.RepositoryAction(entry.App));
        else if (entry.App.Kind != "draft") Open(entry.App.InstallUrl);
    }

    void Configure()
    {
        if (Busy) { Message(T("Nastavení bude dostupné po dokončení operace.", "Settings will be available when the current operation finishes.")); return; }
        using var form = new Preferences(Prefs, Icon!);
        if (form.ShowDialog(this) != DialogResult.OK) return;
        ApplySettings(form);
    }

    void ApplySettings(Preferences form)
    {
        var language = form.InterfaceLanguage.SelectedIndex == 0 ? "en" : "cs";
        if (language != Prefs.Language) SetUiLanguage(language);
        Prefs.Dark = form.Night.Checked;
        Prefs.ShowDrafts = form.Drafts.Checked;
        Prefs.Zoom = (int)form.Zoom.Value;
        if (form.Appearance.SelectedIndex != (Prefs.Skin == "desk" ? 1 : 0))
            ApplySkin(form.Appearance.SelectedIndex == 1 ? "desk" : "dock");
        else WriteSettings();
        if (form.Address.Text.Trim() != Prefs.Source) Reload(form.Address.Text);
    }
}
