using System.Drawing.Drawing2D;
using WorkFlow;
using static Jirka.Store.StoreText;

namespace Jirka.Store.Desktop;

internal sealed partial class StoreWindow
{
    bool PickingLanguage => Prefs.Language is not ("en" or "cs");

    void SetUiLanguage(string language)
    {
        if (language is not ("en" or "cs")) return;
        // SetLanguage commits the preference before changing the shared catalog locale.
        library.SetLanguage(language);
        search.AccessibleName = T("Hledat aplikaci", "Search for an app");
        scroll.AccessibleName = T("Posunout obsah", "Scroll content");
        dockTip.RemoveAll();
        status = library.LoadedSource == "embedded" ? T("Přibalený katalog", "Bundled catalog") :
            library.Custom ? T("Vlastní katalog", "Custom catalog") : T("Uložený katalog", "Saved catalog");
        search.Invalidate();
        hover = focusId = "";
        ActiveControl = null;
        UpdateResults();
    }

    void PickLanguage(string language)
    {
        if (!PickingLanguage) return;
        SetUiLanguage(language);
        choosing = Prefs.Skin == "";
        ResetScroll();
        UpdateResults();
        if (!choosing) StartUpdates();
    }

    void DrawLanguageChooser()
    {
        scroll.Visible = false;
        using var bg = new LinearGradientBrush(clipArea, Prefs.Dark ? C("16162B") : C("F8F8FF"),
            Prefs.Dark ? C("24203D") : C("E7E5F8"), 65f);
        g.FillRectangle(bg, clipArea);
        int middle = width / 2, top = (height - 366) / 2;
        var storeIcon = new Rectangle(middle - 73, top + 1, 36, 36);
        Bag(storeIcon.X, storeIcon.Y, storeIcon.Width);
        Label("Jirka Store", new(middle - 27, top, 136, 38), 21, Ink, true);
        Label("Choose your language", new(0, top + 58, width, 54), 36, Ink, true, StringAlignment.Center);
        Label("Vyberte si jazyk", new(0, top + 113, width, 35), 21, Muted, false, StringAlignment.Center);

        void Choice(string key, string language, string action, string note, int x)
        {
            var card = new Rectangle(x, top + 177, 337, 160);
            bool hot = Hotspot("lang-" + key, language + " · " + action, card, () => PickLanguage(key));
            Shadow(card, 21, 12, 6, 3);
            Box(card, Panel, 21, hot ? Accent : Line);
            var badge = new Rectangle(x + 24, card.Y + 24, 55, 55);
            Box(badge, Wash, 15);
            Label(key.ToUpperInvariant(), badge, 18, Accent, true, StringAlignment.Center);
            Label(language, new(x + 95, card.Y + 22, 225, 54), 25, Ink, true);
            Label(action, new(x + 24, card.Y + 97, 234, 38), 16, Accent, true);
            var arrow = new Rectangle(card.Right - 62, card.Y + 97, 38, 38);
            Box(arrow, hot ? ActionColor : Wash, 19);
            Glyph("\uE72A", arrow, 17, hot ? Color.White : Accent);
            Label(note, new(x - 8, card.Bottom + 18, card.Width + 16, 29), 14, Muted, false, StringAlignment.Center);
        }

        Choice("en", "English", "Continue in English", "You can change this in Settings.", middle - 349);
        Choice("cs", "Čeština", "Pokračovat v češtině", "Jazyk můžete změnit v nastavení.", middle + 12);
    }
}

internal sealed class Confirmation : Form
{
    internal Confirmation(Icon icon, string message)
    {
        Style.Window(this, "Jirka Store");
        Icon = icon;
        ShowInTaskbar = MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimumSize = Size.Empty;
        int available = Math.Min(380, Screen.FromPoint(Cursor.Position).WorkingArea.Height / 2);
        var text = Style.Label(message);
        text.ForeColor = Style.Ink;
        text.MaximumSize = new Size(460, 0);
        int height = Math.Clamp(text.GetPreferredSize(new Size(460, 0)).Height + 10, 55, available);
        ClientSize = new Size(535, height + 96);
        var body = Style.Layout(this, -1, 44);
        var content = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        content.Controls.Add(text);
        var yes = Style.Button(T("Ano", "Yes"), true);
        var no = Style.Button(T("Ne", "No"));
        yes.DialogResult = DialogResult.Yes;
        no.DialogResult = DialogResult.No;
        var actions = Style.Actions(no, yes);
        actions.FlowDirection = FlowDirection.RightToLeft;
        body.Controls.Add(content, 0, 0);
        body.Controls.Add(actions, 0, 1);
        Controls.Add(body);
        CancelButton = no;
        ActiveControl = no;
    }
}
