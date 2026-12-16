using System.Drawing.Drawing2D;
using System.Drawing.Text;

using static Jirka.Store.StoreText;

namespace Jirka.Store.Desktop;

internal sealed partial class StoreWindow
{
    int width, height, pendingScroll = -1;
    float scale;
    string hover="", focusId="";
    sealed record Target(string Id, string Name, Rectangle Bounds, Action Invoke);
    readonly List<Target> targets=[];
    Rectangle clipArea;
    bool Hotspot(string id, string name, Rectangle bounds, Action onClick)
    {
        var visible = Rectangle.Intersect(bounds,clipArea);
        if (visible.Width>0 && visible.Height>0) targets.Add(new(id,name,visible,onClick));
        return id == hover || id == focusId;
    }
    void Button(string id, string label, Rectangle r, Action command, bool primary=false, string glyph="", bool enabled=true)
    {
        bool hot=enabled && Hotspot(id,label,r,command);
        var fg = !enabled ? Muted : primary ? Color.White : hot ? Accent : Ink;
        Box(r, !enabled ? Hot : primary ? (hot? C("4E39AD"):ActionColor) : hot?Wash:Panel,8,primary?null:Line);
        if(glyph.Length>0) Glyph(glyph,new(r.X+8,r.Y,28,r.Height),15,fg);
        int p=glyph.Length>0?25:0;
        Label(label,new(r.X+p+3,r.Y,r.Width-p-6,r.Height),14,fg,true,StringAlignment.Center);
    }
    void IconButton(string id,string name,string glyph,Rectangle r,Action command,bool active=false)
    {
        var hot=Hotspot(id,name,r,command);
        if (hot || active) Box(r,active?Wash:Hot,7);
        Glyph(glyph,r,17,active||hot ? Accent : Muted);
    }

    static (string Key,string Name,string Icon)[] Tabs =>
    [
        ("all",T("Vše", "All"),"\uECA5"), ("favorites",T("Oblíbené", "Favorites"),"\uEB51"),
        ("installed",T("Knihovna", "Library"),"\uE8B7"), ("updates",T("Aktualizace", "Updates"),"\uE895"),
        ("pc","Windows","\uE7F8"), ("linux","Linux","\uE756"), ("macos","macOS","\uE770"),
        ("homeassistant","Home Assistant","\uE80F"), ("android","Android","\uE8EA"),
        ("esp32","ESP32","\uE950"), ("web","Web","\uE774"), ("other",T("Ostatní", "Other"),"\uE712"),
        ("draft",T("Připravujeme", "Coming soon"),"\uE823")
    ];

    void PlaceSearch(Rectangle bounds,Color bg,Color ink,int size=14)
    {
        search.Hint = Prefs.Skin=="dock" ? T("Hledat na ploše", "Search the desktop") : T("Hledat v katalogu", "Search the catalog");
        search.HintColor = Prefs.Skin=="dock" ? C("F6F5FF") : Muted;
        search.BackColor=bg;
        search.ForeColor=ink;
        search.Font=Face(Math.Max(10,(int)Math.Round(scale*size)));
        int h=search.PreferredHeight;
        search.SetBounds((int)Math.Round(bounds.Left*scale), (int)Math.Round((bounds.Y+bounds.Height*.5)*scale-h*.5),
            Math.Max(1,(int)Math.Round(bounds.Width*scale)),h);
    }

    void SetScroll(Rectangle viewport,int contentHeight)
    {
        int max=Math.Max(0,contentHeight-viewport.Height);
        scroll.Visible=max>0 && !zoomImage && !choosing;
        if(max>0)
        {
            int strip=SystemInformation.VerticalScrollBarWidth;
            scroll.SetBounds((int)Math.Round(viewport.Right*scale)-strip,(int)Math.Round(viewport.Top*scale),strip,
                (int)Math.Round(viewport.Height*scale));
            scroll.Maximum=contentHeight-1;
            scroll.LargeChange=viewport.Height;
            scroll.SmallChange=55;
        }
        scroll.Value=Math.Clamp(pendingScroll>=0 ? pendingScroll : scroll.Value,0,max);
        pendingScroll=-1;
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
        scale=Math.Min(DeviceDpi/96f*Prefs.Zoom/100f,Math.Min(ClientSize.Width/940f,ClientSize.Height/602f));
        width=(int)Math.Round(ClientSize.Width/scale); height=(int)Math.Round(ClientSize.Height/scale);
        var initial=g.Save();
        g.ScaleTransform(scale,scale);
        targets.Clear();
        clipArea=new(0,0,width,height);
        if(PickingLanguage) DrawLanguageChooser();
        else if(choosing) DrawChooser();
        else if (Detail is { } entry)
        {
            if(zoomImage) DrawZoom(entry);
            else DrawSheet(entry);
        }
        else if(Prefs.Skin=="desk") DrawDesk();
        else DrawDock();
        if(targets.Find(t=>t.Id==focusId) is { } focused)
        {
            using var outline=new Pen(!choosing && Detail==null && Prefs.Skin=="dock" ? Color.White : Accent,2){DashStyle=DashStyle.Dot};
            var r=focused.Bounds;
            if(r.Width>4&&r.Height>4) {r.Inflate(-2,-2); g.DrawRectangle(outline,r);}
        }
        g.Restore(initial);
    }

    void DrawZoom(Entry e)
    {
        scroll.Visible=false;
        Box(clipArea,C("0E0E20"));
        Preview(e,new(28,66,width-56,height-98),true);
        Label(e.App.DisplayName,new(28,8,width-215,50),20,Color.White,true);
        Button("closeZoom",T("Zavřít", "Close"),new(width-148,12,120,38),Back);
        Hotspot("unzoom",T("Zmenšit obrázek", "Zoom out"),new(0,60,width,height-60),Back);
    }

    void DrawSheet(Entry entry)
    {
        if(Prefs.Skin=="dock") { Wallpaper(); Box(clipArea,Color.FromArgb(95,18,14,48)); }
        else Box(clipArea,Prefs.Dark?C("12111D"):C("EAE9F5"));
        int w=Math.Min(width-60,1144);
        int h=Math.Min(height-46,788);
        var card=new Rectangle((width-w)/2,(height-h)/2,w,h);
        Shadow(card,24,16,6,4);
        Box(card,Page,24,Line);
        Button("back",T("Zpět", "Back"),new(card.X+22,card.Y+17,102,38),Back,glyph:"\uE72B");
        DrawLogo(entry,new(card.X+146,card.Y+18,36,36));
        Label(entry.App.DisplayName,new(card.X+192,card.Y+13,w-280,44),20,Ink,true);
        IconButton("closeDetail",T("Zavřít detail", "Close details"),"\uE711",new(card.Right-59,card.Y+17,36,36),Back);
        int top=card.Top+72;
        clipArea=new(card.X+10,top,w-20,h-126);
        int inner=w-58;
        SetScroll(clipArea, DetailHeight(entry,inner));
        var state=g.Save();
        g.SetClip(clipArea,CombineMode.Intersect);
        DrawDetail(entry,card.X+24,top+6-scroll.Value,inner);
        g.Restore(state);
        clipArea=new(0,0,width,height);
        Rule(Line,card.X+24,card.Bottom-51,card.Right-24,card.Bottom-51);
        Dot(Busy||library.Custom?C("D79B35"):Accent,card.X+26,card.Bottom-29,7);
        Label(status,new(card.X+43,card.Bottom-48,w-195,42),13,Muted);
        if(Busy) Button("cancel",T("Zrušit", "Cancel"),new(card.Right-134,card.Bottom-43,108,32),()=>operation?.Cancel());
    }

    void Star(Entry e,int x,int y)
    {
        bool pinned=Prefs.Favorites.Contains(e.App.Id);
        var r=new Rectangle(x,y,34,33);
        bool hot=Hotspot("star"+e.App.Id,(pinned?T("Odebrat z oblíbených ", "Remove from favorites · "):T("Přidat do oblíbených ", "Add to favorites · "))+e.App.DisplayName,r,()=>Favorite(e));
        if(hot)Box(r,Hot,7);
        Glyph(pinned?"\uEB52":"\uEB51",r,17,pinned?Accent:hot?Accent:Muted);
    }
}
