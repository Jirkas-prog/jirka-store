using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Jirka.Store.Desktop;

internal sealed partial class StoreWindow
{
    async Task Verify(string folder)
    {
        int exitCode = 1;
        string log = Path.Combine(folder, "verify.txt");
        void Check(bool ok, string step)
        {
            if (!ok) throw new InvalidOperationException(step);
            File.AppendAllText(log, "OK " + step + Environment.NewLine);
        }
        async Task Settle()
        {
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
            UpdateLayout();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick(2);
        }
        async Task Capture(string name)
        {
            await Settle();
            using var frame = this.CaptureRenderedFrame() ?? throw new InvalidOperationException("Vykreslení snímku selhalo.");
            frame.Save(Path.Combine(folder, name + ".png"));
            Check(frame.PixelSize.Width >= 810 && frame.PixelSize.Height >= 580, name);
        }
        async Task Hit(string label)
        {
            await Settle();
            var region = overlay.IsVisible ? overlay : main;
            var target = region.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => AutomationProperties.GetName(b) == label)
                ?? throw new InvalidOperationException("Chybí tlačítko " + label);
            var position = target.TranslatePoint(new Point(target.Bounds.Width / 2, target.Bounds.Height / 2), this)
                ?? throw new InvalidOperationException(label);
            this.MouseMove(position);
            this.MouseDown(position, MouseButton.Left); this.MouseUp(position, MouseButton.Left);
            this.MouseMove(new Point(2, 2));
            await Settle();
        }
        bool ButtonNamed(string name) => (overlay.IsVisible ? overlay : main).GetVisualDescendants()
            .OfType<Button>().Any(b => AutomationProperties.GetName(b) == name);
        bool Shows(string caption) => (overlay.IsVisible ? overlay : main).GetVisualDescendants()
            .OfType<TextBlock>().Any(t => t.Text == caption);
        try
        {
            Check(Prefs.Skin == "" && library.LoadedSource == "embedded", "Čistý izolovaný profil a vložený katalog");
            Check(Picture("dock/preview-dock.jpg") != null && Picture("dock/preview-desk.jpg") != null, "Náhledy obou rozhraní");
            await Capture("language");
            Check(NeedsLanguage && ButtonNamed("English") && ButtonNamed("Čeština") &&
                !ButtonNamed("Dok") && !ButtonNamed("Dock") && search == null, "Volba jazyka má přednost před vzhledem");
            await Hit("English");
            Check(StoreText.English && new Library(folder, true).Settings.Language == "en" && Prefs.Skin == "" &&
                ButtonNamed("Dock") && ButtonNamed("Workspace"), "English saved before layout selection");
            await Capture("welcome-en");
            await Hit("Change language");
            await Hit("Čeština");
            Check(!StoreText.English && new Library(folder, true).Settings.Language == "cs" &&
                ButtonNamed("Dok") && ButtonNamed("Pracovní stůl"), "Změna jazyka přímo při výběru vzhledu");
            await Capture("welcome");
            await Hit("Dok");
            Check(Prefs.Skin == "dock" && new Library(folder, true).Settings.Skin == "dock", "Uložená volba Doku");
            await Capture("dock");
            await Hit("Další strana");
            Check(page == 1, "Stránkování");
            await Hit("Linux");
            Check(Results().Any(e => e.App.Id == "jirka-store-linux") && Results().All(e => e.App.Category == "linux"), "Linux");
            await Hit("macOS");
            Check(Results().Any(e => e.App.Id == "jirka-store-macos") && Results().All(e => e.App.Category == "macos"), "macOS");
            await Hit("Vše");
            search!.Text = "slozky";
            await Settle();
            Check(query == "slozky" && Library.SearchKey("Složky") == "SLOZKY", "Hledání bez diakritiky");
            search.Text = "O-Leaf";
            await Settle();
            var oleaf = Results().Single(e => e.App.Id == "oleaf-ha");
            await Hit("O-Leaf");
            Check(overlay.IsVisible && Screenshot(oleaf) != null && CatalogIO.Https(Library.RepositoryAction(oleaf.App)).Host == "my.home-assistant.io", "Detail O-Leaf a My Home Assistant");
            await Capture("oleaf");
            await Hit("Přidat do oblíbených"); await Hit("Zavřít");
            Check(new Library(folder, true).Settings.Favorites.Contains("oleaf-ha"), "Perzistence oblíbených");
            await Hit("Oblíbené");
            Check(Results().Single() == oleaf, "Filtr oblíbených");
            await Hit("Vše");
            await Hit("Laguna");
            Check(Prefs.Tone == 1, "Tapeta Laguna");
            await Capture("laguna");
            await Hit("Meruňka");
            Check(Prefs.Tone == 2, "Tapeta Meruňka");
            await Hit("Nastavení");
            await Hit("Pracovní stůl");
            var reopened = new Library(folder, true);
            reopened.StartOffline();
            Check(Prefs.Skin == "desk" && reopened.Settings.Skin == "desk" && reopened.Settings.Tone == 2 &&
                  reopened.Filter("favorites", "").Single().App.Id == "oleaf-ha", "Přepnutí stylu a načtení existujícího profilu s oblíbenými");
            await Capture("desk");
            // Simulate an upgrade from a version that only saved the layout and favorites.
            var profile = Path.Combine(folder, "desktop.json");
            var legacy = JsonNode.Parse(File.ReadAllText(profile))!.AsObject();
            legacy.Remove("language");
            File.WriteAllText(profile, legacy.ToJsonString());
            var previous = new Library(folder, true);
            Prefs.Language = previous.Settings.Language;
            RenderPage();
            await Settle();
            Check(Prefs.Language == "" && previous.Settings.Skin == "desk" && NeedsLanguage && search == null &&
                ButtonNamed("English") && !ButtonNamed("Nastavení"), "Aktualizace staršího profilu vyžádá jazyk před otevřením katalogu");
            await Hit("English");
            var migrated = new Library(folder, true).Settings;
            Check(migrated.Language == "en" && migrated.Skin == "desk" && migrated.Tone == 2 &&
                  migrated.Favorites.Contains("oleaf-ha") && ButtonNamed("Settings") && ButtonNamed("Downloads") &&
                  search != null && AutomationProperties.GetName(search) == "Search the catalog",
                  "Upgrade preserves the workspace, wallpaper and favorites, including accessible search");
            await Capture("desk-en");
            await Hit("Settings");
            Check(ButtonNamed("Workspace") && ButtonNamed("Dock") && Shows("Language") && Shows("Catalog source"),
                "English settings with both layouts");
            await Capture("settings-en");
            await Hit("Dock");
            Check(ButtonNamed("Full catalog") && ButtonNamed("Next page") &&
                AutomationProperties.GetName(search!) == "Search the Dock", "English Dock controls and accessible search");
            await Capture("dock-en");
            await Hit("Full catalog");
            Check(overlay.GetVisualDescendants().OfType<TextBox>().Any(t =>
                AutomationProperties.GetName(t) == "Search all apps"), "English catalog search");
            await Hit("Close");
            Details(oleaf);
            await Settle();
            Check(ButtonNamed("Remove from favorites") && ButtonNamed("Add repository") &&
                ButtonNamed("Enlarge preview") && Shows("About this app"), "English Home Assistant detail and favorite action");
            await Capture("oleaf-en");
            await Hit("Close");
            await Hit("Settings");
            const string pendingUrl = "https://example.invalid/unapplied";
            overlay.GetVisualDescendants().OfType<TextBox>().Single().Text = pendingUrl;
            await Hit("Čeština");
            Check(!StoreText.English && ButtonNamed("Pracovní stůl") && Shows("Jazyk") &&
                overlay.GetVisualDescendants().OfType<TextBox>().Single().Text == pendingUrl && Prefs.Source != pendingUrl,
                "Přepnutí jazyka zachová rozepsanou adresu bez použití nového katalogu");
            await Hit("Pracovní stůl");
            await Hit("Linux");
            Check(selection == "jirka-store-linux" && Screenshot(Results().First()) != null, "Detail pro Linux");
            await Hit("macOS");
            Check(selection == "jirka-store-macos" && Screenshot(Results().First()) != null, "Detail pro macOS");
            await Hit("Home Assistant");
            Check(category == "homeassistant" && rows!.Children.Count > 0, "Navigace Pracovního stolu");
            await Hit("Kompaktní řádky");
            Check(Prefs.Compact, "Kompaktní řádky");
            Width = 860; Height = 625; await Task.Delay(170); await Capture("desk-small");
            SelectCategory("all"); SetSkin("dock"); await Capture("dock-small");

            string source = Path.Combine(folder, "package-test");
            Directory.CreateDirectory(source);
            var bytes = "Jirka Store offline verification"u8.ToArray();
            var example = new StoreApp { Id = "check", Url = "sample.bin", Sha256 = Convert.ToHexString(SHA256.HashData(bytes)) };
            File.WriteAllBytes(Path.Combine(source, example.Url), bytes);
            string dest = Path.Combine(source, "saved.bin"), file = Path.Combine(source, "catalog.json");
            await SavePackage(example, file, dest, false, null, default);
            Check(File.ReadAllBytes(dest).SequenceEqual(bytes), "Uložení balíčku s kontrolním součtem");
            bool rejected = false;
            try { await SavePackage(example with { Sha256 = new string('0', 64) }, file, dest, true, null, default); }
            catch (InvalidDataException) { rejected = true; }
            Check(rejected && File.ReadAllBytes(dest).SequenceEqual(bytes) && !Directory.EnumerateFiles(source, "*.part").Any(),
                "Odmítnutí chybného SHA-256 bez poškození souboru");

            var nextBytes = "Verified second version"u8.ToArray();
            File.WriteAllBytes(Path.Combine(source, example.Url), nextBytes);
            var upgrade = example with { Name = "Zkušební balíček", NameEn = "Test package", Category = "pc", Kind = "portable-exe",
                Description = "Ukázkový soubor pro ověření aktualizace bez připojení k internetu.",
                DescriptionEn = "A sample file for testing updates offline.",
                EntryPoint = "check.exe", Version = "2.0.0", Sha256 = Convert.ToHexString(SHA256.HashData(nextBytes)) };
            string storeId = OperatingSystem.IsMacOS() ? "jirka-store-macos" :
                OperatingSystem.IsLinux() ? "jirka-store-linux" : "jirka-store-windows";
            int storeIndex = library.Entries.FindIndex(e => e.App.Id == storeId);
            var store = library.Entries[storeIndex];
            var offered = store with { App = store.App with { Version = "9.9.9" } };
            library.Entries[storeIndex] = offered;
            bool ShowsStoreNotice() => main.GetVisualDescendants().OfType<Button>().Any(b =>
                AutomationProperties.GetName(b) == "Nová verze Jirka Store" && b.Bounds.Width > 100);
            int mediaIndex = library.Entries.FindIndex(e => e.App.Id == "oleaf-ha");
            var mediaApp = oleaf.App with { SourceRepo = "home-assistant-addons",
                IconUrl = "https://raw.githubusercontent.com/Jirkas-prog/home-assistant-addons/main/oleaf/icon.png" };
            var originalIcon = Picture("icon/oleaf-ha.png");
            library.Entries[mediaIndex] = oleaf with { App = mediaApp };
            var mediaFile = GitHubIndex.MediaPath(mediaApp, folder, true)!;
            Directory.CreateDirectory(Path.GetDirectoryName(mediaFile)!);
            File.WriteAllBytes(mediaFile, "invalid image"u8.ToArray());
            Check(originalIcon != null && Picture("icon/oleaf-ha.png") == originalIcon,
                "Poškozená stažená ikona použije vestavěný obrázek");
            using (var iconStream = Library.Resource("icon/jirka-store-windows.png"))
            using (var cachedIcon = File.Create(mediaFile)) iconStream.CopyTo(cachedIcon);
            Check(Picture("icon/oleaf-ha.png") is { } updatedIcon && updatedIcon != originalIcon
                && Picture("icon/oleaf-ha.png") == updatedIcon, "Dynamická ikona se načte a používá mezipaměť podle cesty");
            library.Entries[mediaIndex] = oleaf;
            var pending = new Entry(upgrade, "", false);
            library.Entries.Add(pending);
            DownloadIndex[upgrade.Id] = new("1.0.0", dest);
            DownloadIndex[oleaf.App.Id] = new("0.0.1", dest);
            RenderPage();
            await Hit("Aktualizace");
            Check(category == "updates" && Results().Count == 2 && Results().Contains(pending) && Results().Contains(offered)
                && !HasUpdate(oleaf), "Dok nabízí aktualizaci obchodu i souborů a vynechá doplňky HA");
            Check(ShowsStoreNotice(), "Dok zobrazuje novou verzi obchodu samostatně");
            await Capture("dock-updates");
            pendingStore = offered;
            choosingLanguage = true;
            OfferPendingUpdate();
            Check(!overlay.IsVisible && pendingStore == offered, "Dotaz na aktualizaci nepřeruší volbu jazyka");
            choosingLanguage = false;
            OfferPendingUpdate();
            await Settle();
            Check(overlay.IsVisible && overlay.GetVisualDescendants().OfType<Button>().Any(b =>
                AutomationProperties.GetName(b) == "Aktualizovat a restartovat"), "Dotaz na aktualizaci a restart");
            await Hit("Později");
            pendingStore = offered;
            OfferPendingUpdate();
            Check(!overlay.IsVisible, "Odložená verze se automaticky znovu nenabídne");
            await Hit("Nová verze Jirka Store");
            Check(overlay.IsVisible, "I odloženou verzi lze znovu vybrat ručně");
            await Hit("Později");
            selection = pending.App.Id;
            SetSkin("desk");
            await Settle();
            Check(Results().Contains(pending) && main.GetVisualDescendants().OfType<Button>().Any(b =>
                AutomationProperties.GetName(b) == "Stáhnout novou verzi"), "Pracovní stůl nabízí ověřenou aktualizaci");
            Check(ShowsStoreNotice(), "Pracovní stůl zobrazuje samostatnou nabídku aktualizace obchodu");
            await Capture("desk-updates");
            Details(offered);
            await Hit("Aktualizovat Store");
            Check(overlay.GetVisualDescendants().OfType<Button>().Any(b => AutomationProperties.GetName(b) == "Později"),
                "Ruční aktualizace z detailu vyžaduje potvrzení");
            await Hit("Později");
            await Hit("Nastavení");
            await Hit("English");
            await Hit("Close");
            Check(ButtonNamed("Test package") && Shows("A sample file for testing updates offline.") &&
                Results("all", "sample file").Contains(pending), "Translated app title, description and search index");
            await Hit("Jirka Store update available");
            Check(Shows("Jirka Store update available") && ButtonNamed("Update and restart") &&
                ButtonNamed("View release on GitHub") && ButtonNamed("Later"), "English update confirmation and release link");
            await Capture("update-en");
            await Hit("Later");
            await Hit("Settings");
            await Hit("Čeština");
            await Hit("Zavřít");
            library.Entries[storeIndex] = store;
            bool kept = false;
            try { await SavePackage(upgrade, file, dest, false, null, default); }
            catch (IOException) { kept = true; }
            Check(kept && File.ReadAllBytes(dest).SequenceEqual(bytes), "Aktualizace nepřepíše archiv původní verze");
            var nextFile = Path.Combine(source, "check-2.0.0.exe");
            await SavePackage(upgrade, file, nextFile, false, null, default, () => IsCurrent(pending));
            DownloadIndex[upgrade.Id] = new(upgrade.Version, nextFile);
            Check(Results().Count == 0 && File.ReadAllBytes(nextFile).SequenceEqual(nextBytes)
                && File.ReadAllBytes(dest).SequenceEqual(bytes), "Nová verze vedle původní zmizí z filtru aktualizací");
            DownloadIndex[upgrade.Id] = new("invalid", nextFile);
            Check(!HasUpdate(pending), "Poškozené místní číslo verze nezablokuje katalog");
            DownloadIndex[upgrade.Id] = new("1.0.0", Path.Combine(source, "missing.bin"));
            Check(!HasUpdate(pending), "Odstraněný soubor se nenabízí k aktualizaci");
            DownloadIndex[upgrade.Id] = new("1.0.0", dest);

            var link = new StoreApp { Id = "web-check", Name = "Zkušební odkaz", Category = "web",
                Kind = "link", InstallUrl = "https://example.org/project" };
            var custom = new Catalog { Apps = [upgrade, link, offered.App] };
            CatalogIO.WriteAtomic(file, custom);
            await Reload(file);
            Check(library.Custom && OfficialStore == null && !IsCurrent(pending) && Results("updates", "").Count == 0,
                "Vlastní katalog nesdílí stažené balíčky se shodným ID z jiného zdroje");
            var remote = library.Entries.Single(e => e.App.Id == link.Id);
            Primary(remote);
            await Settle();
            var addresses = overlay.GetVisualDescendants().OfType<SelectableTextBlock>().Select(t => t.Text).ToList();
            Check(overlay.IsVisible && addresses.Contains(file) && addresses.Contains(link.InstallUrl),
                "Odkaz z vlastního katalogu vyžaduje potvrzení zdroje a cíle");
            await Hit("Zrušit");
            Check(!overlay.IsVisible, "Odmítnutí odkazu zavře potvrzení");
            var local = library.Entries.Single(e => e.App.Id == upgrade.Id);
            Primary(local);
            await Settle();
            Check(overlay.GetVisualDescendants().OfType<SelectableTextBlock>().Any(x => x.Text == Path.Combine(source, upgrade.Url)),
                "Potvrzení stažení ukazuje úplnou cílovou cestu vlastního zdroje");
            ClosePanel();
            bool acted = false;
            ConfirmTarget(remote, link.InstallUrl, "Pokračovat", () => acted = true);
            await Settle();
            var staleConfirm = overlay.GetVisualDescendants().OfType<Button>().Single(b => AutomationProperties.GetName(b) == "Pokračovat");
            string another = Path.Combine(source, "second.json");
            CatalogIO.WriteAtomic(another, custom);
            await Reload(another);
            staleConfirm.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Check(!acted && !IsCurrent(local), "Po změně zdroje staré potvrzení nic neotevře");
            var cancelledFile = Path.Combine(source, "stale.bin");
            bool cancelled = false;
            try { await SavePackage(upgrade, file, cancelledFile, false, null, default, () => IsCurrent(local)); }
            catch (OperationCanceledException) { cancelled = true; }
            Check(cancelled && !File.Exists(cancelledFile) && !Directory.EnumerateFiles(source, "*.part").Any(),
                "Stažení ze starého katalogu se před uložením zruší a uklidí");
            await UnixUpdate.VerifyInIsolation(Check);
            exitCode = 0;
        }
        catch (Exception ex) { File.AppendAllText(log, ex.ToString()); Console.Error.WriteLine(ex); }
        finally { ((IClassicDesktopStyleApplicationLifetime)Application.Current!.ApplicationLifetime!).Shutdown(exitCode); }
    }
}
