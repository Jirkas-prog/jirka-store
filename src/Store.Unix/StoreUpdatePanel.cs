using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media;
using Avalonia.Threading;
using static Jirka.Store.StoreText;

namespace Jirka.Store.Desktop;

internal sealed partial class StoreWindow
{
    const string Releases = "https://github.com/Jirkas-prog/jirka-store/releases/latest";
    readonly HashSet<string> offeredVersions = new(StringComparer.Ordinal);
    Entry? pendingStore;
    bool committingUpdate;
    Entry? OfficialStore => !library.Custom && library.Source == CatalogIO.DesktopSource
        ? library.StoreUpdate : null;

    bool IsStoreUpdate(Entry item) => item.App.Id is "jirka-store-linux" or "jirka-store-macos" or "jirka-store-windows"
        && ReferenceEquals(OfficialStore, item);

    void OfferPendingUpdate()
    {
        if (pendingStore is not { } item || NeedsLanguage || overlay.IsVisible || Prefs.Skin == "" || transfer != null || refreshing) return;
        pendingStore = null;
        if (IsCurrent(item) && IsStoreUpdate(item) && !offeredVersions.Contains(item.App.Version)) AskStoreUpdate(item);
    }

    void AskStoreUpdate(Entry item)
    {
        if (!IsStoreUpdate(item) || !CheckCurrent(item) || transfer != null) return;
        if (refreshing) { Notify(T("Vyčkejte na dokončení kontroly katalogu.", "Wait for the catalog check to finish.")); return; }
        offeredVersions.Add(item.App.Version);
        pendingStore = null;
        var actions = GridOf("*,2*", "*");
        At(actions, ActionButton(T("Později", "Later"), "clock", ClosePanel)).Margin = new(0, 0, 6, 0);
        At(actions, ActionButton(T("Aktualizovat a restartovat", "Update and restart"), "update", () => _ = UpdateStore(item), true), 1);
        Panel(T("Nová verze Jirka Store", "Jirka Store update available"), Stack(15,
            Row(14, Logo(item, 48), Stack(4, Text("Jirka Store " + item.Version, 18, Ink, FontWeight.Bold),
                Text(T("Nyní používáte verzi ", "Current version ") + UnixUpdate.Version, 13, Subtle))),
            Text(T("Stáhnout ověřené vydání z GitHubu, nahradit aplikaci a znovu ji spustit? Vaše nastavení i stažené soubory zůstanou zachované.", "Download the verified release from GitHub, replace the app and restart? Your settings and downloads will be kept."),
                14, Ink, wrap: true),
            Text(T("Po odložení najdete nabídku v části Aktualizace.", "If you choose Later, you can return to this offer under Updates."), 13, Subtle, wrap: true),
            ActionButton(T("Zobrazit vydání na GitHubu", "View release on GitHub"), "link", () => OpenLink(Releases)), actions), 540);
    }

    async Task UpdateStore(Entry item)
    {
        if (Program.CheckDirectory != null || transfer != null || refreshing || !IsStoreUpdate(item) || !CheckCurrent(item)) return;
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        transfer = cancel;
        var label = Text(T("Připravuji aktualizaci…", "Preparing update…"), 14, Ink, wrap: true);
        void Stop() { if (!committingUpdate) cancel.Cancel(); }
        var stop = ActionButton(T("Zrušit", "Cancel"), "close", Stop);
        var title = T("Aktualizace Jirka Store", "Updating Jirka Store");
        Panel(title, Stack(15, label, Activity(title), stop), 520, Stop);
        string status = label.Text!;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        timer.Tick += (_, _) => label.Text = Volatile.Read(ref status);
        timer.Start();
        bool restarted = false;
        try
        {
            using var update = UnixUpdate.Open();
            var token = cancel.Token;
            var version = item.App.Version;
            await Task.Run(async () =>
            {
                string archive = await StoreRelease.DownloadAsync(version, update.DownloadDirectory,
                    message => Volatile.Write(ref status, message), token);
                Volatile.Write(ref status, T("Kontroluji obsah balíčku a připravuji novou verzi…", "Checking the package and preparing the new version…"));
                await update.Prepare(archive, version, token);
            }, token);
            token.ThrowIfCancellationRequested();
            if (!IsCurrent(item) || !IsStoreUpdate(item)) throw new OperationCanceledException();
            committingUpdate = true;
            timer.Stop();
            stop.IsVisible = false;
            label.Text = T("Spouštím novou verzi. Čekám na potvrzení, že se otevřela.", "Starting the new version and waiting for it to confirm startup.");
            await update.Activate(version);
            restarted = true;
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested)
        {
            ClosePanel();
            Notify(T("Aktualizace byla zrušena. Původní verze zůstala zachovaná.", "Update canceled. Your original version is unchanged."));
        }
        catch (Exception ex)
        {
            string reason = ex switch
            {
                UnauthorizedAccessException => T("Do složky aplikace nelze zapisovat.", "You don’t have permission to write to the app folder."),
                OperationCanceledException => T("Vypršel čas na ověření aktualizace.", "The update verification timed out."),
                EntryPointNotFoundException or DllNotFoundException => T("Systém nepodporuje bezpečnou výměnu souborů.", "This system does not support safe file replacement."),
                _ => ex.Message
            };
            Panel(T("Aktualizace se nezdařila", "Update failed"), Stack(14, Text(reason, 14, Ink, wrap: true),
                Text(T("Jirka Store dál běží. Vydání lze stáhnout ručně a rozbalit do nové složky, do které máte právo zapisovat.", "Jirka Store is still running. You can download the release manually and extract it to a new folder you can write to."),
                    13, Subtle, wrap: true),
                ActionButton(T("Otevřít vydání na GitHubu", "Open release on GitHub"), "link", () => OpenLink(Releases), true),
                ActionButton(T("Zavřít", "Close"), "close", ClosePanel)), 510);
        }
        finally
        {
            timer.Stop();
            transfer = null;
            committingUpdate = false;
        }
        if (restarted) ((IClassicDesktopStyleApplicationLifetime)Application.Current!.ApplicationLifetime!).Shutdown(0);
    }
}
