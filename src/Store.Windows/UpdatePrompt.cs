using WorkFlow;

using static Jirka.Store.StoreText;

namespace Jirka.Store.Desktop;

internal sealed partial class StoreWindow
{
    string offeredVersion="";
    bool prompting;

    bool OwnCard(Entry entry) => !library.Custom && entry.App.Id==Library.StoreId && entry.App.Kind=="link" &&
        entry.App.SourceRepo=="jirka-store" && entry.App.Repository=="https://github.com/Jirkas-prog/jirka-store";

    string ActionText(Entry entry) => !OwnCard(entry) ? entry.Status :
        entry==library.StoreUpdate ? T("Aktualizovat", "Update") : T("Zkontrolovat aktualizace", "Check for updates");

    static async Task<string?> ProbeHubAsync(Func<CancellationToken,Task<string>> detect,CancellationToken ct)
    {
        try { return await detect(ct); }
        catch (Exception ex) when (ex is HttpRequestException or IOException or InvalidDataException or OperationCanceledException
            or System.Text.Json.JsonException or InvalidOperationException or KeyNotFoundException or FormatException or OverflowException)
        {
            return null;
        }
    }

    void CheckHub()
    {
        if (Busy || closing || prompting || testing || library.Custom) return;
        StopCatalogCheck();
        Entry? offer=null;
        Run(T("Kontroluji vydání Jirka Hub…", "Checking Jirka Hub releases…"), async ct =>
        {
            var latest=await StoreRelease.LatestWindowsAsync(ct);
            ct.ThrowIfCancellationRequested();
            offer=UseHubRelease(latest);
            if (offer!=null) return T("K dispozici je Jirka Hub ", "Jirka Hub is available · ")+latest;
            return T("Jirka Hub je aktuální · ", "Jirka Hub is up to date · ")+WindowsUpdate.Version;
        }, onSuccess:()=>{ if (offer!=null) AskForStoreUpdate(offer); }, hubCheck:true);
    }

    Entry? UseHubRelease(string latest)
    {
        int i=library.Entries.FindIndex(OwnCard);
        if (i<0) throw new InvalidDataException(T("Chybí oficiální karta Jirka Hub.", "The official Jirka Hub listing is missing."));
        var previous=library.Entries[i];
        // The public feed can lag behind a release. The activation code validates
        // the exact tag and asset again before downloading the executable.
        var app=previous.App with { Version=latest, InstallUrl=$"https://github.com/Jirkas-prog/jirka-store/releases/tag/v{latest}" };
        library.Entries[i]=previous with { App=app };
        return library.StoreUpdate;
    }

    bool verifiedRelease;
    void OfferStoreUpdate()
    {
        if (testing || !(library.LiveOfficialRefresh || verifiedRelease) || settings || closing || !Enabled ||
            library.StoreUpdate is not { } entry || offeredVersion==entry.App.Version) return;
        AskForStoreUpdate(entry);
    }

    void AskForStoreUpdate(Entry entry)
    {
        if (testing || Busy || closing || prompting || entry!=library.StoreUpdate || library.Custom) return;
        prompting=true;
        refresh.Stop();
        var version=entry.App.Version;
        offeredVersion=version;
        try
        {
            using var dialog=new UpdatePrompt(Icon!,version);
            StyleDialog(dialog);
            if (dialog.ShowDialog(this)!=DialogResult.OK || closing || Busy || entry!=library.StoreUpdate) return;
        }
        finally
        {
            prompting=false;
            if (!closing) refresh.Start();
        }
        Run(T("Připravuji aktualizaci Jirka Hub…", "Preparing the Jirka Hub update…"), async ct =>
        {
            try
            {
                var report=new Reporter(this,entry);
                await Task.Run(()=>WindowsUpdate.InstallAsync(version,report.Stage,ct,report.Download),ct);
                closing=true;
                return T("Nová verze je spuštěná.", "The new version is running.");
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                if (!closing && Confirm(T("Automatická aktualizace se nezdařila.\n\n", "The automatic update failed.\n\n")+ex.Message+
                    T("\n\nOtevřít ověřenou stránku vydání pro ruční stažení?", "\n\nOpen the verified release page to download the update manually?")))
                    Open("https://github.com/Jirkas-prog/jirka-store/releases/tag/v"+version);
                return T("Aktualizaci můžete zkusit znovu v části Aktualizace.", "You can try again in Updates.");
            }
        },true);
    }
}

internal sealed class UpdatePrompt : Form
{
    internal UpdatePrompt(Icon icon,string version)
    {
        Style.Window(this,T("Aktualizace Jirka Hub", "Update Jirka Hub"));
        Icon=icon;
        MinimizeBox=MaximizeBox=ShowInTaskbar=false;
        FormBorderStyle=FormBorderStyle.FixedDialog;
        StartPosition=FormStartPosition.CenterParent;
        MinimumSize=Size.Empty;
        AutoSize=true;
        AutoSizeMode=AutoSizeMode.GrowAndShrink;
        var body=new TableLayoutPanel {AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,
            Dock=DockStyle.Fill,Padding=new Padding(24,18,24,20),ColumnCount=1,RowCount=4};
        var title=Style.Label(T("Nová verze Jirka Hub", "A new version of Jirka Hub is available"),true);
        var versions=Style.Label(T($"Nainstalováno {WindowsUpdate.Version}   →   {version}", $"Installed {WindowsUpdate.Version}   →   {version}"));
        versions.ForeColor=Style.Accent;
        versions.Margin=new Padding(0,5,0,15);
        var detail=Style.Label(T("Store se stáhne z GitHubu, ověří se jeho kontrolní součet a nová verze se sama otevře. Vaše nastavení, knihovna i oblíbené zůstanou zachované.", "Jirka Hub will download the release from GitHub, verify its checksum and reopen automatically. Your settings, library and favorites will be preserved."));
        detail.MaximumSize=new Size(463,0);
        var later=Style.Button(T("Později", "Later"));
        var now=Style.Button(T("Aktualizovat a restartovat", "Update and restart"),true);
        later.DialogResult=DialogResult.Cancel;
        now.DialogResult=DialogResult.OK;
        now.Margin=Padding.Empty;
        var actions=new FlowLayoutPanel {AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,
            WrapContents=false,Margin=new Padding(0,22,0,0),Anchor=AnchorStyles.Right};
        actions.Controls.AddRange([later,now]);
        body.Controls.Add(title,0,0);
        body.Controls.Add(versions,0,1);
        body.Controls.Add(detail,0,2);
        body.Controls.Add(actions,0,3);
        Controls.Add(body);
        CancelButton=later;
        AcceptButton=now;
        ActiveControl=later;
    }
}
