using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using H = Avalonia.Layout.HorizontalAlignment;
using V = Avalonia.Layout.VerticalAlignment;

namespace Jirka.Store.Desktop;

internal sealed partial class StoreWindow
{
    StackPanel? rows;
    TextBlock? count;
    ContentControl? inspector;
    ScrollViewer? resultsScroll;
    string CurrentTitle => category switch
    {
        "favorites" => "Oblíbené", "downloads" => "Stažené soubory", "updates" => "Aktualizace",
        "draft" => "Připravujeme", "all" => "Všechny aplikace",
        _ => Platforms.FirstOrDefault(p => p.Key == category).Label ?? "Aplikace"
    };

    Control Desk()
    {
        var grid = GridOf(narrow ? "180,*,290" : "212,*,375", "70,*");
        grid.Background = White;
        var top = GridOf(narrow ? "180,*,Auto,Auto" : "212,*,Auto,Auto", "*");
        var name = Row(9, Box(Symbol("layers", 20, White), Violet, 10, new(6)), Text("Jirka Store", 19, Ink, FontWeight.Bold));
        At(top, Click(name, "Jirka Store", () => SelectCategory("all"), padding: new(15, 4))).Margin = new(3, 10);
        var field = GridOf("Auto,*", "*");
        At(field, Symbol("search", 18, Subtle)).Margin = new(0, 0, 12, 0);
        At(field, SearchField(false), 1);
        var bar = Box(field, Paint("#F6F6FB"), 10, new(15, 4), Line);
        bar.MaxWidth = 570; bar.Height = 45; bar.Margin = new(20, 0);
        At(top, bar, 1);
        var refresh = Click(Row(9, Symbol("update", 17, Subtle), Text("Aktualizovat", 13)), "Aktualizovat",
            () => _ = Reload(announce: true), padding: new(12, 10));
        refresh.VerticalAlignment = V.Center;
        At(top, refresh, 2);
        At(top, GlyphButton("Nastavení", "settings", Settings, size: 20), 3).Margin = new(10, 12, 17, 12);
        var header = Box(top, White, border: Line);
        header.BorderThickness = new(0, 0, 0, 1);
        Grid.SetColumnSpan(header, 3);
        At(grid, header);
        var sidebar = GridOf("*", "*,Auto");
        var nav = Stack(3); nav.Margin = new(narrow ? 7 : 13, 14);
        void Label(string s)
        {
            var label = Text(s, 10.5, Subtle, FontWeight.SemiBold);
            label.LetterSpacing = 1.4; label.Margin = new(12, 16, 0, 11); nav.Children.Add(label);
        }
        void Link(string key, string title, string glyph)
        {
            bool selected = key == category;
            var ink = selected ? Violet : Ink;
            var line = GridOf("Auto,*,Auto", "*");
            At(line, Symbol(glyph, 16, selected ? Violet : Subtle)).Margin = new(0, 0, narrow ? 7 : 11, 0);
            At(line, Text(title, narrow ? 12 : 13, ink, selected ? FontWeight.SemiBold : FontWeight.Medium), 1);
            int total = Results(key, "").Count;
            Control amount = key == "updates" && total > 0
                ? Box(Text(total.ToString(), 11, White, FontWeight.Bold), Violet, 10, new(6, 2))
                : Text(total.ToString(), 11, selected ? ink : Subtle);
            At(line, amount, 2).Margin = new(6, 0, 0, 0);
            nav.Children.Add(Click(line, title, () => SelectCategory(key), selected ? Pale : Clear,
                Paint("#EAE6FF"), 8, new(narrow ? 8 : 11, 11)));
        }
        Label("KNIHOVNA");
        Link("all", "Všechny aplikace", "grid"); Link("favorites", "Oblíbené", "heart"); Link("downloads", "Stažené", "download");
        Link("updates", "Aktualizace", "update");
        var rule = LineAt(); rule.Margin = new(0, 14, 0, 2); nav.Children.Add(rule);
        Label("PLATFORMY");
        foreach (var (key, label) in Categories) Link(key, label, key);
        if (library.Entries.Any(e => e.App.Kind == "draft")) Link("draft", "Připravujeme", "clock");
        At(sidebar, Scroll(nav));
        Control version = !library.Custom && library.StoreUpdate is { } newer ? StoreNotice(newer, false)
            : Row(9, Symbol("bag", 17, Subtle), Text("Jirka Store 2.1.0", 12, Subtle));
        At(sidebar, Box(version, padding: new(narrow ? 12 : 20, 15)), 0, 1);
        var left = Box(sidebar, Fog, border: Line); left.BorderThickness = new(0, 0, 1, 0);
        At(grid, left, 0, 1);

        var center = GridOf("*", "78,34,*");
        var bar2 = GridOf("*,Auto,Auto", "*");
        bar2.Margin = new(narrow ? 10 : 20, 0);
        count = Text("", 12, Violet, FontWeight.SemiBold);
        var heading = GridOf("*,Auto", "*");
        var headingText = Text(CurrentTitle, narrow ? 16 : 20, Ink, FontWeight.Bold);
        At(heading, headingText);
        var badge = Box(count, Pale, 7, new(7, 4)); badge.Margin = new(9, 0, 0, 0); badge.VerticalAlignment = V.Center;
        At(heading, badge, 1);
        heading.HorizontalAlignment = H.Left; heading.Margin = new(0, 0, 5, 0);
        At(bar2, heading);
        var sortLabel = Prefs.Alphabetical ? "Podle názvu" : "Výchozí řazení";
        var sort = Click(narrow ? Symbol("sort", 17, Subtle) : Row(7, Symbol("sort", 16, Subtle), Text(sortLabel, 12, Subtle)),
            sortLabel, () => { Prefs.Alphabetical = !Prefs.Alphabetical; Save(); RenderPage(); }, White, Pale, 8, new(9, 8), Line);
        sort.VerticalAlignment = V.Center;
        ToolTip.SetTip(sort, Prefs.Alphabetical ? "Výchozí řazení" : "Seřadit podle názvu");
        At(bar2, sort, 1);
        var compact = GlyphButton(Prefs.Compact ? "Zobrazit popisy" : "Kompaktní řádky", "list",
            () => { Prefs.Compact = !Prefs.Compact; Save(); RenderPage(); }, color: Prefs.Compact ? Violet : Subtle);
        compact.VerticalAlignment = V.Center;
        At(bar2, compact, 2).Margin = new(6, 0, 0, 0);
        At(center, bar2);
        var columns = GridOf(TableColumns, "*");
        columns.Margin = new(16, 0, 8, 0);
        At(columns, Text("Aplikace", 11.5, Subtle, FontWeight.Medium));
        if (!narrow) At(columns, Text("Platforma", 11.5, Subtle, FontWeight.Medium), 1);
        At(columns, Text("Verze", 11.5, Subtle, FontWeight.Medium), 2);
        At(center, Box(columns, Fog, border: Line), 0, 1).BorderThickness = new(0, 1);
        rows = Stack(0);
        At(center, resultsScroll = Scroll(rows), 0, 2);
        At(grid, center, 1, 1);
        inspector = Surface();
        At(grid, Box(inspector, Paint("#FCFCFF"), border: Line), 2, 1).BorderThickness = new(1, 0, 0, 0);
        PopulateDesk(true);
        return grid;
    }

    string TableColumns => narrow ? "*,0,53,35" : "*,125,73,36";

    void PopulateDesk(bool reveal = false)
    {
        if (rows == null || inspector == null || count == null || resultsScroll == null) return;
        var list = Results();
        rows.Children.Clear(); count.Text = list.Count.ToString();
        if (list.Count == 0) { rows.Children.Add(Empty(false)); inspector.Content = null; return; }
        var active = list.FirstOrDefault(e => e.App.Id == selection) ?? list[0];
        selection = active.App.Id;
        foreach (var item in list)
        {
            bool selected = selection == item.App.Id;
            var row = GridOf(TableColumns, "*"); row.Margin = new(13, 0, 8, 0);
            row.Height = Prefs.Compact ? 46 : 65;
            var name = GridOf("Auto,*", "*");
            var size = Prefs.Compact || narrow ? 30 : 37;
            At(name, Logo(item, size)).Margin = new(0, 0, 11, 0);
            var description = Stack(4, Text(item.App.Name, narrow ? 12 : 13.5, selected ? Violet : Ink, FontWeight.SemiBold));
            if (!Prefs.Compact) description.Children.Add(Text(narrow ? item.Platform : item.App.Description, 11.5, Subtle));
            description.VerticalAlignment = V.Center;
            At(name, description, 1).Margin = new(0, 0, 14, 0);
            var pick = Click(name, item.App.Name, () =>
            {
                if (selection == item.App.Id) { Details(item); return; }
                selection = item.App.Id; PopulateDesk();
            }, hover: Glass, radius: 0);
            At(row, pick);
            if (!narrow) At(row, Row(7, Symbol(item.App.Category, 14, Subtle), Text(item.Platform, 11.5, Subtle)), 1);
            bool pending = HasUpdate(item);
            var version = Text(item.Version.TrimStart('v'), 11.5, pending ? Violet : Subtle,
                pending ? FontWeight.Bold : FontWeight.Normal);
            if (pending) ToolTip.SetTip(version, "K dispozici je nová verze");
            At(row, version, 2);
            bool liked = Prefs.Favorites.Contains(item.App.Id);
            var pin = GlyphButton(liked ? "Odebrat z oblíbených" : "Přidat do oblíbených", liked ? "liked" : "heart",
                () => Favorite(item), color: liked ? Violet : Subtle, size: 16);
            pin.VerticalAlignment = V.Center;
            At(row, pin, 3);
            var shell = Box(row, selected ? Pale : White, border: selected ? Violet : Clear);
            shell.BorderThickness = new(3, 0, 0, 0);
            shell.PointerEntered += (_, _) => { if (!selected) shell.Background = Fog; };
            shell.PointerExited += (_, _) => { if (!selected) shell.Background = White; };
            shell.PointerPressed += (_, e) =>
            {
                if (e.GetPosition(row).X >= pick.Bounds.Right && e.GetPosition(row).X < pin.Bounds.Left)
                { selection = item.App.Id; PopulateDesk(); }
            };
            rows.Children.Add(shell);
            rows.Children.Add(LineAt());
            if (selected && reveal) Dispatcher.UIThread.Post(() => shell.BringIntoView(), DispatcherPriority.Loaded);
        }
        inspector.Content = Scroll(Box(Information(active, false), padding: new(narrow ? 15 : 25, 26)));
    }

    Control Empty(bool dark)
    {
        string message = category == "downloads" && query.Length == 0 ? "Zatím jste nic nestáhli."
            : category == "updates" && query.Length == 0 ? "Pro stažené soubory nejsou dostupné žádné aktualizace."
            : category == "favorites" && query.Length == 0 ? "Srdíčkem si připnete své první aplikace." : "Nenašli jsme žádnou aplikaci.";
        var stack = Stack(16, Symbol("search", 28, dark ? White : Subtle),
            Text(message, 14, dark ? White : Ink, FontWeight.SemiBold, true),
            ActionButton("Zobrazit všechny", "grid", () => SelectCategory("all")));
        stack.HorizontalAlignment = H.Center; stack.VerticalAlignment = V.Center; stack.Margin = new(10, 22);
        return stack;
    }
}
