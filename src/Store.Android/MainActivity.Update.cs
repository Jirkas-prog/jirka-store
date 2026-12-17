using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Widget;
using Jirka.Store;
using L = Jirka.Store.AndroidApp.PhoneText;

namespace Jirka.Store.AndroidApp;

public sealed partial class MainActivity
{
    const string OfferedCode = "store-update-offered";
    AlertDialog? updateDialog;
    StoreApp? pendingOffer, awaitingPermission, awaitingInstaller;
    long permissionDeadline;

    bool InstallSourceAllowed =>
        !OperatingSystem.IsAndroidVersionAtLeast(26) || PackageManager!.CanRequestPackageInstalls();

    void ShowInstallRestriction()
    {
        pendingProgress = L.InstallRestricted;
        if (foreground && !destroyed && !IsFinishing)
            new AlertDialog.Builder(this)!.SetTitle("Jirka Store")!.SetMessage(pendingProgress)!
                .SetPositiveButton("OK", (_, _) => { })!.Show();
    }

    bool CanUpdateStore(StoreApp app)
    {
        if (!Current(app) || !StoreUpdate.IsOfficial(app, loadedSource)) return false;
        return StoreUpdate.IsUpgrade(InstalledVersion(app, out _), app.VersionCode);
    }

    void OfferStoreUpdate(StoreApp app, bool manual)
    {
        if (destroyed || IsFinishing || !foreground || busy || updateDialog != null || confirmation != null || !CanUpdateStore(app)) return;
        var prefs = GetPreferences(FileCreationMode.Private)!;
        if (!manual && prefs.GetLong(OfferedCode, 0) >= app.VersionCode) return;

        string message = L.UpdateQuestion(app.Version);
        var dialog = new AlertDialog.Builder(this)!
            .SetTitle(L.UpdateTitle)!
            .SetMessage(message)!
            .SetPositiveButton(L.Update, async (_, _) => await InstallConfirmedPackage(app))!
            .SetNegativeButton(L.Later, (_, _) => { })!
            .Create()!;
        dialog.DismissEvent += (_, _) => { if (ReferenceEquals(updateDialog, dialog)) updateDialog = null; };
        dialog.Show();
        updateDialog = dialog;
        prefs.Edit()!.PutLong(OfferedCode, app.VersionCode)!.Apply();
    }

    async Task InstallConfirmedPackage(StoreApp app)
    {
        if (!foreground || destroyed || busy || !Current(app)) return;
        if (app.PackageName == PackageName && !CanUpdateStore(app)) return;
        try { await Install(app); }
        catch (Exception ex)
        {
            awaitingPermission = null;
            pendingProgress = (app.PackageName == PackageName ? L.UpdateFailed + " " : "") + ErrorText(ex);
            if (foreground && !destroyed && !IsFinishing)
                new AlertDialog.Builder(this)!.SetTitle("Jirka Store")!.SetMessage(pendingProgress)!
                    .SetPositiveButton("OK", (_, _) => { })!.Show();
        }
    }

    void ResumeStoreUpdate()
    {
        if (!foreground || destroyed || busy || IsFinishing || confirmation != null) return;
        // ACTION_VIEW has no reliable success result. Query the installed version
        // on return and never retry a canceled request.
        if (awaitingInstaller is { } sent)
        {
            awaitingInstaller = null;
            pendingProgress = L.InstallerResult(InstalledVersion(sent, out _), sent.VersionCode);
            Evaluate(PhoneBridge.Notice(pendingProgress));
            return;
        }
        // Only resume a recent, explicitly approved request in this activity.
        // Never reconstruct an installation from disk after process death.
        if (awaitingPermission is { } approved)
        {
            awaitingPermission = null;
            bool allowed = InstallSourceAllowed;
            if (!allowed)
            {
                ShowInstallRestriction();
                return;
            }
            if (StoreUpdate.CanResumePermission(SystemClock.ElapsedRealtime(), permissionDeadline, allowed)
                && Current(approved))
                _ = InstallConfirmedPackage(approved);
            else
            {
                pendingProgress = approved.PackageName == PackageName ? L.NotStarted : L.Cancelled;
                Evaluate(PhoneBridge.Notice(pendingProgress));
            }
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
        if (seen >= PackageVersion(info)) return;
        prefs.Edit()!.PutLong("store-last-opened", PackageVersion(info))!.Apply();
        if (seen > 0 || info.LastUpdateTime > info.FirstInstallTime)
            Toast.MakeText(this, L.Updated(info.VersionName), ToastLength.Long)!.Show();
    }
}
