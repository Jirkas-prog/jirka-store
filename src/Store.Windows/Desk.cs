using System.Drawing.Drawing2D;
using System.Globalization;

namespace Jirka.Store.Desktop;

internal sealed partial class StoreWindow
{
    string deskSelection = "";
    bool deskTree = true;
    int deskRowHeight, deskViewportHeight, deskExtraOrder;
    bool revealDeskSelection;
    static readonly string[] DeskOrders = ["Výchozí řazení", "Název A–Z", "Platforma", "Verze sestupně"];
    static readonly StringComparer CzechNames = StringComparer.Create(CultureInfo.GetCultureInfo("cs-CZ"), true);
    int DeskOrderMode => Prefs.Alphabetical ? 1 : deskExtraOrder;
    Color DeskPurple => Prefs.Dark ? C("B8A7FF") : C("6242CC");
    Color DeskSelected => Prefs.Dark ? C("393254") : C("F0EDFF");

    // Sort only when the catalog or filters change. Selection is always an ID,
    // so refreshing, sorting and filtering never point at a different package.
    void ApplyDeskOrder()
    {
        if (DeskOrderMode == 2)
            results = results.OrderBy(e => e.Platform, CzechNames).ThenBy(e => e.App.Name, CzechNames).ToList();
        if (DeskOrderMode == 3)
            results = results.OrderByDescending(e => CatalogIO.ParseVersion(e.App.Version)).ToList();
        if (!results.Any(e => e.App.Id == deskSelection))
            deskSelection = results.FirstOrDefault()?.App.Id ?? "";
        if (pendingScroll == 0) revealDeskSelection = true;
    }

    void DeskOrder(int mode)
    {
        Prefs.Alphabetical = mode == 1;
        deskExtraOrder = mode is 2 or 3 ? mode : 0;
        ResetScroll();
        WriteSettings();
        DeskMove(0);
    }

    void DeskOrderMenu(Rectangle anchor)
    {
        var menu = new ContextMenuStrip { ShowImageMargin = false, ShowCheckMargin = true };
        for (int i = 0; i < DeskOrders.Length; i++)
        {
            int value = i;
            var option = new ToolStripMenuItem(DeskOrders[i]) { Checked = i == DeskOrderMode };
            option.Click += (_, _) => Act(() => DeskOrder(value));
            menu.Items.Add(option);
        }
        menu.Closed += (_, _) => menu.Dispose();
        menu.Show(this, new Point((int)(anchor.X * scale), (int)((anchor.Bottom + 3) * scale)));
    }

    void DeskMove(int delta)
    {
        if (results.Count == 0) return;
        int index = Math.Max(0, results.FindIndex(e => e.App.Id == deskSelection));
        index = (int)Math.Clamp((long)index + delta, 0, results.Count - 1);
        deskSelection = results[index].App.Id;
        revealDeskSelection = true;
        focusId = hover = "";
        Invalidate();
    }

    void DrawDesk()
    {
        int side = width <= 980 ? 182 : width <= 1120 ? 195 : width <= 1250 ? 208 : Math.Clamp(width * 174 / 1000, 222, 282);
        int right = width <= 980 ? 296 : width <= 1120 ? 316 : width <= 1250 ? 338 : Math.Clamp(width * 301 / 1000, 355, 505);
        int top = height < 680 ? 62 : width <= 1120 ? 69 : Math.Clamp(height * 85 / 1000, 72, 86);
        var middle = new Rectangle(side, top, width - side - right, height - top);
        int inset = width <= 980 ? 13 : width <= 1120 ? 15 : width <= 1250 ? 17 : Math.Clamp(width * 18 / 1000, 16, 32);
        var entry = results.Find(e => e.App.Id == deskSelection) ?? results.FirstOrDefault();
        deskSelection = entry?.App.Id ?? "";

        g.Clear(Panel);
        DeskHeader(middle, inset);
        DeskSidebar(side, top);
        DeskList(middle, inset);
        DeskInspector(entry, new(middle.Right, top, right, height - top));
        Rule(Line, 0, top, width, top);
        Rule(Line, side, top, side, height);
        Rule(Line, middle.Right, top, middle.Right, height);
    }

    void DeskHeader(Rectangle body, int inset)
    {
        int h = body.Top, mid = h / 2, x = width <= 1250 ? 19 : Math.Min(34, width / 50);
        Hotspot("deskHome", "Jirka Store · všechny aplikace", new(x, mid - 24, body.Left - x - 5, 48), () => Navigate("all"));
        Box(new(x, mid - 16, 32, 32), C("6B50DB"), 10);
        for (int i = 2; i >= 0; i--)
        {
            int y = mid - 9 + i * 5;
            Shape(i == 2 ? C("B9A2FF") : i == 1 ? C("DECEFF") : Color.White,
                new(x + 6, y + 5), new(x + 16, y), new(x + 26, y + 5), new(x + 16, y + 10));
        }
        Label("Jirka Store", new(x + 40, 0, body.Left - x - 42, h), width <= 1120 ? 21 : 23, Ink, true);

        var field = new Rectangle(body.X + inset, mid - 22, Math.Min(570, body.Width - 2 * inset), 44);
        var bg = Prefs.Dark ? Page : C("F6F6FA");
        Box(field, bg, 10, search.Focused ? DeskPurple : Line);
        Hotspot("deskSearch", "Hledat v katalogu", field, () => search.Focus());
        Glyph("\uE721", new(field.X + 8, field.Y, 36, 44), 16, Muted);
        PlaceSearch(new(field.X + 45, field.Y + 4, field.Width - 89, 36), bg, Ink);
        if (search.Text.Length > 0)
            IconButton("clear", "Vymazat hledání", "\uE711", new(field.Right - 39, mid - 16, 32, 32), () => search.Clear());
        else Label("Ctrl K", new(field.Right - 58, field.Y, 44, 44), 12, Muted, align: StringAlignment.Far);

        int end = width - (width <= 1120 ? 12 : 20);
        IconButton("settings", "Nastavení", "\uE713", new(end - 38, mid - 19, 38, 38), Configure);
        IconButton("skinDesk", "Změnit vzhled obchodu", "\uE790", new(end - 83, mid - 19, 38, 38), ChooseSkin);
        Rule(Line, end - 94, mid - 11, end - 94, mid + 11);
        int updates = library.Entries.Count(e => e.Update)+(library.StoreUpdate==null?0:1);
        string label = updates == 0 ? "Aktualizace" : $"Aktualizace ({updates})";
        var area = new Rectangle(end - 256, mid - 19, 150, 38);
        bool hot = Hotspot("navupdates", label, area, () => Navigate("updates"));
        if (hot || tab == "updates") Box(area, DeskSelected, 8);
        var fg = hot || tab == "updates" || updates > 0 ? DeskPurple : Ink;
        Glyph("\uE895", new(area.X + 7, area.Y, 32, 38), 16, fg);
        Label(label, new(area.X + 40, area.Y, 107, 38), 14, fg, true);
    }

    // Small platform marks are drawn in logical pixels and stay crisp at any DPI.
    void DeskMark(string key, Rectangle area, Color color)
    {
        int x = area.X + area.Width / 2 - 7, y = area.Y + area.Height / 2 - 7;
        if (key == "pc")
        {
            Shape(color, new(x, y + 2), new(x + 6, y + 1), new(x + 6, y + 6.5f), new(x, y + 6.5f));
            Shape(color, new(x, y + 7.5f), new(x + 6, y + 7.5f), new(x + 6, y + 13), new(x, y + 12));
            Shape(color, new(x + 7, y + 1), new(x + 14, y), new(x + 14, y + 6.5f), new(x + 7, y + 6.5f));
            Shape(color, new(x + 7, y + 7.5f), new(x + 14, y + 7.5f), new(x + 14, y + 14), new(x + 7, y + 13));
        }
        else if (key == "linux")
        {
            Box(new(x, y + 1, 15, 12), Color.Transparent, 2, color);
            Rule(color, x + 3, y + 4, x + 6, y + 7, 1.3f);
            Rule(color, x + 6, y + 7, x + 3, y + 10, 1.3f);
            Rule(color, x + 8, y + 10, x + 11, y + 10, 1.3f);
        }
        else if (key == "macos")
        {
            Box(new(x + 1, y + 1, 13, 10), Color.Transparent, 1, color);
            Rule(color, x - 1, y + 12, x + 16, y + 12, 1.5f);
        }
        else if (key == "android")
        {
            using var brush = new SolidBrush(color);
            g.FillPie(brush, x, y + 4, 15, 15, 180, 180);
            Rule(color, x + 2, y + 2, x + 4, y + 5, 1.3f);
            Rule(color, x + 13, y + 2, x + 11, y + 5, 1.3f);
            Dot(Panel, x + 3.5f, y + 7.5f, 1.7f);
            Dot(Panel, x + 10, y + 7.5f, 1.7f);
        }
        else if (key == "esp32")
        {
            Box(new(x + 2, y + 2, 10, 10), Color.Transparent, 2, color);
            Box(new(x + 5, y + 5, 4, 4), color, 1);
            foreach (int d in new[] { 4, 7, 10 })
            {
                Rule(color, x + d, y, x + d, y + 2);
                Rule(color, x + d, y + 12, x + d, y + 14);
                Rule(color, x, y + d, x + 2, y + d);
                Rule(color, x + 12, y + d, x + 14, y + d);
            }
        }
        else Glyph(key switch
        {
            "homeassistant" => "\uE80F", "all" => "\uECA5", "favorites" => "\uEB51",
            "installed" => "\uE896", "draft" => "\uE823", "web" => "\uE774", _ => "\uE712"
        }, area, 16, color);
    }

    static string DeskTitle(string key) => key switch
    {
        "all" => "Všechny aplikace", "favorites" => "Oblíbené", "installed" => "Nainstalované",
        "updates" => "Aktualizace", "draft" => "Připravujeme", "pc" => "Windows",
        "homeassistant" => "Home Assistant", "linux" => "Linux", "macos" => "macOS", _ => CatalogIO.CategoryName(key)
    };

    void DeskSidebar(int side, int top)
    {
        Box(new(0, top, side, height - top), Page);
        int pad = width <= 980 ? 7 : width <= 1120 ? 9 : width <= 1250 ? 11 : 15;
        int x = pad + 12;
        bool small = height < 710;
        int y = top + (small ? 12 : 25);
        var platforms = new[] { "pc", "linux", "macos", "homeassistant", "android", "esp32", "web", "other" }
            .Where(k => k is not ("web" or "other") || library.Entries.Any(e => e.App.Category == k)).ToArray();
        int step = Math.Min(45, (height - top - (small ? 162 : 221)) / (4 + platforms.Length));
        int size = side < 220 ? 13 : 14;
        void Branch(string key, bool tree = false)
        {
            int left = pad + (tree ? 15 : 0), h = step - 3;
            var row = new Rectangle(left, y, side - pad - left, h);
            string label = DeskTitle(key);
            int count = library.Entries.Count(e => library.Match(e, key) && (key == "draft" || Prefs.ShowDrafts || e.App.Kind != "draft"));
            bool active = tab == key;
            bool over = Hotspot("nav" + key, $"{label} ({count})", row, () => Navigate(key));
            if (active || over) Box(row, active ? (Prefs.Dark ? DeskSelected : C("EAE6FD")) : Hot, 8);
            int ix = left + (side < 220 ? 4 : 7);
            DeskMark(key, new(ix, y, 26, h), active ? DeskPurple : Muted);
            bool showCount = side > 185 && (!tree || side > 195);
            int labelEnd = row.Right - (showCount ? 33 : 4);
            var col = active ? DeskPurple : Ink;
            Label(label, new(ix + 30, y, labelEnd - ix - 30, h), tree ? 13 : size, col, active);
            if (showCount) Label(count.ToString(), new(row.Right - 35, y, 27, h), 12,
                active ? col : Muted, true, StringAlignment.Far);
            y += step;
        }

        Label("KNIHOVNA", new(x, y, side - x, 26), 11, Muted, true);
        y += small ? 29 : 38;
        Branch("all"); Branch("favorites"); Branch("installed");
        y += small ? 9 : 23;
        Rule(Line, pad, y, side - pad, y);
        y += small ? 6 : 14;
        var treeArea = new Rectangle(pad, y, side - 2 * pad, 34);
        bool treeHot = Hotspot("tree", deskTree ? "Sbalit platformy" : "Rozbalit platformy", treeArea,
            () => { deskTree = !deskTree; Invalidate(); });
        Label("PLATFORMY", new(x, y, side - x - 36, 34), 11, treeHot ? DeskPurple : Muted, true);
        Glyph(deskTree ? "\uE70D" : "\uE76C", new(treeArea.Right - 31, y, 26, 34), 11, Muted);
        y += small ? 34 : 40;
        if (deskTree)
        {
            int previous = y - 2;
            foreach (string key in platforms)
            {
                int cy = y + (step - 3) / 2;
                Rule(Line, pad + 6, previous, pad + 6, cy - 3);
                using var pen = new Pen(Line, 1);
                g.DrawArc(pen, pad + 6, cy - 6, 6, 6, 90, 90);
                Rule(Line, pad + 9, cy, pad + 14, cy);
                previous = cy - 3;
                Branch(key, true);
            }
        }
        y += small ? 8 : 17;
        if (library.Entries.Any(e => e.App.Kind == "draft")) Branch("draft");
        int bottom = height - (small ? 45 : 59);
        Rule(Line, pad, bottom, side - pad, bottom);
        var store = library.Entries.Find(e => e.App.Id == "jirka-store-windows");
        var about = new Rectangle(pad, bottom + 3, side - 2 * pad, height - bottom - 6);
        if (store != null && Hotspot("deskAbout", "O aplikaci Jirka Store", about, () => ShowEntry(store)))
            Box(about, Hot, 7);
        Glyph("\uE7B8", new(x - 6, bottom, 27, height - bottom), 16, Muted);
        Label("Jirka Store  " + Application.ProductVersion, new(x + 26, bottom, side - x - 28, height - bottom), 12, Muted);
    }

    void DeskList(Rectangle area, int inset)
    {
        int x = area.Left + inset, end = area.Right - inset;
        int line = area.Top + (height < 680 ? 61 : width <= 1120 ? 76 : Math.Clamp(height / 10, 82, 102));
        int mid = (area.Top + line) / 2;
        var density = new Rectangle(end - 35, mid - 17, 35, 34);
        bool showOrder = area.Width >= 565;
        int sortWidth = showOrder ? 148 : 58;
        var order = new Rectangle(density.X - 8 - sortWidth, density.Y, sortWidth, 34);
        var title = DeskTitle(tab);
        int size = Math.Clamp(width / 58, 19, 28);
        int titleWidth = Math.Min(order.X - x - 56, (int)Math.Ceiling(g.MeasureString(title, Face(size, "Segoe UI Semibold")).Width) + 1);
        Label(title, new(x - 2, mid - 22, titleWidth + 2, 44), size, Ink, true);
        var badge = new Rectangle(x + titleWidth + 7, mid - 12, results.Count > 99 ? 42 : 31, 24);
        Box(badge, DeskSelected, 7);
        Label(results.Count.ToString(), badge, 12, DeskPurple, true, StringAlignment.Center);

        if (tab == "updates" && results.Any(e=>e.Update))
            Button("updateAll", "Aktualizovat vše", new(density.X - 158, density.Y, 150, 34), () => Install(results.Where(e=>e.Update).ToArray()), true, enabled: !Busy);
        else
        {
            bool over = Hotspot("sort", "Řazení · " + DeskOrders[DeskOrderMode], order, () => DeskOrderMenu(order));
            Box(order, over ? Hot : Panel, 8, over ? DeskPurple : Line);
            Glyph("\uE8CB", new(order.X + 4, order.Y, 26, 34), 15, Muted);
            if (showOrder) Label(DeskOrders[DeskOrderMode], new(order.X + 32, order.Y, sortWidth - 57, 34), 12, Muted, true);
            Glyph("\uE70D", new(order.Right - 26, order.Y, 22, 34), 11, Muted);
        }
        bool compact = Prefs.Compact;
        if (Hotspot("density", compact ? "Zobrazit popisy" : "Zhuštěný seznam", density, () =>
        {
            Prefs.Compact = !Prefs.Compact;
            WriteSettings();
            DeskMove(0);
        }) || compact) Box(density, DeskSelected, 8, Line);
        else Box(density, Panel, 8, Line);
        Glyph(compact ? "\uECA5" : "\uE8FD", density, 16, compact ? DeskPurple : Muted);

        int header = height < 680 ? 32 : 37;
        var view = new Rectangle(area.X, line + header, area.Width, area.Bottom - line - header - 39);
        int nextHeight = DeskRowHeight();
        if (nextHeight != deskRowHeight || view.Height != deskViewportHeight)
        {
            int before = results.FindIndex(e => e.App.Id == deskSelection) * deskRowHeight;
            if (before >= scroll.Value && before < scroll.Value + deskViewportHeight) revealDeskSelection = true;
        }
        deskRowHeight = nextHeight;
        deskViewportHeight = view.Height;
        // Use the new viewport dimensions even on the first switch from
        // a later Dock page or when changing the row density.
        if (revealDeskSelection && results.Count != 0)
        {
            int current = pendingScroll >= 0 ? pendingScroll : scroll.Value;
            int top = Math.Max(0, results.FindIndex(e => e.App.Id == deskSelection)) * deskRowHeight;
            pendingScroll = Math.Clamp(current, Math.Max(0, top + deskRowHeight - view.Height), top);
        }
        revealDeskSelection = false;
        SetScroll(view, deskRowHeight * results.Count);
        int reserved = results.Count * deskRowHeight > view.Height ? (int)Math.Ceiling(SystemInformation.VerticalScrollBarWidth / scale) : 0;
        int heart = Math.Min(end, area.Right - reserved - 6) - 33;
        int ver = heart - (width <= 1250 ? 54 : width >= 1710 ? 90 : 74);
        bool markOnly = area.Width < 495;
        int platform = ver - (markOnly ? 35 : Math.Clamp(width * 103 / 1000, 118, 171));
        Box(new(area.X, line, area.Width, header), Page);
        Rule(Line, area.X, line, area.Right, line);
        Rule(Line, area.X, view.Y, area.Right, view.Y);
        Label("Aplikace", new(x, line, 110, header), 12, Muted, true);
        if (!markOnly) Label("Platforma", new(platform, line, 102, header), 12, Muted, true);
        Label("Verze", new(ver, line, 53, header), 12, Muted, true);

        var state = g.Save();
        clipArea = new(view.X, view.Y, view.Width - reserved, view.Height);
        g.SetClip(clipArea, CombineMode.Intersect);
        if (results.Count == 0) DeskEmpty(view);
        for (int i = scroll.Value / deskRowHeight; i < results.Count; i++)
        {
            int y = view.Y + i * deskRowHeight - scroll.Value;
            if (y >= view.Bottom) break;
            var entry = results[i];
            var app = entry.App;
            bool selectedRow = app.Id == deskSelection;
            var row = new Rectangle(view.X, y, view.Width - reserved, deskRowHeight);
            bool pointed = Hotspot("card" + app.Id, $"{app.Name} · {entry.Platform}", row, () =>
            {
                deskSelection = app.Id;
                DeskMove(0);
            });
            if (selectedRow || pointed) Box(row, selectedRow ? DeskSelected : Hot);
            if (selectedRow) Box(new(row.X, y, 3, deskRowHeight), ActionColor);
            Rule(Line, row.X, row.Bottom - 1, row.Right, row.Bottom - 1);
            int icon = compact ? 27 : width <= 1120 ? 33 : 37;
            int center = y + deskRowHeight / 2;
            DrawLogo(entry, new(x, center - icon / 2, icon, icon));
            int tx = x + icon + (width > 1250 ? 13 : 10), tw = platform - tx - 10;
            Label(app.Name, new(tx - 1, center - (compact ? 12 : 22), tw, 24), compact ? 13 : width > 1710 ? 15 : 14,
                selectedRow ? DeskPurple : Ink, true);
            if (!compact) Label(library.Custom ? app.Description : DeskSummary(entry), new(tx - 1, center + 1, tw, 20), width > 1710 ? 13 : 12, Muted);
            DeskMark(app.Category, new(platform, center - 10, 18, 20), Muted);
            if (!markOnly) Label(entry.Platform, new(platform + 22, center - 11, ver - platform - 22, 22),
                width <= 1250 ? 12 : 13, Muted);
            Label(entry.Version == "" ? "–" : app.Version, new(ver, center - 12, heart - ver - 3, 24), 12,
                entry.Update ? DeskPurple : Muted, font: "Consolas");
            DeskHeart(entry, new(heart, center - 16, 33, 33), false);
        }
        g.Restore(state);
        clipArea = new(0, 0, width, height);

        int footer = area.Bottom - 39;
        Rule(Line, area.X, footer, area.Right, footer);
        Dot(library.Custom || Busy ? C("D3972B") : DeskPurple, x, footer + 16, 7);
        Label(status, new(x + 16, footer, end - x - 113, 39), 12, Muted);
        if (Busy) Button("cancel", "Zrušit", new(end - 85, footer + 4, 85, 31), () => operation?.Cancel());
        else
        {
            IconButton("folder", "Složka aplikací", "\uE8B7", new(end - 78, footer + 4, 33, 31), () => Folder());
            IconButton("refresh", "Obnovit katalog (F5)", "\uE72C", new(end - 35, footer + 4, 33, 31), () => Reload());
        }
    }

    int DeskRowHeight() => Prefs.Compact ? 44 : width <= 1250 ? 62 : width >= 1710 ? 73 : 67;

    void DeskHeart(Entry e, Rectangle r, bool inspector)
    {
        bool pinned = Prefs.Favorites.Contains(e.App.Id);
        bool over = Hotspot(inspector ? "deskStar" : "star" + e.App.Id,
            (pinned ? "Odebrat z oblíbených · " : "Přidat do oblíbených · ") + e.App.Name, r, () => Favorite(e));
        if (inspector || over) Box(r, over || pinned ? DeskSelected : Panel, inspector ? 10 : 8, inspector ? Line : null);
        Glyph(pinned ? "\uEB52" : "\uEB51", r, inspector ? 19 : 16, pinned || over ? DeskPurple : Muted);
    }

    void DeskEmpty(Rectangle area)
    {
        int y = area.Y + Math.Max(20, area.Height / 3 - 25);
        string title = searchText.Length > 0 ? "Žádné výsledky hledání" : tab switch
        {
            "favorites" => "Zatím nemáte oblíbené aplikace",
            "installed" => "Knihovna je zatím prázdná",
            "updates" => "Žádné dostupné aktualizace",
            "linux" or "macos" => $"Pro {DeskTitle(tab)} zatím nejsou žádné aplikace",
            _ => "V této kategorii zatím nic není"
        };
        string note = searchText.Length > 0 ? "Zkuste jiný název nebo kratší výraz." :
            tab == "favorites" ? "Označte aplikaci srdíčkem a najdete ji tady." :
            tab == "updates" ? "Nové verze nainstalovaných programů se zobrazí tady." :
            "Prozkoumejte další aplikace v katalogu.";
        Glyph(searchText.Length > 0 ? "\uE721" : tab == "favorites" ? "\uEB51" : "\uE8B7",
            new(area.X, y, area.Width, 43), 29, Muted);
        Label(title, new(area.X + 8, y + 49, area.Width - 16, 30), 17, Ink, true, StringAlignment.Center);
        Label(note, new(area.X + 8, y + 80, area.Width - 16, 27), 13, Muted, align: StringAlignment.Center);
        Button("reset", "Procházet katalog", new(area.X + area.Width / 2 - 86, y + 121, 172, 37), () => Navigate("all"));
    }

    static string DeskSummary(Entry e) => e.App.Id switch
    {
        "workflow-media" => "Fronta stahování a přehrávání médií",
        "cooltakt" => "Teploty a výkon notebooku",
        "immich-windows" => "Převod videí pomocí GPU",
        "freecad-fusion" => "Pás karet a časová osa",
        "oleaf-ha" => "LaTeX editor s náhledem PDF",
        "fastshare-play-ha" => "Stahování a filmová knihovna",
        "knowledge-atlas-ha" => "Prostorová mapa poznámek a úkolů",
        "fakturocel-ha" => "Nabídky, faktury a export PDF",
        "video-tunnel-ha" => "Server pro převod videí",
        "mybrowser-ha" => "Weby a offline stránky v HA",
        "workflow-timers-ha" => "Chytré plánování podle slunce",
        "uceni-domacnosti-ha" => "Vlastní hlasové povely pro osvětlení",
        "ai-prehled-ha" => "Spotřeba a limity AI služeb",
        "resource-limits-ha" => "Paměť a limity jednotlivých doplňků",
        "reality-twins-ha" => "Plánování příspěvků na Instagram",
        "ntfs-auto-repair-ha" => "Kontrola a oprava disků NTFS",
        "zephyr-lab-ha" => "Zephyr a QEMU v prohlížeči",
        "freecad-android" => "Modelování na tabletu · alpha",
        "zephyr-termux" => "Vývoj pro Zephyr bez rootu",
        "jirka-store-android" => "Katalog aplikací v telefonu",
        "esphome-installer" => "Nahrání firmwaru přes USB",
        "jirka-store-windows" => "Knihovna aplikací pro počítač",
        "jirka-store-linux" => "Katalog pro Linux x64 a ARM64",
        "jirka-store-macos" => "Katalog pro Mac · Apple a Intel",
        "wifi-scope" => "Diagnostika bezdrátových sítí",
        "esp32-s3-ukoly" => "Přehled úkolů na ESP32-S3",
        "esp-termostat" => "Regulace teploty",
        "vanocni-svetylka" => "Světelná výzdoba s ESP32",
        _ => e.App.Description
    };

    void DeskInspector(Entry? e, Rectangle area)
    {
        Box(area, Prefs.Dark ? Panel : C("FDFDFF"));
        if (e == null)
        {
            int middle = area.Y + area.Height / 2;
            Glyph("\uE7B8", new(area.X, middle - 45, area.Width, 42), 30, Muted);
            Label("Žádná vybraná aplikace", new(area.X, middle + 2, area.Width, 30), 16, Muted, true, StringAlignment.Center);
            return;
        }

        bool compact = height < 750;
        int pad = compact ? 17 : width <= 1120 ? 20 : width <= 1250 ? 22 : Math.Clamp(width * 215 / 10000, 24, 36);
        int x = area.X + pad, y = area.Y + pad + 2, w = area.Width - 2 * pad;
        int icon = compact || width <= 1120 ? 54 : 63;
        int tx = x + icon + (compact ? 12 : 15), tw = x + w - tx;
        int font = compact ? 18 : Math.Clamp(width / 63, 20, 27);
        int TextWidth() => (int)Math.Ceiling(g.MeasureString(e.App.Name, Face(font, "Segoe UI Semibold")).Width);
        while (font > 17 && TextWidth() > tw) font--;
        bool wrap = TextWidth() > tw;
        int heading = wrap ? 46 : font + 9;
        DrawLogo(e, new(x, y, icon, icon));
        int nameY = y + Math.Max(0, (icon - heading - 24) / 2);
        Label(e.App.Name, new(tx - 2, nameY, tw + 2, heading), font, Ink, true, wrap: wrap);
        DeskMark(e.App.Category, new(tx - 1, nameY + heading + 2, 17, 22), Muted);
        Label(e.Platform, new(tx + 21, nameY + heading + 2, tw - 21, 22), 13, Muted);
        y += Math.Max(icon, heading + 24) + (compact ? 13 : 22);

        int h = compact ? 39 : 43;
        var action = new Rectangle(x, y, w - h - 10, h);
        bool enabled = !Busy && e.App.Kind != "draft";
        bool hot = enabled && Hotspot("deskPrimary", ActionText(e) + " · " + e.App.Name, action, () => Primary(e));
        Box(action, !enabled ? Hot : hot ? C("5135B9") : ActionColor, 10, enabled ? null : Line);
        var fg = enabled ? Color.White : Muted;
        int text = (int)Math.Ceiling(g.MeasureString(ActionText(e), Face(14, "Segoe UI Semibold")).Width);
        int start = action.X + (action.Width - text - 25) / 2;
        string symbol = e.App.Kind == "draft" ? "\uE823" : e.App.Kind == "ha-addon" ? "\uE80F" :
            e.Installed != "" && !e.Update ? "\uE768" : e.Portable || e.Setup || e.App.Kind == "apk" ? "\uE896" : "\uE8A7";
        Glyph(symbol, new(start, y, 20, h), 16, fg);
        Label(ActionText(e), new(start + 26, y, text + 4, h), 14, fg, true);
        DeskHeart(e, new(x + w - h, y, h, h), true);
        y += h + (compact ? 15 : 24);

        // Reserve room for the description, properties and actions before sizing the
        // image. At a compact window size the actions must still be one click away.
        int gap = compact ? 12 : 22, titleH = compact ? 24 : 30;
        int step = compact ? 25 : 32, rulePad = compact ? 6 : 11;
        int propHeight = 3 * step + 2 * rulePad;
        int fontSize = compact ? 13 : 14;
        int descriptionH = Math.Clamp(ParagraphHeight(e.App.Description, fontSize, w), compact ? 42 : 62, compact ? 73 : 96);
        int reserved = gap + titleH + descriptionH + gap + propHeight + 42 + (compact ? 8 : 13);
        int imageH = Math.Min((int)(w / 1.53), Math.Max(80, area.Bottom - y - reserved));
        var shot = new Rectangle(x, y, w, imageH);
        bool picture = Hotspot("deskPicture", "Podrobnosti a náhled · " + e.App.Name, shot, () => ShowEntry(e));
        Preview(e, shot, false, 12);
        Box(shot, Color.Transparent, 12, picture ? DeskPurple : Line);
        var zoom = new Rectangle(shot.Right - 40, shot.Bottom - 40, 30, 30);
        Box(zoom, Panel, 7, Line);
        Glyph("\uE8A3", zoom, 14, picture ? DeskPurple : Muted);
        y = shot.Bottom + gap;
        Label("O aplikaci", new(x - 1, y, w, titleH), 16, Ink, true);
        y += titleH;
        Label(e.App.Description, new(x, y, w, descriptionH), fontSize, Muted, wrap: true);
        y += descriptionH + gap;
        Rule(Line, x, y, x + w, y);
        y += rulePad;
        void Property(string name, string value, bool state = false)
        {
            Label(name, new(x, y, 77, step), 13, Muted);
            Label(value, new(x + 78, y, w - 78, step), 13, Ink, true, StringAlignment.Far);
            if (state)
            {
                int len = (int)Math.Ceiling(g.MeasureString(value, Face(13, "Segoe UI Semibold")).Width);
                var color = e.Broken ? C("D49435") : e.App.Kind == "draft" || e.Update ? DeskPurple : C("31A57D");
                Dot(color, x + w - len - 10, y + step / 2 - 3, 6);
            }
            y += step;
        }
        Property("Verze", e.Version == "" ? "–" : e.App.Version);
        Property("Distribuce", e.App.Id == "freecad-fusion" ? "Doplněk pro FreeCAD" : e.Type);
        Property("Stav", e.Broken ? "Vyžaduje opravu" : e.Update || e==library.StoreUpdate ? "Nová verze" :
            e.Installed != "" ? "Nainstalováno" : e.App.Kind == "draft" ? "Ve vývoji" : "K dispozici", true);
        y += rulePad;
        Rule(Line, x, y, x + w, y);
        y += compact ? 6 : 12;
        bool ha = e.App.Kind == "ha-addon";
        var more = new Rectangle(x - 4, y, ha ? 107 : 176, 34);
        bool moreHot = Hotspot("deskDetail", "Zobrazit podrobnosti · " + e.App.Name, more, () => ShowEntry(e));
        if (moreHot) Box(more, DeskSelected, 7);
        Label(ha ? "Podrobnosti" : "Zobrazit podrobnosti", new(x, y, more.Width - 22, 34), 13, DeskPurple, true);
        Glyph("\uE72A", new(more.Right - 26, y, 21, 34), 13, DeskPurple);
        if (ha)
        {
            var add = new Rectangle(x + w - 146, y, 146, 34);
            bool addHot = Hotspot("deskRepository", "Přidat repozitář do Home Assistantu", add, () => Open(Library.RepositoryAction(e.App)));
            if (addHot) Box(add, DeskSelected, 7);
            Glyph("\uE710", new(add.X, y, 20, 34), 12, DeskPurple);
            Label("Přidat repozitář", new(add.X + 20, y, 120, 34), 13, DeskPurple, true, StringAlignment.Center);
        }
    }
}
