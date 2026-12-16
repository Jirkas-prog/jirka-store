using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media;
using Avalonia.Threading;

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
        if (pendingStore is not { } item || overlay.IsVisible || Prefs.Skin == "" || transfer != null || refreshing) return;
        pendingStore = null;
        if (IsCurrent(item) && IsStoreUpdate(item) && !offeredVersions.Contains(item.App.Version)) AskStoreUpdate(item);
    }

    void AskStoreUpdate(Entry item)
    {
        if (!IsStoreUpdate(item) || !CheckCurrent(item) || transfer != null) return;
        if (refreshing) { Notify("Vyčkejte na dokončení kontroly katalogu."); return; }
        offeredVersions.Add(item.App.Version);
        pendingStore = null;
        var actions = GridOf("*,2*", "*");
        At(actions, ActionButton("Později", "clock", ClosePanel)).Margin = new(0, 0, 6, 0);
        At(actions, ActionButton("Aktualizovat a restartovat", "update", () => _ = UpdateStore(item), true), 1);
        Panel("Nová verze Jirka Store", Stack(15,
            Row(14, Logo(item, 48), Stack(4, Text("Jirka Store " + item.Version, 18, Ink, FontWeight.Bold),
                Text("Nyní používáte verzi " + UnixUpdate.Version, 13, Subtle))),
            Text("Stáhnout ověřené vydání z GitHubu, nahradit aplikaci a znovu ji spustit? Vaše nastavení i stažené soubory zůstanou zachované.",
                14, Ink, wrap: true),
            Text("Po odložení najdete nabídku v části Aktualizace.", 13, Subtle, wrap: true),
            ActionButton("Zobrazit vydání na GitHubu", "link", () => OpenLink(Releases)), actions), 540);
    }

    async Task UpdateStore(Entry item)
    {
        if (Program.CheckDirectory != null || transfer != null || refreshing || !IsStoreUpdate(item) || !CheckCurrent(item)) return;
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        transfer = cancel;
        var label = Text("Připravuji aktualizaci…", 14, Ink, wrap: true);
        void Stop() { if (!committingUpdate) cancel.Cancel(); }
        var stop = ActionButton("Zrušit", "close", Stop);
        Panel("Aktualizace Jirka Store", Stack(15, label, new ProgressBar { IsIndeterminate = true }, stop), 520, Stop);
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
                Volatile.Write(ref status, "Kontroluji obsah balíčku a připravuji novou verzi…");
                await update.Prepare(archive, version, token);
            }, token);
            token.ThrowIfCancellationRequested();
            if (!IsCurrent(item) || !IsStoreUpdate(item)) throw new OperationCanceledException();
            committingUpdate = true;
            timer.Stop();
            stop.IsVisible = false;
            label.Text = "Spouštím novou verzi. Čekám na potvrzení, že se otevřela.";
            await update.Activate(version);
            restarted = true;
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested)
        {
            ClosePanel();
            Notify("Aktualizace byla zrušena. Původní verze zůstala zachovaná.");
        }
        catch (Exception ex)
        {
            string reason = ex switch
            {
                UnauthorizedAccessException => "Do složky aplikace nelze zapisovat.",
                OperationCanceledException => "Vypršel čas na ověření aktualizace.",
                EntryPointNotFoundException or DllNotFoundException => "Systém nepodporuje bezpečnou výměnu souborů.",
                _ => ex.Message
            };
            Panel("Aktualizace se nezdařila", Stack(14, Text(reason, 14, Ink, wrap: true),
                Text("Jirka Store dál běží. Vydání lze stáhnout ručně a rozbalit do nové složky, do které máte právo zapisovat.",
                    13, Subtle, wrap: true),
                ActionButton("Otevřít vydání na GitHubu", "link", () => OpenLink(Releases), true),
                ActionButton("Zavřít", "close", ClosePanel)), 510);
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
