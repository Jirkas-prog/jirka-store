using WorkFlow;

using static Jirka.Store.StoreText;

namespace Jirka.Store.Desktop;

internal sealed partial class StoreWindow
{
    string offeredVersion="";
    bool prompting;

    string ActionText(Entry entry) => entry==library.StoreUpdate ? T("Aktualizovat", "Update") : entry.Status;

    void OfferStoreUpdate()
    {
        if (testing || !library.LiveOfficialRefresh || choosing || closing || !Enabled ||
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
            if (dialog.ShowDialog(this)!=DialogResult.OK || closing || Busy || entry!=library.StoreUpdate) return;
        }
        finally
        {
            prompting=false;
            if (!closing) refresh.Start();
        }
        Run(T("Připravuji aktualizaci Jirka Store…", "Preparing the Jirka Store update…"), async ct =>
        {
            try
            {
                await Task.Run(()=>WindowsUpdate.InstallAsync(version,
                    text=>Interlocked.Exchange(ref progress,text),ct),ct);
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
        Style.Window(this,T("Aktualizace Jirka Store", "Update Jirka Store"));
        Icon=icon;
        MinimizeBox=MaximizeBox=ShowInTaskbar=false;
        FormBorderStyle=FormBorderStyle.FixedDialog;
        StartPosition=FormStartPosition.CenterParent;
        MinimumSize=Size.Empty;
        AutoSize=true;
        AutoSizeMode=AutoSizeMode.GrowAndShrink;
        var body=new TableLayoutPanel {AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,
            Dock=DockStyle.Fill,Padding=new Padding(24,18,24,20),ColumnCount=1,RowCount=4};
        var title=Style.Label(T("Nová verze Jirka Store", "A new version of Jirka Store is available"),true);
        var versions=Style.Label(T($"Nainstalováno {WindowsUpdate.Version}   →   {version}", $"Installed {WindowsUpdate.Version}   →   {version}"));
        versions.ForeColor=Style.Accent;
        versions.Margin=new Padding(0,5,0,15);
        var detail=Style.Label(T("Store se stáhne z GitHubu, ověří se jeho kontrolní součet a nová verze se sama otevře. Vaše nastavení, knihovna i oblíbené zůstanou zachované.", "Jirka Store will download the release from GitHub, verify its checksum and reopen automatically. Your settings, library and favorites will be preserved."));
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
