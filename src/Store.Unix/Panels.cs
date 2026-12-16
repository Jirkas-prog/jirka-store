using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using H = Avalonia.Layout.HorizontalAlignment;
using V = Avalonia.Layout.VerticalAlignment;
using static Jirka.Store.StoreText;

namespace Jirka.Store.Desktop;

internal sealed partial class StoreWindow
{
    Control Welcome()
    {
        var desktop = new Grid { Background = Paint("#F4F4FC") };
        var body = Stack(14); body.MaxWidth = 1000; body.Margin = new(32, 18); body.VerticalAlignment = V.Center;
        var brand = Row(9, StoreMark(37), Text("Jirka Store", 20, Ink, FontWeight.Bold));
        brand.HorizontalAlignment = H.Center; body.Children.Add(brand);
        var title = Text(T("Jak chcete procházet aplikace?", "How would you like to browse apps?"), low ? 26 : 31, Ink, FontWeight.Bold);
        title.HorizontalAlignment = H.Center; body.Children.Add(title);
        var hint = Text(T("Vzhled můžete kdykoli přepnout v nastavení. Oblíbené i knihovna zůstanou stejné.", "Switch layouts anytime in Settings. Your favorites and library will stay the same."), 14, Subtle);
        hint.HorizontalAlignment = H.Center; body.Children.Add(hint);
        var choices = GridOf("*,*", "*");
        choices.Margin = new(0, low ? 3 : 16, 0, 0);
        void Choice(int column, string skin, string name, string detail)
        {
            var pic = LayoutPreview(skin) ?? Picture("dock/tone-0.jpg");
            var preview = Box(new Image { Source = pic, Stretch = Stretch.Uniform, MaxHeight = low ? 203 : 285 }, null, 14, border: Line);
            preview.ClipToBounds = true;
            var caption = GridOf("*,Auto", "*");
            At(caption, Text(name, 20, Ink, FontWeight.Bold)); At(caption, Symbol("next", 18, Violet), 1);
            var contents = Stack(13, preview, caption, Text(detail, 13, Subtle, wrap: true));
            var card = Click(contents, name, () => SetSkin(skin), White, Pale, 23, new(16, 16, 16, 20), Line);
            card.Margin = new(10, 0);
            At(choices, card, column);
        }
        Choice(0, "dock", T("Dok", "Dock"), T("Velké ikony, tři tapety a rychlý přístup k oblíbeným.", "Large icons, three wallpapers and quick access to your favorites."));
        Choice(1, "desk", T("Pracovní stůl", "Workspace"), T("Seznam aplikací s filtry a náhledem vedle sebe.", "An app list with filters and a side-by-side preview."));
        body.Children.Add(choices);
        var language = T("Změnit jazyk", "Change language");
        var change = Click(Text(language, 13, Violet, FontWeight.SemiBold), language,
            () => { choosingLanguage = true; RenderPage(); }, padding: new(12, 6));
        change.HorizontalAlignment = H.Center;
        body.Children.Add(change);
        desktop.Children.Add(body);
        return desktop;
    }

    void Panel(string title, Control body, double width = 590, Action? exit = null)
    {
        back = exit ?? ClosePanel;
        var content = GridOf("*", "Auto,*");
        var heading = GridOf("*,Auto", "*");
        At(heading, Text(title, 18, Ink, FontWeight.Bold));
        At(heading, GlyphButton(T("Zavřít", "Close"), "close", back), 1);
        heading.Margin = new(0, 0, 0, 15);
        At(content, heading);
        At(content, Scroll(body), 0, 1);
        var card = Box(content, White, 24, new(24, 19, 24, 25), Line);
        card.Margin = new(30); card.MaxWidth = width;
        card.VerticalAlignment = V.Center; card.MaxHeight = Math.Max(400, Bounds.Height - 60);
        card.BoxShadow = BoxShadows.Parse("0 15 48 0 #45182048");
        var layer = Box(card, Paint("#9B12142F"));
        layer.PointerPressed += (_, e) => { if (e.Source == layer) back?.Invoke(); };
        main.IsEnabled = false;
        overlay.Content = layer; overlay.IsVisible = true;
        heading.Children[1].Focus();
    }

    void ClosePanel()
    {
        back = null; overlay.Content = null; overlay.IsVisible = false; main.IsEnabled = true;
        if (pendingStore != null) Avalonia.Threading.Dispatcher.UIThread.Post(OfferPendingUpdate);
    }

    void Settings() => Settings(Prefs.Source);

    void Settings(string sourceText)
    {
        var source = new TextBox { Text = sourceText, Watermark = T("HTTPS adresa nebo místní cesta", "HTTPS address or local path"), FontSize = 13 };
        AutomationProperties.SetName(source, T("Zdroj katalogu", "Catalog source"));
        var items = Stack(12, Text(T("Jazyk", "Language"), 15, Ink, FontWeight.Bold),
            LanguageSwitch(source), LineAt(), Text(T("Vzhled aplikace", "Layout"), 15, Ink, FontWeight.Bold));
        var switcher = GridOf("*,*", "*");
        At(switcher, ActionButton(T("Dok", "Dock"), "grid", () => SetSkin("dock"), IsDock)).Margin = new(0, 0, 4, 0);
        At(switcher, ActionButton(T("Pracovní stůl", "Workspace"), "list", () => SetSkin("desk"), !IsDock), 1).Margin = new(4, 0, 0, 0);
        items.Children.Add(switcher);
        void Toggle(string name, bool enabled, Action<bool> update)
        {
            var box = new CheckBox { Content = name, IsChecked = enabled, FontSize = 14 };
            box.IsCheckedChanged += (_, _) => { update(box.IsChecked == true); Save(); page = 0; RenderPage(); };
            items.Children.Add(box);
        }
        Toggle(T("Seřadit aplikace podle názvu", "Sort apps by name"), Prefs.Alphabetical, value => Prefs.Alphabetical = value);
        Toggle(T("Ukázat i připravované projekty", "Show upcoming projects"), Prefs.ShowDrafts, value => Prefs.ShowDrafts = value);
        if (!IsDock) Toggle(T("Kompaktní řádky v seznamu", "Use compact rows in the app list"), Prefs.Compact, value => Prefs.Compact = value);
        items.Children.Add(LineAt());
        items.Children.Add(Text(T("Zdroj katalogu", "Catalog source"), 15, Ink, FontWeight.Bold));
        items.Children.Add(source);
        items.Children.Add(Text(T("Používejte pouze důvěryhodné zdroje. Kontrolní součty souborů dodává správce katalogu.", "Use only trusted sources. The catalog publisher provides the file checksums."), 12, Subtle, wrap: true));
        var buttons = GridOf("Auto,*", "*");
        At(buttons, ActionButton(T("Výchozí", "Default"), "update", () => source.Text = CatalogIO.DesktopSource)).Margin = new(0, 0, 8, 0);
        At(buttons, ActionButton(T("Načíst a uložit", "Load and save"), "check", () => _ = Reload(source.Text ?? "", true), true), 1);
        items.Children.Add(buttons);
        var info = GridOf("*,Auto", "*");
        At(info, Text("Jirka Store " + UnixUpdate.Version, 12, Subtle));
        At(info, Click(Text(T("Licence", "Licenses"), 12, Violet), T("Licence", "Licenses"), () =>
        {
            using var reader = new StreamReader(typeof(StoreWindow).Assembly.GetManifestResourceStream("THIRD-PARTY-NOTICES.txt")
                ?? Library.Resource("dock/NOTICE.txt"));
            Panel(T("Licence", "Licenses"), new SelectableTextBlock { Text = reader.ReadToEnd(), FontSize = 12,
                Foreground = Ink, TextWrapping = TextWrapping.Wrap }, 800, Settings);
        }, padding: new(6)), 1);
        items.Children.Add(info);
        Panel(T("Nastavení", "Settings"), items);
    }

    void OpenCatalog()
    {
        var list = Stack(4);
        var searchAll = new TextBox { Watermark = T("Hledat ve všech aplikacích", "Search all apps"), MaxLength = 100, Margin = new(0, 0, 0, 10) };
        AutomationProperties.SetName(searchAll, searchAll.Watermark);
        void Populate()
        {
            list.Children.Clear();
            foreach (var item in Results("all", searchAll.Text ?? ""))
            {
                var cell = GridOf("Auto,*,Auto", "*");
                At(cell, Logo(item, 38)).Margin = new(0, 0, 12, 0);
                At(cell, Stack(3, Text(item.App.DisplayName, 14, Ink, FontWeight.SemiBold), Text(item.Platform + "   " + item.Version, 12, Subtle)), 1);
                At(cell, Symbol("next", 17, Subtle), 2);
                list.Children.Add(Click(cell, item.App.DisplayName, () => Details(item), Fog, Pale, 10, new(12, 9)));
            }
            if (list.Children.Count == 0) list.Children.Add(Text(T("Žádná aplikace nenalezena.", "No matching apps."), 14, Subtle));
        }
        searchAll.TextChanged += (_, _) => Populate(); Populate();
        Panel(T("Celý katalog", "Full catalog"), Stack(0, searchAll, list), 680);
        searchAll.Focus();
    }

    string PrimaryLabel(Entry e) => IsStoreUpdate(e) ? T("Aktualizovat Store", "Update Store") : HasUpdate(e) ? T("Stáhnout novou verzi", "Download update")
        : e.Portable ? (e.App.Kind == "portable-zip" ? T("Stáhnout ZIP", "Download ZIP") : T("Stáhnout EXE", "Download EXE"))
        : e.App.Id.StartsWith("jirka-store-", StringComparison.Ordinal) && e.App.Kind == "link" ? T("Zobrazit vydání", "View releases")
        : e.App.Kind == "ha-addon" && string.IsNullOrEmpty(e.App.InstallUrl) ? T("Přidat repozitář", "Add repository") : e.Status;

    static bool Downloadable(Entry e) => e.Portable || e.Setup || e.App.Kind == "apk";

    void Primary(Entry item)
    {
        if (item.App.Kind == "draft" || !CheckCurrent(item)) return;
        if (IsStoreUpdate(item)) { AskStoreUpdate(item); return; }
        if (Downloadable(item))
        {
            if (!library.Custom) { _ = Download(item); return; }
            string target = item.App.Url;
            if (!Uri.TryCreate(target, UriKind.Absolute, out _))
                target = Path.IsPathFullyQualified(library.LoadedSource)
                    ? Path.Combine(Path.GetDirectoryName(library.LoadedSource)!, target)
                    : new Uri(new Uri(library.LoadedSource), target).AbsoluteUri;
            ConfirmTarget(item, target, T("Pokračovat ke stažení", "Continue to download"), () => _ = Download(item));
            return;
        }
        Visit(item, item.App.Kind == "ha-addon" && string.IsNullOrEmpty(item.App.InstallUrl)
            ? Library.RepositoryAction(item.App) : item.App.InstallUrl);
    }

    void ConfirmTarget(Entry item, string target, string label, Action accept)
    {
        var actions = GridOf("*,*", "*");
        At(actions, ActionButton(T("Zrušit", "Cancel"), "close", ClosePanel)).Margin = new(0, 0, 5, 0);
        At(actions, ActionButton(label, Downloadable(item) ? "download" : "link", () =>
        {
            if (!CheckCurrent(item)) return;
            ClosePanel();
            accept();
        }, true), 1).Margin = new(5, 0, 0, 0);
        SelectableTextBlock Address(string url) => new() { Text = url, TextWrapping = TextWrapping.Wrap,
            Foreground = Ink, FontSize = 13 };
        Panel(T("Vlastní katalog", "Custom catalog"), Stack(12, Text(item.App.DisplayName, 16, Ink, FontWeight.Bold, true),
            Text(T("Zdroj katalogu", "Catalog source"), 12, Subtle), Address(library.LoadedSource),
            Text(T("Cílová adresa", "Destination"), 12, Subtle), Box(Address(target), Fog, 10, new(12)),
            Text(T("Pokračujte pouze v případě, že zdroji a cílové adrese důvěřujete.", "Continue only if you trust both the catalog source and the destination."), 13, Subtle, wrap: true),
            actions), 575);
    }

    void Visit(Entry item, string url)
    {
        if (!CheckCurrent(item)) return;
        if (library.Custom) ConfirmTarget(item, url, T("Otevřít odkaz", "Open link"), () => OpenLink(url));
        else OpenLink(url);
    }

    Button StoreNotice(Entry item, bool dark)
    {
        var title = T("Nový Store ", "New Store ") + item.Version;
        var button = Click(Row(6, Symbol("update", 15, Violet), Text(title, 12, Violet, FontWeight.Bold)),
            T("Nová verze Jirka Store", "Jirka Store update available"), () => AskStoreUpdate(item), dark ? White : Pale, Paint("#E6E0FF"), 13, new(10, 8));
        ToolTip.SetTip(button, "Jirka Store " + item.Version + T(" · Nabídka aktualizace a restartu", " · Update and restart options"));
        button.VerticalAlignment = V.Center;
        button.HorizontalAlignment = H.Center;
        return button;
    }

    async void OpenLink(string url)
    {
        try
        {
            var uri = CatalogIO.Https(url);
            if (Program.CheckDirectory == null && !await Launcher.LaunchUriAsync(uri))
                Notify(T("Odkaz se nepodařilo otevřít v prohlížeči.", "Could not open the link in your browser."));
        }
        catch (Exception ex) { Notify(T("Odkaz se nepodařilo otevřít. ", "Could not open the link. ") + ex.Message); }
    }

    void Details(Entry item) => Panel(T("Podrobnosti", "App details"), Information(item, true), 665);

    Control Information(Entry item, bool full)
    {
        var app = item.App;
        bool liked = Prefs.Favorites.Contains(app.Id);
        var header = GridOf("Auto,*", "*");
        At(header, Logo(item, narrow && !full ? 48 : 63)).Margin = new(0, 0, 14, 0);
        At(header, Stack(7, Text(app.DisplayName, narrow && !full ? 17 : 20, Ink, FontWeight.Bold, true),
            Row(7, Symbol(app.Category, 15, Subtle), Text(item.Platform, 13, Subtle))), 1).VerticalAlignment = V.Center;
        var lines = Stack(17, header);
        if (IsStoreUpdate(item))
            lines.Children.Add(Box(Text(T($"Aktualizace obchodu z verze {UnixUpdate.Version} na {item.App.Version}. Po potvrzení se aplikace restartuje.",
                $"Update Jirka Store from {UnixUpdate.Version} to {item.App.Version}. The app will restart after you confirm."),
                13, Violet, FontWeight.SemiBold, true), Pale, 10, new(12)));
        else if (HasUpdate(item))
        {
            var saved = DownloadIndex[DownloadKey(item)];
            lines.Children.Add(Box(Stack(4, Text($"v{saved.Version}  →  {item.Version}", 14, Violet, FontWeight.Bold),
                Text(T("Nová verze se uloží zvlášť. Původní soubor zůstane zachovaný.", "The new version will be saved separately. Your original file will be kept."), 12, Ink, wrap: true)),
                Pale, 10, new(12)));
        }
        var actions = GridOf("*,Auto", "*");
        var primary = ActionButton(PrimaryLabel(item), IsStoreUpdate(item) ? "update" : Downloadable(item) ? "download" : "link", () => Primary(item), true);
        primary.IsEnabled = app.Kind != "draft";
        At(actions, primary);
        var pin = GlyphButton(liked ? T("Odebrat z oblíbených", "Remove from favorites") : T("Přidat do oblíbených", "Add to favorites"), liked ? "liked" : "heart", () => Favorite(item),
            color: liked ? Violet : Subtle, size: 20);
        At(actions, Box(pin, White, 10, new(2), Line), 1).Margin = new(8, 0, 0, 0);
        lines.Children.Add(actions);
        if (app.Kind == "ha-addon" && !string.IsNullOrEmpty(app.InstallUrl))
            lines.Children.Add(ActionButton(T("Přidat repozitář", "Add repository"), "plus", () => Visit(item, Library.RepositoryAction(app))));
        if (app.Kind == "ha-addon")
            lines.Children.Add(Text(T("Instalaci a aktualizace doplňku spravuje Home Assistant.", "Home Assistant manages installation and updates for this add-on."), 12.5, Subtle, wrap: true));
        if (Screenshot(item) is { } shot)
        {
            var pic = new Image { Source = shot, Stretch = Stretch.Uniform, MaxHeight = full ? 285 : 230 };
            var zoom = Click(pic, T("Zvětšit náhled", "Enlarge preview"), () =>
            {
                Panel(app.DisplayName, new Image { Source = shot, Stretch = Stretch.Uniform, MaxHeight = Math.Max(300, Bounds.Height - 175) },
                    Math.Max(600, Bounds.Width - 72), full ? () => Details(item) : ClosePanel);
            }, Fog, Pale, 12, stroke: Line);
            zoom.ClipToBounds = true; zoom.CornerRadius = new(12);
            lines.Children.Add(zoom);
        }
        var copy = Text(app.DisplayDescription, 14, Subtle, wrap: true); copy.LineHeight = 22;
        lines.Children.Add(Stack(9, Text(T("O aplikaci", "About this app"), 15, Ink, FontWeight.Bold), copy));
        if (Downloadable(item))
            lines.Children.Add(Text(T($"Soubor pro {item.Platform} uložíme po ověření SHA-256. Na tomto počítači se nespustí.",
                $"The {item.Platform} file will be saved after SHA-256 verification. It won’t run on this computer."), 12.5, Subtle, wrap: true));
        lines.Children.Add(LineAt());
        void Fact(string title, string value)
        {
            if (value.Length == 0) return;
            var pair = GridOf("Auto,*", "*");
            At(pair, Text(title, 12, Subtle)).Margin = new(0, 0, 10, 0);
            At(pair, Text(value, 12.5, Ink, FontWeight.SemiBold), 1).TextAlignment = TextAlignment.Right;
            lines.Children.Add(pair);
        }
        Fact(T("Verze", "Version"), item.Version.TrimStart('v')); Fact(T("Distribuce", "Distribution"), item.Type);
        if (Downloaded(item))
        {
            var saved = DownloadIndex[DownloadKey(item)];
            Fact(T("V knihovně", "In your library"), saved.Version);
            lines.Children.Add(ActionButton(T("Otevřít složku", "Open folder"), "folder", async () =>
            {
                try
                {
                    if (Program.CheckDirectory == null && !await Launcher.LaunchDirectoryInfoAsync(new DirectoryInfo(Path.GetDirectoryName(saved.Path)!)))
                        Notify(T("Složku se nepodařilo otevřít.", "Could not open the folder."));
                }
                catch (Exception ex) { Notify(T("Složka není dostupná. ", "The folder is unavailable. ") + ex.Message); }
            }));
        }
        if (full && Downloadable(item))
            lines.Children.Add(new SelectableTextBlock { Text = "SHA-256  " + app.Sha256, FontSize = 11.5, Foreground = Subtle,
                TextWrapping = TextWrapping.Wrap });
        if (full && !string.IsNullOrWhiteSpace(app.Repository))
            lines.Children.Add(ActionButton(T("Otevřít projekt", "Open project"), "link", () => Visit(item, app.Repository)));
        if (!full) lines.Children.Add(Click(Row(8, Text(T("Zobrazit podrobnosti", "View details"), 13, Violet, FontWeight.SemiBold),
            Symbol("next", 15, Violet)), T("Zobrazit podrobnosti", "View details"), () => Details(item), padding: new(0, 8)));
        return lines;
    }
}
