using System.Drawing.Drawing2D;
using System.Drawing.Text;

using static Jirka.Store.StoreText;

namespace Jirka.Store.Desktop;

internal sealed partial class StoreWindow
{
    int width, height, pendingScroll = -1;
    float scale;
    string hover="", focusId="";
    sealed record Target(string Id, string Name, Rectangle Bounds, Action Invoke, CheckState? Check);
    readonly List<Target> targets=[];
    Rectangle clipArea;
    bool Hotspot(string id, string name, Rectangle bounds, Action onClick, CheckState? check=null)
    {
        var visible = Rectangle.Intersect(bounds,clipArea);
        if (visible.Width>0 && visible.Height>0) targets.Add(new(id,name,visible,onClick,check));
        return id == hover || id == focusId;
    }
    void Button(string id, string label, Rectangle r, Action command, bool primary=false, string glyph="", bool enabled=true)
    {
        bool hot=enabled && Hotspot(id,label,r,command);
        var fg = !enabled ? Muted : primary ? Color.White : Ink;
        Box(r, !enabled ? Hot : primary ? (hot? C("3046B4"):ActionColor) : hot?Wash:Panel,
            0,primary?null:hot?Accent:Edge);
        if(glyph.Length>0) Glyph(glyph,new(r.X+8,r.Y,28,r.Height),15,fg);
        int p=glyph.Length>0?25:0;
        Label(label,new(r.X+p+3,r.Y,r.Width-p-6,r.Height),14,fg,true,StringAlignment.Center);
    }
    void RemoveButton(string id, Entry e, Rectangle r)
    {
        var title = T("Odinstalovat", "Uninstall");
        var hint = e.App.Id switch
        {
            "orca-bridge" => T(" · Odebere i spravovaný doplněk", " · Also removes the managed plugin"),
            "webdeck" => T(" · Zastaví náhledy, projekty zůstanou uložené", " · Stops previews and keeps projects"),
            _ => T(" · Uživatelská data zůstanou uložená", " · Keeps your user data")
        };
        bool hot = !Busy && Hotspot(id, title+" · "+e.App.DisplayName+hint, r, () => Uninstall(e));
        var ink = Busy ? Muted : Danger;
        Box(r,hot ? (dark ? C("4A2431") : C("FFF1F2")) : Panel,0,hot ? ink : Line);
        Glyph("\uE74D",new(r.X+6,r.Y,23,r.Height),14,ink);
        Label(title,new(r.X+26,r.Y,r.Width-31,r.Height),13,ink,true,StringAlignment.Center);
    }

    void IconButton(string id,string name,string glyph,Rectangle r,Action command,bool active=false)
    {
        var hot=Hotspot(id,name,r,command);
        if (hot || active) Box(r,active?Wash:Hot);
        Glyph(glyph,r,17,active||hot ? Accent : Muted);
    }

    static (string Key,string Name,string Icon)[] PackageTypes =>
    [
        ("managed",T("Spravované aplikace","Managed apps"),"\uE7F8"),
        ("portable",T("Přenosné aplikace","Portable apps"),"\uE8B7"),
        ("installer",T("Instalátory","Installers"),"\uE896"),
        ("link",T("Odkazy","Links"),"\uE71B"),
        ("draft",T("Připravujeme","Coming soon"),"\uE823")
    ];

    void PlaceSearch(Rectangle bounds,Color bg,Color ink,int size=14)
    {
        search.Hint = T("Hledat aplikace", "Search apps");
        search.BackColor=bg;
        search.ForeColor=ink;
        search.Font=Face(Math.Max(10,(int)Math.Round(scale*size)));
        int h=search.PreferredHeight;
        search.SetBounds((int)Math.Round(bounds.Left*scale), (int)Math.Round((bounds.Y+bounds.Height*.5)*scale-h*.5),
            Math.Max(1,(int)Math.Round(bounds.Width*scale)),h);
    }

    int offset, limit, dragY = -1, dragOffset;
    Rectangle track, thumb;
    void SetScroll(Rectangle viewport,int contentHeight)
    {
        limit=Math.Max(0,contentHeight-viewport.Height);
        offset=Math.Clamp(pendingScroll>=0 ? pendingScroll : offset,0,limit);
        pendingScroll=-1;
        track = new(viewport.Right-12, viewport.Y+2, 12, viewport.Height-4);
        int h=Math.Max(34,track.Height*viewport.Height/Math.Max(contentHeight,viewport.Height));
        thumb = new(track.X+4, track.Y+(int)((long)(track.Height-h)*offset/Math.Max(1,limit)), 5, h);
    }
    void DrawScroll()
    {
        if (limit>0) Box(thumb,dragY>=0 ? Accent : Edge,2);
    }

    protected override void OnPaintBackground(PaintEventArgs e) { }
    protected override void OnPaint(PaintEventArgs e)
    {
        if (library == null || ClientSize.Width < 100 || ClientSize.Height < 100) return;
        g=e.Graphics;
        g.Clear(Page);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        scale=Math.Min(DeviceDpi/96f*Prefs.Zoom/100f,Math.Min(ClientSize.Width/840f,ClientSize.Height/546f));
        width=(int)Math.Round(ClientSize.Width/scale); height=(int)Math.Round(ClientSize.Height/scale);
        var initial=g.Save();
        g.ScaleTransform(scale,scale);
        targets.Clear();
        clipArea=new(0,0,width,height);
        if (settings) DrawSettings();
        else if (Detail is { } entry)
        {
            if(zoomImage) DrawZoom(entry);
            else DrawSheet(entry);
        }
        else DrawCatalog();
        if (popup != null) DrawPopup();
        if(targets.Find(t=>t.Id==focusId) is { } focused)
        {
            using var outline=new Pen(Accent,2){DashStyle=DashStyle.Dot};
            var r=focused.Bounds;
            if(r.Width>4&&r.Height>4) {r.Inflate(-2,-2); g.DrawRectangle(outline,r);}
        }
        g.Restore(initial);
    }

    void DrawZoom(Entry e)
    {
        limit=0;
        Box(clipArea,Page);
        Preview(e,new(28,66,width-56,height-98),true);
        Label(e.App.DisplayName,new(28,8,width-310,50),20,Ink,true);
        Button("closeZoom",T("Zavřít", "Close"),new(width-270,12,120,38),Back);
        Caption();
        Hotspot("unzoom",T("Zmenšit obrázek", "Zoom out"),new(0,Bar,width,height-Bar),Back);
    }

    void DrawSheet(Entry entry)
    {
        int w=Math.Min(width-34,1190);
        var card=new Rectangle((width-w)/2,0,w,height);
        Box(new(0,0,width,Bar),Header);
        Rule(Line,0,Bar,width,Bar);
        Caption();
        Button("back",T("Zpět", "Back"),new(22,13,104,36),Back,glyph:"\uE72B");
        DrawLogo(entry,new(147,14,34,34));
        Label(entry.App.DisplayName,new(192,8,width-342,46),18,Ink,true);
        int top=Bar+10;
        clipArea=new(card.X+10,top,w-20,height-top-Footer-8);
        int inner=w-58;
        SetScroll(clipArea, DetailHeight(entry,inner));
        var state=g.Save();
        g.SetClip(clipArea,CombineMode.Intersect);
        DrawDetail(entry,card.X+24,top+6-offset,inner);
        g.Restore(state);
        clipArea=new(0,0,width,height);
        DrawScroll();
        DrawStatus();
    }

    void Star(Entry e,int x,int y,string prefix="star")
    {
        bool pinned=Prefs.Favorites.Contains(e.App.Id);
        var r=new Rectangle(x,y,34,33);
        bool hot=Hotspot(prefix+e.App.Id,(pinned?T("Odebrat z oblíbených · ", "Remove from favorites · "):T("Přidat do oblíbených · ", "Add to favorites · "))+e.App.DisplayName,r,()=>Favorite(e));
        if(hot)Box(r,Hot,7);
        Glyph(pinned?"\uEB52":"\uEB51",r,17,pinned?Accent:hot?Accent:Muted);
    }
}
