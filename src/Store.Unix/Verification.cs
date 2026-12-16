using System.Security.Cryptography;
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
        try
        {
            Check(Prefs.Skin == "" && library.LoadedSource == "embedded", "Čistý izolovaný profil a vložený katalog");
            Check(Picture("dock/preview-dock.jpg") != null && Picture("dock/preview-desk.jpg") != null, "Náhledy obou rozhraní");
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
            var upgrade = example with { Name = "Zkušební balíček", Category = "pc", Kind = "portable-exe",
                Description = "Ukázkový soubor pro ověření aktualizace bez připojení k internetu.",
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
