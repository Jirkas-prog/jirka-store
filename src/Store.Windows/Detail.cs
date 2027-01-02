using System.Drawing.Drawing2D;

using static Jirka.Store.StoreText;

namespace Jirka.Store.Desktop;

internal sealed partial class StoreWindow
{
    static int InfoWidth(int w) => Math.Clamp((int)(w*.39),330,430);
    string Guide(Entry e) => e.App.Kind switch
    {
        _ when e.WindowsApp && e.Broken => T("Oprava ověří instalaci ve Windows a obnoví chybějící soubory.", "Repair checks the Windows installation and restores missing files."),
        _ when e.WindowsApp && e.App.Id=="deskimo" => T("Nejprve dokončete přenos přes USB. Odinstalování zachová návrhy, párování i firmware v MIMO.", "Finish any USB transfer first. Uninstalling keeps your designs, pairing and MIMO firmware."),
        _ when e.WindowsApp && e.App.Id=="orca-bridge" => T("Instalace aktualizuje správce. Odinstalování odebere i spravovaný doplněk. Nejprve dokončete tisk a zavřete OrcaSlicer.", "Installation updates the manager. Uninstall also removes the managed plugin. Finish printing and close OrcaSlicer first."),
        _ when e.WindowsApp && e.App.Id=="jirka-launcher" => T("Nejprve ukončete spravované relace. Odinstalování vrátí zástupce k původním aplikacím.", "Finish managed sessions first. Removal reconnects shortcuts to their original apps."),
        _ when e.WindowsApp && e.App.Id=="webdeck" => T("Aktualizace i odinstalování zastaví náhledy. Projekty a nastavení zůstanou uložené.", "Updates and removal stop previews. Projects and preferences are kept."),
        _ when e.WindowsApp => T("Store ověří balíček a provede instalaci na pozadí. Při odebrání zůstanou uživatelská data uložená.", "The Store verifies the package and installs it in the background. Uninstall keeps your user data."),
        _ when OwnCard(e) && e!=library.StoreUpdate => T("Vyhledá nejnovější stabilní vydání přímo na GitHubu. Před restartem se vás Hub zeptá.", "Check GitHub directly for the latest stable release. Hub asks before restarting."),
        _ when e==library.StoreUpdate => T("Po potvrzení se stáhne ověřené vydání. Store se sám aktualizuje a znovu otevře. Nastavení i knihovna zůstanou zachované.", "Confirm to download the verified release. Jirka Hub will update and reopen automatically. Your settings and library will be preserved."),
        "ha-addon" => T("Při prvním použití přidejte repozitář a potvrďte ho ve své domácnosti. Pak otevřete doplněk a dokončete instalaci v Home Assistantu.", "First, add the repository and confirm it in your Home Assistant instance. Then open the add-on and complete the installation there."),
        "apk" => T("Přeneste stažený soubor APK do telefonu. Instalaci potvrďte až na zařízení s Androidem.", "Transfer the downloaded APK to your Android device and confirm the installation there."),
        "esp-web" => T("Použijte prohlížeč s podporou Web Serial. Volbu zařízení a zápis firmwaru potvrdíte v prohlížeči.", "Use a browser with Web Serial support. You will select the device and confirm the firmware installation in your browser."),
        _ when e.Setup => T("Stažený instalátor se sám nespustí. Spusťte ho až po dokončení kontroly souboru.", "The installer will not start automatically. Run it after the file has been verified."),
        _ when e.Broken => T("Soubory instalace nejsou úplné. Oprava vytvoří novou kopii a původní složku zachová.", "Some files are missing. Repair creates a fresh copy and keeps the original folder."),
        _ when e.Portable => T("Instalace proběhne v místní knihovně. Před spuštěním se ověří stažený soubor. Při aktualizaci zůstane stará verze uložená.", "The app will be installed in your local library. The download is verified before use. Updates keep the previous version."),
        _ when e.App.Kind=="draft" => T("V katalogu zatím není instalační balíček.", "No installation package is available yet."),
        _ => T("Odkaz se otevře ve výchozím webovém prohlížeči.", "The link will open in your default web browser.")
    };
    int ParagraphHeight(string s,int px,int w) =>
        (int)Math.Ceiling(g.MeasureString(s,Face(px),Math.Max(1,w-5)).Height)+8;
    int DetailHeight(Entry e,int w)
    {
        int col=InfoWidth(w);
        return Math.Max(470+(e.CanUninstall?49:0)+(e.App.Sha256 is {Length:64}?74:0)+ParagraphHeight(e.App.DisplayDescription,15,col-46)
            +ParagraphHeight(e.App.DisplayName,25,col-76)+ParagraphHeight(Guide(e),14,col-46),
            (int)((w-col-20)*.69)+195);
    }
    void DrawDetail(Entry e,int x,int y,int w)
    {
        int side=InfoWidth(w), left=w-side-20;
        var a=e.App;
        var shot=new Rectangle(x,y+5,left,Math.Clamp((int)(left*.67),238,510));
        Preview(e,shot,true,0);
        Hotspot("zoom",T("Zvětšit náhled", "Enlarge preview"),shot,()=>{zoomImage=true;Invalidate();});
        IconButton("zoomBtn",T("Zvětšit náhled", "Enlarge preview"),"\uE8A3",new(shot.Right-37,shot.Bottom+9,36,33),()=>{zoomImage=true;Invalidate();});
        string kind=a.Id is "freecad-fusion" or "freecad-android" or "jirka-store-windows" or "jirka-store-linux" or "jirka-store-macos" ? T("Snímek aplikace", "App screenshot") :
            a.Id is "oleaf-ha" or "workflow-timers-ha" or "ntfs-auto-repair-ha" or "resource-limits-ha" or "reality-twins-ha" or "vanocni-svetylka" ?
            T("Ukázka se vzorovými daty", "Preview with sample data") : T("Ilustrační náhled", "Illustration");
        Label(kind,new(x,shot.Bottom+8,left-45,35),13,Muted);
        if(!string.IsNullOrEmpty(a.Sha256))
        {
            int yy=shot.Bottom+57;
            Label("SHA-256",new(x,yy,left-42,30),13,Muted,true);
            IconButton("checksum",T("Zkopírovat SHA-256", "Copy SHA-256"),"\uE8C8",new(shot.Right-37,yy,36,30),
                ()=>{Clipboard.SetText(a.Sha256); Message(T("Kontrolní součet zkopírován.", "Checksum copied."));});
            Label(a.Sha256[..32]+"\n"+a.Sha256[32..],new(x,yy+35,left,54),13,Ink,wrap:true,font:"Consolas");
        }
        int sx=x+left+20, dx=sx+22, dw=side-44;
        int ty=y+27;
        int nameH=ParagraphHeight(a.DisplayName,25,dw-32);
        int descH=ParagraphHeight(a.DisplayDescription,15,dw);
        int guideH=ParagraphHeight(Guide(e),14,dw);
        int actions=(a.Kind=="ha-addon"?1:0)+(string.IsNullOrEmpty(a.Repository)?0:1)+(e.Installed!=""?1:0)+(e.Update?1:0);
        int cardH=185+nameH+descH+guideH+(actions+(e.CanUninstall?1:0))*49;
        Box(new(sx,y+5,side,cardH),Panel,0,Line);
        Label(e.Platform+(OwnCard(e)?"   ·   v"+WindowsUpdate.Version:e.Version==""?"":"   ·   "+e.Version),new(dx,ty,dw-35,25),14,Accent,true);
        Star(e,sx+side-51,ty-5);
        ty+=32;
        Label(a.DisplayName,new(dx-1,ty,dw,nameH),25,Ink,true,wrap:true);
        ty+=nameH+2;
        Label(e.Installed!=""?T($"Nainstalováno   ·   v{e.Installed}", $"Installed   ·   v{e.Installed}"):e.Type,new(dx,ty,dw,24),14,Ink,true);
        ty+=32;
        var primary=new Rectangle(dx,ty,dw,41);
        if (!DrawTransfer(e,primary))
            Button("primary",ActionText(e),primary,()=>Primary(e),true,enabled:CanAct(e));
        ty+=49;
        if(e.CanUninstall)
        {
            RemoveButton("uninstall",e,new(dx,ty,dw,41));
            ty+=49;
        }
        if(a.Kind=="ha-addon")
        {
            Button("repository",T("Přidat repozitář do HA", "Add repository to HA"),new(dx,ty,dw,41),()=>Open(Library.RepositoryAction(a)));
            ty+=49;
        }
        Rule(Line,dx,ty+3,dx+dw,ty+3);
        ty+=16;
        Label(a.DisplayDescription,new(dx,ty,dw,descH),15,Ink,wrap:true);
        ty+=descH+8;
        Label(Guide(e),new(dx,ty,dw,guideH),14,Muted,wrap:true);
        ty+=guideH+12;
        if(e.Update && !e.Broken)
        {
            Button("runOld",T("Spustit místní verzi", "Run local version"),new(dx,ty,dw,41),()=>Launch(e),enabled:CanAct(e));
            ty+=49;
        }
        if(e.Installed!="")
        {
            Button("appfolder",T("Otevřít složku aplikace", "Open app folder"),new(dx,ty,dw,41),()=>Folder(e));
            ty+=49;
        }
        if(!string.IsNullOrEmpty(a.Repository))
            Button("source",T("Otevřít projekt", "View project"),new(dx,ty,dw,41),()=>Open(a.Repository),glyph:"\uE8A7");
    }

    Point Logical(Point p) => new((int)(p.X/scale),(int)(p.Y/scale));
    Target? At(Point p) => targets.FindLast(t=>t.Bounds.Contains(Logical(p)));
    string down="";
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if(scale<=0) return;
        if(dragY>=0)
        {
            offset=Math.Clamp(dragOffset+(int)((long)(Logical(e.Location).Y-dragY)*limit/Math.Max(1,track.Height-thumb.Height)),0,limit);
            Invalidate();
            return;
        }
        var target=At(e.Location);
        string now=target?.Id??"";
        if(now==hover)return;
        hover=now;
        if(!testing) tips.SetToolTip(this,now is "updates" or "settings" or "refresh" or "uninstall" or "menu-remove" or "select-results" ||
            now.StartsWith("more-") || now.StartsWith("pick-") ? target?.Name??"" : "");
        Cursor=now is "" or "dismiss"?Cursors.Default:Cursors.Hand;
        Invalidate();
    }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover=""; Invalidate(); }
    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if(!Capture && dragY>=0) {dragY=-1;Invalidate();}
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if(e.Button==MouseButtons.XButton1){Back();return;}
        if(e.Button!=MouseButtons.Left)return;
        ActiveControl=null;
        focusId="";
        var p=Logical(e.Location);
        if(popup==null && limit>0 && track.Contains(p))
        {
            if(p.Y<thumb.Top||p.Y>=thumb.Bottom) ScrollBy((p.Y<thumb.Top?-1:1)*track.Height);
            else { dragY=p.Y;dragOffset=offset;Capture=true; }
            return;
        }
        down=At(e.Location)?.Id??"";
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if(e.Button==MouseButtons.Right) { CardMenuAt(Logical(e.Location),false);return; }
        if(e.Button==MouseButtons.Left && dragY>=0){dragY=-1;Capture=false;Invalidate();return;}
        var target=At(e.Location);
        if(e.Button==MouseButtons.Left && target!=null && target.Id==down) Act(target.Invoke);
        down="";
    }
    void ScrollBy(int delta)
    {
        if(popup!=null) { Dismiss(); return; }
        if(limit==0)return;
        offset=Math.Clamp(offset+delta,0,limit);
        hover=focusId="";
        Invalidate();
    }
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        ScrollBy(-e.Delta);
        base.OnMouseWheel(e);
    }

    void MoveCard(Keys key)
    {
        if(results.Count==0 || columns==0)return;
        var index=results.FindIndex(e=>"card-"+e.App.Id==focusId);
        if(index<0) index=offset/Row*columns;
        else index+=key switch {Keys.Up=>-columns,Keys.Down=>columns,Keys.Left=>-1,_=>1};
        index=Math.Clamp(index,0,results.Count-1);
        focusId="card-"+results[index].App.Id;
        int y=index/columns*Row;
        if (y<offset) offset=index<columns?0:y;
        if (y+Row>offset+track.Height) offset=Math.Min(limit,y+Row-track.Height);
        Invalidate();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys key)
    {
        if (popup is { } menu)
        {
            if (key==Keys.Escape) { Dismiss(); return true; }
            if (key is Keys.Up or Keys.Down or Keys.Tab or (Keys.Shift|Keys.Tab))
            {
                int count=menu.Items.Count;
                bool prev=key is Keys.Up or (Keys.Shift|Keys.Tab);
                menuCursor=(menuCursor<0 ? (prev?count-1:0) : (menuCursor+(prev?-1:1)+count)%count);
                focusId="menu-"+menu.Items[menuCursor].Key;
                Invalidate();
                return true;
            }
            if (key is Keys.Enter or Keys.Space)
            {
                if(menuCursor>=0) { var action=menu.Items[menuCursor].Run; Dismiss(); Act(action); }
                return true;
            }
            Dismiss();
        }
        if(!settings && Detail==null && !search.Focused && key is Keys.Up or Keys.Down or Keys.Left or Keys.Right)
        {MoveCard(key);return true;}
        switch(key)
        {
            case Keys.Control|Keys.D1 when !settings: Navigate("all");return true;
            case Keys.Control|Keys.D2 when !settings: Navigate("installed");return true;
            case Keys.Control|Keys.D3 when !settings: Navigate("favorites");return true;
            case Keys.Control|Keys.D4 when !settings: Navigate("updates");return true;
            case Keys.Down when search.Focused && results.Count>0:
                ActiveControl=null;MoveCard(Keys.Down);return true;
            case Keys.Control|Keys.A when tab=="updates" && !settings && Detail==null && !search.Focused:
                if(!Busy) SelectVisible(true);
                return true;
            case Keys.Apps:
            case Keys.Shift|Keys.F10:
                if(targets.Find(t=>t.Id==focusId) is { } focused)
                    CardMenuAt(focused.Bounds.Location,true);
                return true;
            case Keys.Escape: Back(); return true;
            case Keys.F5: if(!Busy)Reload(); return true;
            case Keys.Control|Keys.Oemcomma when !settings && Detail==null: Configure(); return true;
            case Keys.Control|Keys.K:
            case Keys.Control|Keys.F:
                if(settings) FinishSettings();
                if(zoomImage) Back();
                if(Detail!=null) Back();
                search.Focus();search.SelectAll();return true;
            case Keys.Tab:
            case Keys.Shift|Keys.Tab:
                if(targets.Count==0)return true;
                int dir=key==Keys.Tab?1:-1;
                int idx=targets.FindIndex(t=>t.Id==focusId);
                int next=idx<0?(dir>0?0:targets.Count-1):idx+dir;
                TextBox field=settings?address:search;
                if((next<0||next>=targets.Count)&&field.Visible) { field.Focus();focusId="";return true; }
                ActiveControl=null;
                focusId=targets[(next+targets.Count)%targets.Count].Id;
                Invalidate();return true;
            case Keys.Enter:
                if(address.Focused) ApplySource();
                else if(!search.Focused && targets.Find(t=>t.Id==focusId) is { } hit) Act(hit.Invoke);
                else if(!settings && Detail==null && results.Count>0) ShowEntry(results[0]);
                return true;
            case Keys.Space when !search.Focused && !address.Focused:
                if(targets.Find(t=>t.Id==focusId) is { } space)Act(space.Invoke);
                return true;
            case Keys.PageDown: ScrollBy(track.Height-35);return true;
            case Keys.PageUp: ScrollBy(-track.Height+35);return true;
            case Keys.Down when !address.Focused: ScrollBy(65);return true;
            case Keys.Up when !address.Focused: ScrollBy(-65);return true;
            case Keys.Home when !search.Focused && !address.Focused: ScrollBy(-limit);return true;
            case Keys.End when !search.Focused && !address.Focused: ScrollBy(limit);return true;
        }
        return base.ProcessCmdKey(ref msg,key);
    }

    protected override AccessibleObject CreateAccessibilityInstance() => new StoreAccess(this);
    sealed class StoreAccess(StoreWindow window):ControlAccessibleObject(window)
    {
        bool SearchVisible => window.popup==null && window.Detail == null && !window.zoomImage;
        public override int GetChildCount() => window.targets.Count + (SearchVisible ? 1 : 0);
        public override AccessibleObject? GetChild(int index)
        {
            if (SearchVisible)
            {
                if (index == 0) return (window.settings?window.address:window.search).AccessibilityObject;
                index--;
            }
            return index >= 0 && index < window.targets.Count ? new ItemAccess(window,window.targets[index]) : null;
        }
    }
    sealed class ItemAccess(StoreWindow window,Target target):AccessibleObject
    {
        public override AccessibleRole Role => target.Check==null ? AccessibleRole.PushButton : AccessibleRole.CheckButton;
        public override AccessibleStates State => AccessibleStates.Focusable |
            (window.focusId==target.Id ? AccessibleStates.Focused : AccessibleStates.None) |
            (target.Check switch
            {
                CheckState.Checked => AccessibleStates.Checked,
                CheckState.Indeterminate => AccessibleStates.Mixed,
                _ => AccessibleStates.None
            });
        public override string? Name { get=>target.Name; set {} }
        public override string DefaultAction=>T("Aktivovat", "Activate");
        public override AccessibleObject Parent=>window.AccessibilityObject;
        public override Rectangle Bounds=>window.RectangleToScreen(Rectangle.Round(new RectangleF(
            target.Bounds.X*window.scale,target.Bounds.Y*window.scale,target.Bounds.Width*window.scale,target.Bounds.Height*window.scale)));
        public override void DoDefaultAction() => window.BeginInvoke(()=>window.Act(target.Invoke));
    }
}
