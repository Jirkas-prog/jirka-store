using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Widget;
using Jirka.Store;

namespace Jirka.Store.AndroidApp;

public sealed partial class MainActivity
{
    const string OfferedCode = "store-update-offered";
    AlertDialog? updateDialog;
    StoreApp? pendingOffer, awaitingPermission;
    long permissionDeadline;

    bool CanUpdateStore(StoreApp app)
    {
        if (!StoreUpdate.IsOfficial(app, loadedSource) || source.Text?.Trim() != loadedSource ||
            !catalog.Apps.Any(a => ReferenceEquals(a, app))) return false;
        long installed = InstalledVersion(app, out _);
        return installed > 0 && installed < app.VersionCode;
    }

    void OfferStoreUpdate(StoreApp app, bool manual)
    {
        if (destroyed || IsFinishing || !foreground || busy || updateDialog != null || !CanUpdateStore(app)) return;
        var prefs = GetPreferences(FileCreationMode.Private)!;
        if (!manual && prefs.GetLong(OfferedCode, 0) >= app.VersionCode) return;

        string message = $"Chcete stáhnout a nainstalovat Jirka Store {app.Version}?\n\n" +
            "Android vás požádá o potvrzení instalace. Při prvním použití může být potřeba povolit instalace z Jirka Store.\n\n" +
            "Po aktualizaci může být nutné klepnout na „Otevřít“ nebo na ikonu obchodu.";
        var dialog = new AlertDialog.Builder(this)!
            .SetTitle("Nová verze Jirka Store")!
            .SetMessage(message)!
            .SetPositiveButton("Aktualizovat", async (_, _) => await InstallConfirmedUpdate(app))!
            .SetNegativeButton("Později", (_, _) => { })!
            .Create()!;
        dialog.DismissEvent += (_, _) => { if (ReferenceEquals(updateDialog, dialog)) updateDialog = null; };
        dialog.Show();
        updateDialog = dialog;
        prefs.Edit()!.PutLong(OfferedCode, app.VersionCode)!.Apply();
    }

    async Task InstallConfirmedUpdate(StoreApp app)
    {
        if (!foreground || destroyed || busy || !CanUpdateStore(app)) return;
        try { await Install(app); }
        catch (Exception ex)
        {
            awaitingPermission = null;
            pendingProgress = "Aktualizace se nezdařila. " + ex.Message;
            if (foreground && !destroyed && !IsFinishing)
                new AlertDialog.Builder(this)!.SetTitle("Jirka Store")!.SetMessage(pendingProgress)!
                    .SetPositiveButton("OK", (_, _) => { })!.Show();
        }
    }

    void ResumeStoreUpdate()
    {
        if (!foreground || destroyed || busy || IsFinishing) return;
        // Only resume a recent, explicitly approved request in this activity.
        // Never reconstruct an installation from disk after process death.
        if (awaitingPermission is { } approved)
        {
            awaitingPermission = null;
            if (SystemClock.ElapsedRealtime() <= permissionDeadline && PackageManager!.CanRequestPackageInstalls())
                _ = InstallConfirmedUpdate(approved);
            else
                pendingProgress = "Aktualizace se nespustila. Na kartě Jirka Store ji můžete spustit znovu.";
            return;
        }
        if (pendingOffer is { } offer)
        {
            pendingOffer = null;
            if (SystemClock.ElapsedRealtime() < nextCheck) OfferStoreUpdate(offer, manual: false);
        }
    }

    void NotifyInstalledVersion()
    {
        using var info = PackageManager!.GetPackageInfo(StoreUpdate.Package, PackageInfoFlags.MetaData)!;
        var prefs = GetPreferences(FileCreationMode.Private)!;
        long seen = prefs.GetLong("store-last-opened", 0);
        if (seen >= info.LongVersionCode) return;
        prefs.Edit()!.PutLong("store-last-opened", info.LongVersionCode)!.Apply();
        if (seen > 0 || info.LastUpdateTime > info.FirstInstallTime)
            Toast.MakeText(this, $"Jirka Store byl aktualizován na verzi {info.VersionName}.", ToastLength.Long)!.Show();
    }
}
