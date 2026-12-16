using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using H = Avalonia.Layout.HorizontalAlignment;
using V = Avalonia.Layout.VerticalAlignment;

namespace Jirka.Store.Desktop;

internal sealed partial class StoreWindow
{
    bool choosingLanguage;
    bool NeedsLanguage => choosingLanguage || Prefs.Language is not ("en" or "cs");

    void StartRefresh()
    {
        if (Program.CheckDirectory != null || clock.IsEnabled) return;
        clock.Start();
        _ = Reload();
    }

    // An existing profile can already have a layout and favorites but no language.
    // Wait for this choice before displaying catalog messages or offering an update.
    void SelectLanguage(string language, string? pendingSource = null)
    {
        try { library.SetLanguage(language); }
        catch (Exception ex)
        {
            Notify((language == "en" ? "Could not save your language. " : "Jazyk se nepodařilo uložit. ") + ex.Message);
            return;
        }
        choosingLanguage = false;
        messageTimer.Stop();
        toast.Content = null;
        RenderPage();
        if (pendingSource != null)
        {
            // Keep any catalog URL the user has typed but not applied yet.
            Settings(pendingSource);
            return;
        }
        StartRefresh();
        OfferPendingUpdate();
    }

    Control LanguagePage()
    {
        var desktop = new Grid { Background = Paint("#F4F4FC") };
        var body = Stack(13);
        body.MaxWidth = 680;
        body.Margin = new(32, 18);
        body.VerticalAlignment = V.Center;
        var brand = Row(9, StoreMark(38), Text("Jirka Store", 20, Ink, FontWeight.Bold));
        brand.HorizontalAlignment = H.Center;
        brand.Margin = new(0, 0, 0, 14);
        body.Children.Add(brand);
        var title = Text("Choose your language", 30, Ink, FontWeight.Bold);
        var subtitle = Text("Vyberte jazyk", 22, Subtle, FontWeight.SemiBold);
        title.HorizontalAlignment = subtitle.HorizontalAlignment = H.Center;
        body.Children.Add(title);
        body.Children.Add(subtitle);
        var choices = GridOf("*,*", "*");
        choices.Margin = new(0, 17, 0, 14);

        void Choice(int column, string code, string name)
        {
            var row = GridOf("Auto,*,Auto", "*");
            At(row, Box(Text(code.ToUpperInvariant(), 15, Violet, FontWeight.Bold), Pale, 12, new(13, 12)));
            At(row, Text(name, 19, Ink, FontWeight.Bold), 1).Margin = new(16, 0, 0, 0);
            At(row, Symbol("next", 18, Violet), 2);
            var card = Click(row, name, () => SelectLanguage(code), White, Pale, 19, new(20, 23), Line);
            At(choices, card, column).Margin = new(8, 0);
        }

        Choice(0, "en", "English");
        Choice(1, "cs", "Čeština");
        body.Children.Add(choices);
        var hints = Stack(4, Text("You can change this later in Settings.", 13, Subtle),
            Text("Jazyk můžete později změnit v nastavení.", 13, Subtle));
        hints.HorizontalAlignment = H.Center;
        foreach (var line in hints.Children) line.HorizontalAlignment = H.Center;
        body.Children.Add(hints);
        desktop.Children.Add(body);
        return desktop;
    }

    Control LanguageSwitch(TextBox source)
    {
        var buttons = GridOf("*,*", "*");
        void Add(int column, string code, string label)
        {
            bool current = Prefs.Language == code;
            var button = ActionButton(label, current ? "check" : "language", () =>
            {
                if (!current) SelectLanguage(code, source.Text ?? "");
            }, current);
            Avalonia.Automation.AutomationProperties.SetHelpText(button, current
                ? StoreText.T("Vybraný jazyk", "Selected language")
                : StoreText.T("Změnit jazyk", "Change language"));
            At(buttons, button, column).Margin = column == 0 ? new(0, 0, 4, 0) : new(4, 0, 0, 0);
        }
        Add(0, "en", "English");
        Add(1, "cs", "Čeština");
        return buttons;
    }
}
