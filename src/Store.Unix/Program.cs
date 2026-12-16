using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using static Jirka.Store.StoreText;

namespace Jirka.Store.Desktop;

internal sealed class Program : Application
{
    internal static string? CheckDirectory;
    [STAThread]
    public static int Main(string[] args)
    {
        if (args.FirstOrDefault() is "--verify-ui" or "--verify")
        {
            if (args.Length != 2 || Directory.Exists(args[1]) || File.Exists(args[1]))
                throw new ArgumentException(T("Pro kontrolu zadejte cestu k nové testovací složce.", "Specify a new test directory for verification."));
            CheckDirectory = Directory.CreateDirectory(args[1]).FullName;
        }
        var builder = AppBuilder.Configure<Program>().WithInterFont();
        if (CheckDirectory == null) builder.UsePlatformDetect();
        else builder.UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
        return builder.StartWithClassicDesktopLifetime(args);
    }

    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
        RequestedThemeVariant = ThemeVariant.Light;
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime life)
        {
            var root = CheckDirectory ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "JirkaStore");
            var library = new Library(root, CheckDirectory != null);
            library.StartOffline();
            life.MainWindow = new StoreWindow(library);
        }
        base.OnFrameworkInitializationCompleted();
    }
}

internal sealed partial class StoreWindow : Window
{
    readonly Library library;
    Options Prefs => library.Settings;
    bool IsDock => Prefs.Skin == "dock";
    readonly Grid stage = new();
    readonly ContentControl main = Surface();
    readonly ContentControl overlay = Surface();
    readonly ContentControl toast = Surface();
    readonly Dictionary<string, Bitmap> images = new(StringComparer.Ordinal);
    readonly CancellationTokenSource lifetime = new();
    readonly DispatcherTimer clock = new() { Interval = TimeSpan.FromMinutes(30) };
    readonly DispatcherTimer messageTimer = new() { Interval = TimeSpan.FromSeconds(4) };
    readonly DispatcherTimer resizeTimer = new() { Interval = TimeSpan.FromMilliseconds(90) };
    static (string Key, string Label)[] Platforms =>
        [("pc", "Windows"), ("linux", "Linux"), ("macos", "macOS"), ("homeassistant", "Home Assistant"),
         ("android", "Android"), ("esp32", "ESP32"), ("web", "Web"), ("other", T("Ostatní", "Other"))];
    IEnumerable<(string Key, string Label)> Categories => Platforms.Where(p => library.Entries.Any(e => e.App.Category == p.Key));
    string category = "all", query = "";
    string? selection;
    int page;
    TextBox? search;
    bool refreshing, changingSource, narrow, low;
    Action? back;
    CancellationTokenSource? transfer;

    public StoreWindow(Library library)
    {
        this.library = library;
        Title = "Jirka Store";
        Width = 1280; Height = 800; MinWidth = 820; MinHeight = 600;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = White;
        using (var stream = Library.Resource("icon/jirka-store-windows.png")) Icon = new WindowIcon(stream);
        Content = stage;
        stage.Children.Add(main);
        stage.Children.Add(overlay);
        stage.Children.Add(toast);
        toast.IsHitTestVisible = false;
        overlay.IsVisible = false;
        messageTimer.Tick += (_, _) => { messageTimer.Stop(); toast.Content = null; };
        clock.Tick += (_, _) => _ = Reload();
        resizeTimer.Tick += (_, _) =>
        {
            resizeTimer.Stop();
            if (narrow != (Bounds.Width < 1050) || low != (Bounds.Height < 730)) RenderPage();
        };
        SizeChanged += (_, _) => { resizeTimer.Stop(); resizeTimer.Start(); };
        AddHandler(KeyDownEvent, OnKey, RoutingStrategies.Tunnel);
        Closing += (_, args) =>
        {
            if (transfer == null) return;
            args.Cancel = true;
            if (!committingUpdate) transfer.Cancel();
        };
        Closed += (_, _) =>
        {
            lifetime.Cancel();
            clock.Stop(); messageTimer.Stop(); resizeTimer.Stop();
            foreach (var b in images.Values) b.Dispose();
        };
        Opened += async (_, _) =>
        {
            RenderPage();
            if (Restart.TakeNonce() is { } nonce)
            {
                stage.IsEnabled = false;
                await Dispatcher.UIThread.InvokeAsync(UpdateLayout, DispatcherPriority.Background);
                bool ready = await Restart.NotifyReady(nonce);
                if (!ready || Program.CheckDirectory != null)
                {
                    ((IClassicDesktopStyleApplicationLifetime)Application.Current!.ApplicationLifetime!).Shutdown(ready ? 0 : 1);
                    return;
                }
                stage.IsEnabled = true;
            }
            if (Program.CheckDirectory is { } folder) Dispatcher.UIThread.Post(() => _ = Verify(folder));
            else if (!NeedsLanguage) StartRefresh();
        };
    }

    void RenderPage()
    {
        narrow = Bounds.Width < 1050;
        low = Bounds.Height < 730;
        var focused = search?.IsFocused == true && !overlay.IsVisible;
        int cursor = search?.CaretIndex ?? 0;
        search = null;
        main.Content = NeedsLanguage ? LanguagePage() :
            Prefs.Skin switch { "dock" => Dock(), "desk" => Desk(), _ => Welcome() };
        if (focused && search != null)
        {
            search.Focus();
            search.CaretIndex = Math.Min(query.Length, cursor);
        }
    }

    void SelectCategory(string tab)
    {
        category = tab; query = ""; page = 0; selection = null;
        RenderPage();
    }

    List<Entry> Results(string? tab = null, string? text = null)
    {
        var key = tab ?? category;
        var entries = library.Filter(key is "downloads" or "updates" ? "all" : key, text ?? query);
        return key switch
        {
            "downloads" => entries.Where(Downloaded).ToList(),
            "updates" => entries.Where(e => IsStoreUpdate(e) || HasUpdate(e)).ToList(),
            _ => entries
        };
    }

    void Favorite(Entry item)
    {
        var id = item.App.Id;
        if (!Prefs.Favorites.Add(id)) Prefs.Favorites.Remove(id);
        Save();
        RenderPage();
        if (overlay.IsVisible) Details(item);
    }

    void Save()
    {
        try { library.Save(); }
        catch (Exception ex) { Notify(T("Volby nelze uložit. ", "Could not save your preferences. ") + ex.Message); }
    }

    void SetSkin(string style)
    {
        Prefs.Skin = style;
        Save();
        ClosePanel();
        RenderPage();
        OfferPendingUpdate();
    }

    async Task Reload(string? source = null, bool announce = false)
    {
        if (NeedsLanguage) return;
        if (refreshing || committingUpdate) { if (announce) Notify(T("Aktualizace už probíhá.", "An update is already in progress.")); return; }
        if (source == null && (transfer != null || overlay.IsVisible)) return;
        changingSource = source != null;
        if (changingSource) transfer?.Cancel();
        refreshing = true;
        try
        {
            var result = await library.RefreshAsync(source ?? Prefs.Source, lifetime.Token, source != null);
            pendingStore = library.LiveOfficialRefresh ? library.StoreUpdate : null;
            if (source != null) { ClosePanel(); category = "all"; query = ""; selection = null; }
            page = 0;
            RenderPage();
            int updates = Results("updates", "").Count;
            if (announce) Notify(updates == 0 ? result : result + T($" · K aktualizaci {updates}", $" · Updates: {updates}"));
        }
        catch (Exception ex) when (!lifetime.IsCancellationRequested)
        {
            Notify(announce ? T("Katalog se nepodařilo načíst. ", "Could not load the catalog. ") + ex.Message : T("Offline · Používáte uložený katalog.", "Offline · Using the saved catalog."));
        }
        catch (OperationCanceledException) { }
        finally { refreshing = changingSource = false; OfferPendingUpdate(); }
    }

    // A detail, confirmation or file picker can outlive the catalog it was opened from.
    bool IsCurrent(Entry item) => !changingSource && !lifetime.IsCancellationRequested &&
        library.Entries.Any(e => ReferenceEquals(e, item));

    bool CheckCurrent(Entry item)
    {
        if (IsCurrent(item)) return true;
        ClosePanel();
        Notify(T("Katalog se změnil. Vyberte aplikaci znovu.", "The catalog has changed. Select the app again."));
        return false;
    }

    void OnKey(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            if (committingUpdate) { e.Handled = true; return; }
            if (transfer != null) transfer.Cancel();
            else if (back != null) back();
            else if (query != "" && search != null) search.Text = "";
            else if (category != "all") SelectCategory("all");
            e.Handled = true;
            return;
        }
        if (overlay.IsVisible || search == null) return;
        if (e.Key == Key.K && (e.KeyModifiers & (KeyModifiers.Meta | KeyModifiers.Control)) != 0)
        { search.Focus(); search.SelectAll(); }
        else if (e.Key == Key.F5) _ = Reload(announce: true);
        else if (e.Key == Key.Enter && search.IsFocused)
        {
            if (Results().FirstOrDefault() is { } first) Details(first);
        }
        else if (!search.IsFocused && IsDock && e.Key is Key.Left or Key.Right)
            Turn(e.Key == Key.Right ? 1 : -1);
        else if (!search.IsFocused && !IsDock && e.Key is Key.Up or Key.Down)
        {
            var list = Results();
            if (list.Count == 0) return;
            int index = Math.Clamp(list.FindIndex(i => i.App.Id == selection) + (e.Key == Key.Down ? 1 : -1), 0, list.Count - 1);
            selection = list[index].App.Id;
            PopulateDesk(true);
        }
        else return;
        e.Handled = true;
    }
}
