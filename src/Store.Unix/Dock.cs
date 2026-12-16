using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using H = Avalonia.Layout.HorizontalAlignment;
using V = Avalonia.Layout.VerticalAlignment;
using static Jirka.Store.StoreText;

namespace Jirka.Store.Desktop;

internal sealed partial class StoreWindow
{
    UniformGrid? icons;
    StackPanel? pager;
    const int PageSize = 12;

    // Each glass surface samples the same center-cropped wallpaper behind it.
    static Border GlassPanel(Control content, Bitmap paper, Grid desktop, double radius, IBrush tint)
    {
        var glass = new Grid();
        var crop = new ImageBrush(paper) { Stretch = Stretch.Fill };
        var layer = new Border { Background = crop, Margin = new Thickness(-60), Effect = new BlurEffect { Radius = 52 } };
        glass.Children.Add(layer);
        glass.Children.Add(Box(content, tint, radius, border: Paint("#78FFFFFF")));
        var surround = Box(glass, null, radius);
        surround.ClipToBounds = true;
        surround.BoxShadow = BoxShadows.Parse("0 10 38 0 #25191764");
        layer.LayoutUpdated += (_, _) =>
        {
            if (desktop.Bounds.Width <= 0 || desktop.Bounds.Height <= 0 ||
                layer.TranslatePoint(default, desktop) is not { } origin) return;
            var scale = Math.Max(desktop.Bounds.Width / paper.Size.Width, desktop.Bounds.Height / paper.Size.Height);
            var x = (paper.Size.Width - desktop.Bounds.Width / scale) / 2 + origin.X / scale;
            var y = (paper.Size.Height - desktop.Bounds.Height / scale) / 2 + origin.Y / scale;
            crop.SourceRect = new RelativeRect(x, y, layer.Bounds.Width / scale, layer.Bounds.Height / scale, RelativeUnit.Absolute);
        };
        return surround;
    }

    Control Dock()
    {
        var paper = Picture($"dock/tone-{Prefs.Tone}.jpg")!;
        var desktop = GridOf("*", "Auto,*,Auto");
        desktop.Background = new ImageBrush(paper) { Stretch = Stretch.UniformToFill };
        var top = GridOf("Auto,*,Auto", "*");
        top.Margin = new(30, low ? 6 : 12, 30, 2);
        At(top, Click(Row(9, StoreMark(30), Text("Jirka Store", 20, White, FontWeight.Bold)),
            "Jirka Store", () => SelectCategory("all"), hover: Glass, padding: new(9, 6)));
        if (OfficialStore is { } newer) At(top, StoreNotice(newer, true), 1);
        Button Tool(string icon, string label, string tab) =>
            Click(Row(9, Symbol(icon, 18, White), Text(label, 14, White, FontWeight.SemiBold)), label,
                () => SelectCategory(tab), category == tab ? Glass : Clear, Glass, 12, new(12, 8));
        int pending = Results("updates", "").Count;
        var updates = Row(7, Symbol("update", 17, White), Text(T("Aktualizace", "Updates"), 14, White, FontWeight.SemiBold),
            Box(Text(pending.ToString(), 12, pending > 0 ? Violet : White, FontWeight.Bold),
                pending > 0 ? White : Glass, 11, new(7, 2)));
        At(top, Row(6, Click(updates, T("Aktualizace", "Updates"), () => SelectCategory("updates"), category == "updates" ? Glass : Clear,
                Glass, 12, new(10, 7)), Tool("folder", T("Knihovna", "Library"), "downloads"), Tool("heart", T("Oblíbené", "Favorites"), "favorites"),
            GlyphButton(T("Nastavení", "Settings"), "settings", Settings, true)), 2);
        At(desktop, top);
        var body = Stack(low ? 10 : 20);
        body.Margin = new(narrow ? 18 : 34, 3); body.MaxWidth = Bounds.Height > 850 ? 1040 : 950; body.VerticalAlignment = V.Center;
        var field = GridOf("Auto,*,Auto", "*");
        field.Margin = new(17, 3, 10, 3);
        At(field, Symbol("search", 21, White)).Margin = new(0, 0, 12, 0);
        var input = At(field, SearchField(true), 1);
        input.Watermark = null;
        var prompt = At(field, Text(T("Hledat na ploše", "Search the Dock"), 15, White, FontWeight.Medium), 1);
        prompt.IsHitTestVisible = false;
        prompt.IsVisible = string.IsNullOrEmpty(input.Text);
        input.TextChanged += (_, _) => prompt.IsVisible = string.IsNullOrEmpty(input.Text);
        At(field, GlyphButton(T("Zobrazit celý katalog", "Browse the full catalog"), "tune", OpenCatalog, true), 2);
        var bar = GlassPanel(field, paper, desktop, 27, Paint("#481A1752"));
        bar.Height = low ? 43 : 50; bar.Width = 485; bar.HorizontalAlignment = H.Center;
        body.Children.Add(bar);

        var panel = Stack(low ? 8 : 17);
        panel.Margin = new(narrow ? 12 : 29, low ? 12 : 20, narrow ? 12 : 29, low ? 5 : 11);
        var tabs = Row(2);
        void Tab(string key, string label)
        {
            bool selected = key == category;
            tabs.Children.Add(Click(Text(label, narrow ? 12 : 13, selected ? Ink : White, FontWeight.SemiBold),
                label, () => SelectCategory(key), selected ? White : Clear, selected ? Faint : Glass, 22,
                new(narrow ? 10 : 16, low ? 7 : 9)));
        }
        Tab("all", T("Vše", "All"));
        foreach (var (key, label) in Categories) Tab(key, label);
        var holder = Box(tabs, Paint("#38191942"), 24, new(5));
        holder.HorizontalAlignment = H.Center;
        panel.Children.Add(holder);
        icons = new UniformGrid { Columns = 6, Rows = 2, Height = low ? 235 : 298 };
        if (category is "favorites" or "downloads" or "updates" or "draft")
        {
            var title = Text(CurrentTitle, 14, White, FontWeight.SemiBold);
            title.HorizontalAlignment = H.Center;
            panel.Children.Add(title);
            icons.Height -= low ? 25 : 35;
        }
        panel.Children.Add(icons);
        pager = Row(3); pager.HorizontalAlignment = H.Center; pager.Height = 32;
        panel.Children.Add(pager);
        body.Children.Add(GlassPanel(panel, paper, desktop, low ? 29 : 40, Paint("#33393571")));
        At(desktop, body, 0, 1);
        PopulateDock();

        var bottom = GridOf("*,Auto,*", "*");
        bottom.Margin = new(narrow ? 20 : 37, 2, narrow ? 20 : 37, low ? 9 : 19);
        var colors = Row(6);
        for (int i = 0; i < 3; i++)
        {
            int index = i;
            string label = new[] { T("Soumrak", "Dusk"), T("Laguna", "Lagoon"), T("Meruňka", "Apricot") }[i];
            string[] stops = i switch
            {
                1 => ["#B5EDB3", "#1C9AA6", "#105861"],
                2 => ["#FFA66F", "#EF625A", "#AB1548"],
                _ => ["#FFCBA8", "#885BF3", "#2E45B6"]
            };
            var shade = new LinearGradientBrush { StartPoint = RelativePoint.TopLeft, EndPoint = RelativePoint.BottomRight };
            for (int k = 0; k < stops.Length; k++) shade.GradientStops.Add(new GradientStop(Color.Parse(stops[k]), k * .5));
            var swatch = Box(null, shade, 14, border: Paint("#80FFFFFF"));
            swatch.Width = swatch.Height = 21;
            var change = Click(swatch, label, () => { Prefs.Tone = index; Save(); RenderPage(); },
                Clear, Glass, 17, new(3), Prefs.Tone == i ? White : Clear);
            ToolTip.SetTip(change, label);
            colors.Children.Add(change);
        }
        At(bottom, colors);
        var tray = Row(low ? 9 : 13);
        tray.Margin = new(15, low ? 8 : 11);
        double iconSize = low ? 40 : 48;
        var pinned = library.Filter("favorites", "").Take(5).ToList();
        bool favorites = pinned.Count > 0;
        if (!favorites)
        {
            foreach (string id in new[] { "cooltakt", "oleaf-ha", "workflow-media", "freecad-fusion", "fakturocel-ha" })
                if (library.Entries.Find(e => e.App.Id == id) is { } entry) pinned.Add(entry);
            if (pinned.Count == 0) pinned.AddRange(library.Filter("all", "").Take(5));
        }
        void Tray(Control art, string title, Action run, IBrush? bg = null)
        {
            var button = Click(art, title, run, bg, bg == null ? Glass : Paint("#A1ABF6"), 12);
            button.Width = iconSize; button.Height = iconSize;
            ToolTip.SetTip(button, title);
            button.PointerEntered += (_, _) => button.RenderTransform = new TranslateTransform(0, -4);
            button.PointerExited += (_, _) => button.RenderTransform = null;
            tray.Children.Add(button);
        }
        Tray(Symbol(favorites ? "heart" : "grid", 23, Violet), favorites ? T("Oblíbené", "Favorites") : T("Všechny aplikace", "All apps"),
            () => SelectCategory(favorites ? "favorites" : "all"), White);
        tray.Children.Add(new Border { Background = Paint("#60FFFFFF"), Width = 1, Height = 36 });
        foreach (var e in pinned) Tray(Logo(e, iconSize), e.App.DisplayName, () => Details(e));
        tray.Children.Add(new Border { Background = Paint("#60FFFFFF"), Width = 1, Height = 36 });
        Tray(Symbol("download", 23, White), T("Stažené soubory", "Downloads"), () => SelectCategory("downloads"), Paint("#477CEC"));
        At(bottom, GlassPanel(tray, paper, desktop, 25, Paint("#3BF0F6FF")), 1);
        var all = Click(Row(7, Text(T("Celý katalog", "Full catalog"), 13, White, FontWeight.SemiBold), Symbol("link", 16, White)),
            T("Celý katalog", "Full catalog"), OpenCatalog, hover: Glass, padding: new(8));
        all.HorizontalAlignment = H.Right; all.VerticalAlignment = V.Center;
        At(bottom, all, 2);
        At(desktop, bottom, 0, 2);
        return desktop;
    }

    void Turn(int amount)
    {
        int count = (Results().Count + PageSize - 1) / PageSize;
        if (count < 2) return;
        page = (page + amount + count) % count;
        PopulateDock();
    }

    void PopulateDock()
    {
        if (icons == null || pager == null) return;
        icons.Children.Clear(); pager.Children.Clear();
        var list = Results();
        int pages = (list.Count + PageSize - 1) / PageSize;
        page = Math.Clamp(page, 0, Math.Max(0, pages - 1));
        icons.Columns = list.Count == 0 ? 1 : 6;
        icons.Rows = list.Count == 0 ? 1 : 2;
        if (list.Count == 0) icons.Children.Add(Empty(true));
        foreach (var item in list.Skip(page * PageSize).Take(PageSize))
        {
            var cell = new Grid { Margin = new(1, 2) };
            var size = low ? 53 : narrow ? 63 : 72;
            var picture = Box(Logo(item, size), null, size * 0.22);
            picture.Width = picture.Height = size; picture.HorizontalAlignment = H.Center;
            picture.BoxShadow = BoxShadows.Parse("0 6 13 0 #40101448");
            var name = Text(item.App.DisplayName, narrow || low ? 12 : 13.5, White, FontWeight.Bold);
            var subtitle = Text(IsStoreUpdate(item) || HasUpdate(item) ? T("Nová verze ", "New version ") + item.Version : item.Platform, low ? 10 : 11.5, Faint, FontWeight.Medium);
            name.TextAlignment = subtitle.TextAlignment = TextAlignment.Center;
            name.Margin = new(0, low ? 2 : 7, 0, 0);
            var stack = Stack(low ? 2 : 4, picture, name, subtitle);
            stack.VerticalAlignment = V.Center;
            var button = Click(stack, item.App.DisplayName, () => Details(item), hover: Paint("#21FFFFFF"), radius: 19, padding: new(3, 0));
            ToolTip.SetTip(button, item.App.DisplayName + " · " + item.Platform);
            At(cell, button);
            var liked = Prefs.Favorites.Contains(item.App.Id);
            var heart = GlyphButton(liked ? T("Odebrat z oblíbených", "Remove from favorites") : T("Připnout do doku", "Pin to Dock"), liked ? "liked" : "heart",
                () => Favorite(item), true, size: 15);
            heart.VerticalAlignment = V.Top; heart.HorizontalAlignment = H.Right;
            heart.Opacity = liked ? 1 : 0;
            cell.PointerEntered += (_, _) => heart.Opacity = 1;
            cell.PointerExited += (_, _) => heart.Opacity = liked ? 1 : 0;
            heart.GotFocus += (_, _) => heart.Opacity = 1;
            heart.LostFocus += (_, _) => heart.Opacity = liked ? 1 : 0;
            At(cell, heart);
            icons.Children.Add(cell);
        }
        if (pages <= 1)
        {
            var unit = T(list.Count is >= 1 and <= 4 ? " aplikace" : " aplikací", list.Count == 1 ? " app" : " apps");
            pager.Children.Add(Text(list.Count + unit, 12, White));
            return;
        }
        pager.Children.Add(GlyphButton(T("Předchozí strana", "Previous page"), "previous", () => Turn(-1), true, size: 16));
        for (int i = 0; i < pages; i++)
        {
            int index = i;
            var dot = Box(null, i == page ? White : Paint("#70FFFFFF"), 5);
            dot.Width = dot.Height = 7;
            pager.Children.Add(Click(dot, T("Strana ", "Page ") + (i + 1), () => { page = index; PopulateDock(); },
                hover: Glass, radius: 10, padding: new(4, 7)));
        }
        pager.Children.Add(GlyphButton(T("Další strana", "Next page"), "next", () => Turn(1), true, size: 16));
    }
}
