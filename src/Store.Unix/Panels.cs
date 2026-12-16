using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using H = Avalonia.Layout.HorizontalAlignment;
using V = Avalonia.Layout.VerticalAlignment;

namespace Jirka.Store.Desktop;

internal sealed partial class StoreWindow
{
    Control Welcome()
    {
        var desktop = new Grid { Background = Paint("#F4F4FC") };
        var body = Stack(14); body.MaxWidth = 1000; body.Margin = new(32, 18); body.VerticalAlignment = V.Center;
        var brand = Row(9, Box(Symbol("bag", 23, White), Violet, 11, new(7)), Text("Jirka Store", 20, Ink, FontWeight.Bold));
        brand.HorizontalAlignment = H.Center; body.Children.Add(brand);
        var title = Text("Jak chcete procházet aplikace?", low ? 26 : 31, Ink, FontWeight.Bold);
        title.HorizontalAlignment = H.Center; body.Children.Add(title);
        var hint = Text("Vzhled můžete kdykoli přepnout v nastavení. Oblíbené i knihovna zůstanou stejné.", 14, Subtle);
        hint.HorizontalAlignment = H.Center; body.Children.Add(hint);
        var choices = GridOf("*,*", "*");
        choices.Margin = new(0, low ? 3 : 16, 0, 0);
        void Choice(int column, string skin, string name, string detail)
        {
            var pic = Picture("dock/preview-" + skin + ".jpg") ?? Picture("dock/tone-0.jpg");
            var preview = Box(new Image { Source = pic, Stretch = Stretch.Uniform, MaxHeight = low ? 203 : 285 }, null, 14, border: Line);
            preview.ClipToBounds = true;
            var caption = GridOf("*,Auto", "*");
            At(caption, Text(name, 20, Ink, FontWeight.Bold)); At(caption, Symbol("next", 18, Violet), 1);
            var contents = Stack(13, preview, caption, Text(detail, 13, Subtle, wrap: true));
            var card = Click(contents, name, () => SetSkin(skin), White, Pale, 23, new(16, 16, 16, 20), Line);
            card.Margin = new(10, 0);
            At(choices, card, column);
        }
        Choice(0, "dock", "Dok", "Velké ikony, tři tapety a rychlý přístup k oblíbeným.");
        Choice(1, "desk", "Pracovní stůl", "Seznam aplikací s filtry a náhledem vedle sebe.");
        body.Children.Add(choices); desktop.Children.Add(body);
        return desktop;
    }

    void Panel(string title, Control body, double width = 590, Action? exit = null)
    {
        back = exit ?? ClosePanel;
        var content = GridOf("*", "Auto,*");
        var heading = GridOf("*,Auto", "*");
        At(heading, Text(title, 18, Ink, FontWeight.Bold));
        At(heading, GlyphButton("Zavřít", "close", back), 1);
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

    void Settings()
    {
        var items = Stack(14, Text("Vzhled aplikace", 15, Ink, FontWeight.Bold));
        var switcher = GridOf("*,*", "*");
        At(switcher, ActionButton("Dok", "grid", () => SetSkin("dock"), IsDock)).Margin = new(0, 0, 4, 0);
        At(switcher, ActionButton("Pracovní stůl", "list", () => SetSkin("desk"), !IsDock), 1).Margin = new(4, 0, 0, 0);
        items.Children.Add(switcher);
        void Toggle(string name, bool enabled, Action<bool> update)
        {
            var box = new CheckBox { Content = name, IsChecked = enabled, FontSize = 14 };
            box.IsCheckedChanged += (_, _) => { update(box.IsChecked == true); Save(); page = 0; RenderPage(); };
            items.Children.Add(box);
        }
        Toggle("Seřadit aplikace podle názvu", Prefs.Alphabetical, value => Prefs.Alphabetical = value);
        Toggle("Ukázat i připravované projekty", Prefs.ShowDrafts, value => Prefs.ShowDrafts = value);
        if (!IsDock) Toggle("Kompaktní řádky v seznamu", Prefs.Compact, value => Prefs.Compact = value);
        items.Children.Add(LineAt());
        items.Children.Add(Text("Zdroj katalogu", 15, Ink, FontWeight.Bold));
        var source = new TextBox { Text = Prefs.Source, Watermark = "HTTPS adresa nebo místní cesta", FontSize = 13 };
        items.Children.Add(source);
        items.Children.Add(Text("Používejte pouze důvěryhodné zdroje. Kontrolní součty souborů dodává správce katalogu.", 12, Subtle, wrap: true));
        var buttons = GridOf("Auto,*", "*");
        At(buttons, ActionButton("Výchozí", "update", () => source.Text = CatalogIO.DesktopSource)).Margin = new(0, 0, 8, 0);
        At(buttons, ActionButton("Načíst a uložit", "check", () => _ = Reload(source.Text ?? "", true), true), 1);
        items.Children.Add(buttons);
        var info = GridOf("*,Auto", "*");
        At(info, Text("Jirka Store " + UnixUpdate.Version, 12, Subtle));
        At(info, Click(Text("Licence", 12, Violet), "Licence", () =>
        {
            using var reader = new StreamReader(typeof(StoreWindow).Assembly.GetManifestResourceStream("THIRD-PARTY-NOTICES.txt")
                ?? Library.Resource("dock/NOTICE.txt"));
            Panel("Licence", new SelectableTextBlock { Text = reader.ReadToEnd(), FontSize = 12,
                Foreground = Ink, TextWrapping = TextWrapping.Wrap }, 800, Settings);
        }, padding: new(6)), 1);
        items.Children.Add(info);
        Panel("Nastavení", items);
    }

    void OpenCatalog()
    {
        var list = Stack(4);
        var searchAll = new TextBox { Watermark = "Hledat ve všech aplikacích", MaxLength = 100, Margin = new(0, 0, 0, 10) };
        void Populate()
        {
            list.Children.Clear();
            foreach (var item in Results("all", searchAll.Text ?? ""))
            {
                var cell = GridOf("Auto,*,Auto", "*");
                At(cell, Logo(item, 38)).Margin = new(0, 0, 12, 0);
                At(cell, Stack(3, Text(item.App.Name, 14, Ink, FontWeight.SemiBold), Text(item.Platform + "   " + item.Version, 12, Subtle)), 1);
                At(cell, Symbol("next", 17, Subtle), 2);
                list.Children.Add(Click(cell, item.App.Name, () => Details(item), Fog, Pale, 10, new(12, 9)));
            }
            if (list.Children.Count == 0) list.Children.Add(Text("Žádná aplikace nenalezena.", 14, Subtle));
        }
        searchAll.TextChanged += (_, _) => Populate(); Populate();
        Panel("Celý katalog", Stack(0, searchAll, list), 680);
        searchAll.Focus();
    }

    string PrimaryLabel(Entry e) => IsStoreUpdate(e) ? "Aktualizovat Store" : HasUpdate(e) ? "Stáhnout novou verzi"
        : e.Portable ? (e.App.Kind == "portable-zip" ? "Stáhnout ZIP" : "Stáhnout EXE")
        : e.App.Id.StartsWith("jirka-store-", StringComparison.Ordinal) && e.App.Kind == "link" ? "Zobrazit vydání"
        : e.App.Kind == "ha-addon" && string.IsNullOrEmpty(e.App.InstallUrl) ? "Přidat repozitář" : e.Status;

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
            ConfirmTarget(item, target, "Pokračovat ke stažení", () => _ = Download(item));
            return;
        }
        Visit(item, item.App.Kind == "ha-addon" && string.IsNullOrEmpty(item.App.InstallUrl)
            ? Library.RepositoryAction(item.App) : item.App.InstallUrl);
    }

    void ConfirmTarget(Entry item, string target, string label, Action accept)
    {
        var actions = GridOf("*,*", "*");
        At(actions, ActionButton("Zrušit", "close", ClosePanel)).Margin = new(0, 0, 5, 0);
        At(actions, ActionButton(label, Downloadable(item) ? "download" : "link", () =>
        {
            if (!CheckCurrent(item)) return;
            ClosePanel();
            accept();
        }, true), 1).Margin = new(5, 0, 0, 0);
        SelectableTextBlock Address(string url) => new() { Text = url, TextWrapping = TextWrapping.Wrap,
            Foreground = Ink, FontSize = 13 };
        Panel("Vlastní katalog", Stack(12, Text(item.App.Name, 16, Ink, FontWeight.Bold, true),
            Text("Zdroj katalogu", 12, Subtle), Address(library.LoadedSource),
            Text("Cílová adresa", 12, Subtle), Box(Address(target), Fog, 10, new(12)),
            Text("Pokračujte pouze v případě, že zdroji a cílové adrese důvěřujete.", 13, Subtle, wrap: true),
            actions), 575);
    }

    void Visit(Entry item, string url)
    {
        if (!CheckCurrent(item)) return;
        if (library.Custom) ConfirmTarget(item, url, "Otevřít odkaz", () => OpenLink(url));
        else OpenLink(url);
    }

    Button StoreNotice(Entry item, bool dark)
    {
        var title = "Nový Store " + item.Version;
        var button = Click(Row(6, Symbol("update", 15, Violet), Text(title, 12, Violet, FontWeight.Bold)),
            "Nová verze Jirka Store", () => AskStoreUpdate(item), dark ? White : Pale, Paint("#E6E0FF"), 13, new(10, 8));
        ToolTip.SetTip(button, "Jirka Store " + item.Version + " · Nabídka aktualizace a restartu");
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
                Notify("Odkaz se nepodařilo otevřít v prohlížeči.");
        }
        catch (Exception ex) { Notify("Odkaz se nepodařilo otevřít. " + ex.Message); }
    }

    void Details(Entry item) => Panel("Podrobnosti", Information(item, true), 665);

    Control Information(Entry item, bool full)
    {
        var app = item.App;
        bool liked = Prefs.Favorites.Contains(app.Id);
        var header = GridOf("Auto,*", "*");
        At(header, Logo(item, narrow && !full ? 48 : 63)).Margin = new(0, 0, 14, 0);
        At(header, Stack(7, Text(app.Name, narrow && !full ? 17 : 20, Ink, FontWeight.Bold, true),
            Row(7, Symbol(app.Category, 15, Subtle), Text(item.Platform, 13, Subtle))), 1).VerticalAlignment = V.Center;
        var lines = Stack(17, header);
        if (IsStoreUpdate(item))
            lines.Children.Add(Box(Text($"Aktualizace obchodu z verze {UnixUpdate.Version} na {item.App.Version}. Po potvrzení se aplikace restartuje.",
                13, Violet, FontWeight.SemiBold, true), Pale, 10, new(12)));
        else if (HasUpdate(item))
        {
            var saved = DownloadIndex[DownloadKey(item)];
            lines.Children.Add(Box(Stack(4, Text($"v{saved.Version}  →  {item.Version}", 14, Violet, FontWeight.Bold),
                Text("Nová verze se uloží zvlášť. Původní soubor zůstane zachovaný.", 12, Ink, wrap: true)),
                Pale, 10, new(12)));
        }
        var actions = GridOf("*,Auto", "*");
        var primary = ActionButton(PrimaryLabel(item), IsStoreUpdate(item) ? "update" : Downloadable(item) ? "download" : "link", () => Primary(item), true);
        primary.IsEnabled = app.Kind != "draft";
        At(actions, primary);
        var pin = GlyphButton(liked ? "Odebrat z oblíbených" : "Přidat do oblíbených", liked ? "liked" : "heart", () => Favorite(item),
            color: liked ? Violet : Subtle, size: 20);
        At(actions, Box(pin, White, 10, new(2), Line), 1).Margin = new(8, 0, 0, 0);
        lines.Children.Add(actions);
        if (app.Kind == "ha-addon" && !string.IsNullOrEmpty(app.InstallUrl))
            lines.Children.Add(ActionButton("Přidat repozitář", "plus", () => Visit(item, Library.RepositoryAction(app))));
        if (app.Kind == "ha-addon")
            lines.Children.Add(Text("Instalaci a aktualizace doplňku spravuje Home Assistant.", 12.5, Subtle, wrap: true));
        if (Screenshot(item) is { } shot)
        {
            var pic = new Image { Source = shot, Stretch = Stretch.Uniform, MaxHeight = full ? 285 : 230 };
            var zoom = Click(pic, "Zvětšit náhled", () =>
            {
                Panel(app.Name, new Image { Source = shot, Stretch = Stretch.Uniform, MaxHeight = Math.Max(300, Bounds.Height - 175) },
                    Math.Max(600, Bounds.Width - 72), full ? () => Details(item) : ClosePanel);
            }, Fog, Pale, 12, stroke: Line);
            zoom.ClipToBounds = true; zoom.CornerRadius = new(12);
            lines.Children.Add(zoom);
        }
        var copy = Text(app.Description, 14, Subtle, wrap: true); copy.LineHeight = 22;
        lines.Children.Add(Stack(9, Text("O aplikaci", 15, Ink, FontWeight.Bold), copy));
        if (Downloadable(item))
            lines.Children.Add(Text($"Soubor pro {item.Platform} uložíme po ověření SHA-256. Na tomto počítači se nespustí.", 12.5, Subtle, wrap: true));
        lines.Children.Add(LineAt());
        void Fact(string title, string value)
        {
            if (value.Length == 0) return;
            var pair = GridOf("Auto,*", "*");
            At(pair, Text(title, 12, Subtle)).Margin = new(0, 0, 10, 0);
            At(pair, Text(value, 12.5, Ink, FontWeight.SemiBold), 1).TextAlignment = TextAlignment.Right;
            lines.Children.Add(pair);
        }
        Fact("Verze", item.Version.TrimStart('v')); Fact("Distribuce", item.Type);
        if (Downloaded(item))
        {
            var saved = DownloadIndex[DownloadKey(item)];
            Fact("V knihovně", saved.Version);
            lines.Children.Add(ActionButton("Otevřít složku", "folder", async () =>
            {
                try
                {
                    if (Program.CheckDirectory == null && !await Launcher.LaunchDirectoryInfoAsync(new DirectoryInfo(Path.GetDirectoryName(saved.Path)!)))
                        Notify("Složku se nepodařilo otevřít.");
                }
                catch (Exception ex) { Notify("Složka není dostupná. " + ex.Message); }
            }));
        }
        if (full && Downloadable(item))
            lines.Children.Add(new SelectableTextBlock { Text = "SHA-256  " + app.Sha256, FontSize = 11.5, Foreground = Subtle,
                TextWrapping = TextWrapping.Wrap });
        if (full && !string.IsNullOrWhiteSpace(app.Repository))
            lines.Children.Add(ActionButton("Otevřít projekt", "link", () => Visit(item, app.Repository)));
        if (!full) lines.Children.Add(Click(Row(8, Text("Zobrazit podrobnosti", 13, Violet, FontWeight.SemiBold),
            Symbol("next", 15, Violet)), "Zobrazit podrobnosti", () => Details(item), padding: new(0, 8)));
        return lines;
    }
}
