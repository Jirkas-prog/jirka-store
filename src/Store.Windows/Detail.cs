using System.Drawing.Drawing2D;
using WorkFlow;

using static Jirka.Store.StoreText;

namespace Jirka.Store.Desktop;

internal sealed partial class StoreWindow
{
    static int InfoWidth(int w) => Math.Clamp((int)(w*.39),330,430);
    string Guide(Entry e) => e.App.Kind switch
    {
        _ when e==library.StoreUpdate => T("Po potvrzení se stáhne ověřené vydání. Store se sám aktualizuje a znovu otevře. Nastavení i knihovna zůstanou zachované.", "Confirm to download the verified release. Jirka Store will update and reopen automatically. Your settings and library will be preserved."),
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
        return Math.Max(470+(e.App.Sha256 is {Length:64}?74:0)+ParagraphHeight(e.App.DisplayDescription,15,col-46)
            +ParagraphHeight(e.App.DisplayName,25,col-76)+ParagraphHeight(Guide(e),14,col-46),
            (int)((w-col-20)*.69)+195);
    }
    void DrawDetail(Entry e,int x,int y,int w)
    {
        int side=InfoWidth(w), left=w-side-20;
        var a=e.App;
        var shot=new Rectangle(x,y+5,left,Math.Clamp((int)(left*.67),238,510));
        Preview(e,shot,true,12);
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
        int cardH=185+nameH+descH+guideH+actions*49;
        Box(new(sx,y+5,side,cardH),Panel,14,Line);
        Label(e.Platform+(e.Version==""?"":"   ·   "+e.Version),new(dx,ty,dw-35,25),14,Accent,true);
        Star(e,sx+side-51,ty-5);
        ty+=32;
        Label(a.DisplayName,new(dx-1,ty,dw,nameH),25,Ink,true,wrap:true);
        ty+=nameH+2;
        Label(a.DisplayDescription,new(dx,ty,dw,descH),15,Ink,wrap:true);
        ty+=descH+8;
        Rule(Line,dx,ty,dx+dw,ty);
        ty+=12;
        Label(e.Installed!=""?T($"Nainstalováno   ·   v{e.Installed}", $"Installed   ·   v{e.Installed}"):e.Type,new(dx,ty,dw,24),14,Ink,true);
        ty+=32;
        Label(Guide(e),new(dx,ty,dw,guideH),14,Muted,wrap:true);
        ty+=guideH+12;
        Button("primary",ActionText(e),new(dx,ty,dw,41),()=>Primary(e),true,enabled:!Busy&&a.Kind!="draft");
        ty+=49;
        if(a.Kind=="ha-addon")
        {
            Button("repository",T("Přidat repozitář do HA", "Add repository to HA"),new(dx,ty,dw,41),()=>Open(Library.RepositoryAction(a)));
            ty+=49;
        }
        if(e.Update)
        {
            Button("runOld",T("Spustit místní verzi", "Run local version"),new(dx,ty,dw,41),()=>Launch(e));
            ty+=49;
        }
        if(e.Installed!="")
        {
            Button("appfolder",T("Otevřít složku aplikace", "Open app folder"),new(dx,ty,dw,41),()=>Folder(a.Id));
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
        string now=At(e.Location)?.Id??"";
        if(now==hover)return;
        hover=now;
        if(!testing) dockTip.SetToolTip(this,targets.Find(t=>t.Id==now)?.Name??"");
        Cursor=now==""?Cursors.Default:Cursors.Hand;
        Invalidate();
    }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover=""; Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if(e.Button==MouseButtons.XButton1){Back();return;}
        if(e.Button!=MouseButtons.Left)return;
        ActiveControl=null;
        focusId="";
        down=At(e.Location)?.Id??"";
        if(e.Clicks==2 && !choosing && Prefs.Skin=="desk" && Detail==null &&
           down.StartsWith("card",StringComparison.Ordinal) && results.Find(a=>a.App.Id==down[4..]) is { } app)
        { down=""; ShowEntry(app); }
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        var target=At(e.Location);
        if(e.Button==MouseButtons.Left && target!=null && target.Id==down) Act(target.Invoke);
        down="";
    }
    void ScrollBy(int delta)
    {
        if(choosing||zoomImage||scroll.Maximum+1<=scroll.LargeChange)return;
        scroll.Value=Math.Clamp(scroll.Value+delta,0,Math.Max(0,scroll.Maximum+1-scroll.LargeChange));
        hover="";
    }
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if(OnDock && e.Delta!=0) Turn(-Math.Sign(e.Delta));
        else ScrollBy(-e.Delta);
        base.OnMouseWheel(e);
    }
    protected override bool ProcessCmdKey(ref Message msg, Keys key)
    {
        if (choosing && key is not (Keys.Escape or Keys.Tab or (Keys.Shift|Keys.Tab) or Keys.Enter or Keys.Space))
        {
            if(key is Keys.Left or Keys.Right)
            {
                focusId = PickingLanguage ? (key == Keys.Left ? "lang-en" : "lang-cs") :
                    (key == Keys.Left ? "choose-dock" : "choose-desk");
                Invalidate();
                return true;
            }
            return base.ProcessCmdKey(ref msg,key);
        }
        if(OnDock && (!search.Focused||key is Keys.PageUp or Keys.PageDown))
        {
            if(key is Keys.Left or Keys.PageUp){ Turn(-1); return true; }
            if(key is Keys.Right or Keys.PageDown){ Turn(1); return true; }
            if(key is Keys.Home or Keys.End){ dockPage=key==Keys.Home?0:Math.Max(0,Pages-1);Invalidate();return true; }
        }
        if(!choosing && Detail==null && Prefs.Skin=="desk" && key is Keys.Up or Keys.Down)
        { DeskMove(key==Keys.Up?-1:1); return true; }
        if(!choosing && Detail==null && Prefs.Skin=="desk" && !search.Focused)
        {
            int rows=Math.Max(1,deskViewportHeight/Math.Max(1,deskRowHeight)-1);
            if(key is Keys.Home or Keys.End or Keys.PageDown or Keys.PageUp)
            {
                DeskMove(key switch { Keys.Home=>int.MinValue,Keys.End=>int.MaxValue,Keys.PageDown=>rows,_=>-rows });
                return true;
            }
        }
        switch(key)
        {
            case Keys.Escape: Back(); return true;
            case Keys.F5: if(!Busy)Reload(); return true;
            case Keys.Control|Keys.D when Detail==null: ChooseSkin(); return true;
            case Keys.Control|Keys.K:
            case Keys.Control|Keys.F:
                if(zoomImage) Back();
                if(Detail!=null) Back();
                search.Focus();search.SelectAll();return true;
            case Keys.Tab:
            case Keys.Shift|Keys.Tab:
                if(targets.Count==0)return true;
                int dir=key==Keys.Tab?1:-1;
                int idx=targets.FindIndex(t=>t.Id==focusId);
                int next=idx<0?(dir>0?0:targets.Count-1):idx+dir;
                if((next<0||next>=targets.Count)&&search.Visible) { search.Focus();return true; }
                ActiveControl=null;
                focusId=targets[(next+targets.Count)%targets.Count].Id;
                Invalidate();return true;
            case Keys.Enter:
                if(!search.Focused && targets.Find(t=>t.Id==focusId) is { } hit) Act(hit.Invoke);
                else if(!choosing && Detail==null && results.Count>0)
                {
                    if(Prefs.Skin=="desk") ShowEntry(results.Find(e=>e.App.Id==deskSelection)??results[0]);
                    else if(search.Focused) ShowEntry(results[catalogOpen?0:dockPage*PageSize]);
                }
                return true;
            case Keys.Space when !search.Focused:
                if(targets.Find(t=>t.Id==focusId) is { } space)Act(space.Invoke);
                return true;
            case Keys.PageDown: ScrollBy(scroll.LargeChange-35);return true;
            case Keys.PageUp: ScrollBy(-scroll.LargeChange+35);return true;
            case Keys.Down when !search.Focused: ScrollBy(65);return true;
            case Keys.Up when !search.Focused: ScrollBy(-65);return true;
            case Keys.Home when !search.Focused: ScrollBy(-scroll.Maximum);return true;
            case Keys.End when !search.Focused: ScrollBy(scroll.Maximum);return true;
        }
        return base.ProcessCmdKey(ref msg,key);
    }

    protected override AccessibleObject CreateAccessibilityInstance() => new StoreAccess(this);
    sealed class StoreAccess(StoreWindow window):ControlAccessibleObject(window)
    {
        bool SearchVisible => !window.choosing && window.Detail == null && !window.zoomImage;
        public override int GetChildCount() => window.targets.Count + (SearchVisible ? 1 : 0);
        public override AccessibleObject? GetChild(int index)
        {
            if (SearchVisible)
            {
                if (index == 0) return window.search.AccessibilityObject;
                index--;
            }
            return index >= 0 && index < window.targets.Count ? new ItemAccess(window,window.targets[index]) : null;
        }
    }
    sealed class ItemAccess(StoreWindow window,Target target):AccessibleObject
    {
        public override AccessibleRole Role => AccessibleRole.PushButton;
        public override string? Name { get=>target.Name; set {} }
        public override string DefaultAction=>T("Aktivovat", "Activate");
        public override AccessibleObject Parent=>window.AccessibilityObject;
        public override Rectangle Bounds=>window.RectangleToScreen(Rectangle.Round(new RectangleF(
            target.Bounds.X*window.scale,target.Bounds.Y*window.scale,target.Bounds.Width*window.scale,target.Bounds.Height*window.scale)));
        public override void DoDefaultAction() => window.BeginInvoke(()=>window.Act(target.Invoke));
    }
}

internal sealed class Preferences:Form
{
    public readonly ComboBox InterfaceLanguage=new(){DropDownStyle=ComboBoxStyle.DropDownList,Width=225,AccessibleName=T("Jazyk", "Language")};
    public readonly ComboBox Appearance=new(){DropDownStyle=ComboBoxStyle.DropDownList,Width=225,AccessibleName=T("Vzhled obchodu", "Store layout")};
    public readonly TextBox Address=new(){Dock=DockStyle.Fill,AccessibleName=T("Zdroj katalogu", "Catalog source")};
    public readonly CheckBox Night=new(){Text=T("Tmavý vzhled", "Dark mode"),AutoSize=true};
    public readonly CheckBox Drafts=new(){Text=T("Zobrazovat i připravované aplikace", "Show upcoming apps"),AutoSize=true};
    public readonly NumericUpDown Zoom=new(){Minimum=85,Maximum=125,Increment=5,Width=85,AccessibleName=T("Měřítko v procentech", "Scale as a percentage")};
    static FlowLayoutPanel Labeled(string text, Control field)
    {
        var label = Style.Label(text);
        label.MinimumSize = new Size(146, 30);
        label.TextAlign = ContentAlignment.MiddleLeft;
        return Style.Actions(label, field);
    }
    public Preferences(Options current,Icon icon)
    {
        Style.Window(this,T("Nastavení obchodu", "Store settings"));
        Icon=icon; MinimumSize=new(580,545); Size=new(670,564); MaximizeBox=false;
        StartPosition=FormStartPosition.CenterParent;
        Address.Text=current.Source; Night.Checked=current.Dark; Drafts.Checked=current.ShowDrafts;
        Zoom.Value=current.Zoom;
        InterfaceLanguage.Items.AddRange(["English","Čeština"]);
        InterfaceLanguage.SelectedIndex=current.Language=="en" ? 0 : 1;
        Appearance.Items.AddRange([T("Dok", "Dock"),T("Pracovní stůl", "Workspace")]);
        Appearance.SelectedIndex=current.Skin=="desk" ? 1 : 0;
        var panel=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new(24,18,24,14),ColumnCount=1,RowCount=11,AutoScroll=true};
        foreach(int h in new[]{52,40,41,28,36,49,35,32,36,41,45}) panel.RowStyles.Add(new(SizeType.Absolute,h));
        panel.ColumnStyles.Add(new(SizeType.Percent,100));
        panel.Controls.Add(Style.Label(T("Nastavení", "Settings"),true));
        panel.Controls.Add(Labeled(T("Jazyk", "Language"),InterfaceLanguage));
        panel.Controls.Add(Labeled(T("Vzhled obchodu", "Store layout"),Appearance));
        panel.Controls.Add(Style.Label(T("Zdroj katalogu · HTTPS nebo místní soubor JSON", "Catalog source · HTTPS or a local JSON file")));
        panel.Controls.Add(Address);
        var browse=Style.Button(T("Vybrat soubor", "Choose file"));
        browse.Click+=(_,_)=>{using var f=new OpenFileDialog{Title=T("Vybrat katalog", "Choose catalog"),Filter=T("Katalog (*.json)|*.json", "Catalog (*.json)|*.json")};if(f.ShowDialog(this)==DialogResult.OK)Address.Text=f.FileName;};
        var reset=Style.Button(T("Výchozí katalog", "Default catalog"));
        reset.Click+=(_,_)=>Address.Text=CatalogIO.DesktopSource;
        panel.Controls.Add(Style.Actions(browse,reset));
        panel.Controls.Add(Style.Label(T("Používejte pouze zdroje, jejichž správci důvěřujete.", "Only use sources from publishers you trust.")));
        panel.Controls.Add(Night);panel.Controls.Add(Drafts);
        panel.Controls.Add(Labeled(T("Měřítko (%)", "Scale (%)"),Zoom));
        var apply=Style.Button(T("Uložit", "Save"),true);apply.DialogResult=DialogResult.OK;
        var cancel=Style.Button(T("Zrušit", "Cancel"));cancel.DialogResult=DialogResult.Cancel;
        panel.Controls.Add(Style.Actions(apply,cancel));
        apply.BackColor=Color.FromArgb(101,73,212);
        BackColor=panel.BackColor=Color.FromArgb(247,247,252);
        AcceptButton=apply;CancelButton=cancel;
        Controls.Add(panel);
    }
}
