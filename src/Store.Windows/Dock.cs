using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

using static Jirka.Store.StoreText;

namespace Jirka.Store.Desktop;

internal sealed partial class StoreWindow
{
    const int PageSize = 12;
    int dockPage;
    bool catalogOpen;
    int Pages => (results.Count + PageSize - 1) / PageSize;
    bool OnDock => !choosing && Detail==null && Prefs.Skin=="dock" && !catalogOpen;
    static string[] Tones => [T("Soumrak", "Twilight"), T("Laguna", "Lagoon"), T("Meruňka", "Apricot")];
    readonly ToolTip dockTip = new() { InitialDelay=420, ReshowDelay=80, ShowAlways=true };
    Bitmap? wall, haze;
    int renderedTone = -1;
    bool renderedNight;
    static Color White(int a) => Color.FromArgb(a,255,255,255);
    static Color Navy(int a) => Color.FromArgb(a,26,23,70);

    void DisposeWallpaper()
    {
        wall?.Dispose(); wall=null;
        haze?.Dispose(); haze=null;
    }

    // Scale the cover image once per resize/tone. The downsampled copy diffuses the
    // wallpaper behind the glass without re-decoding a 4K JPEG on each pointer move.
    void Wallpaper()
    {
        if(wall==null || wall.Size!=ClientSize || renderedTone!=Prefs.Tone || renderedNight!=Prefs.Dark)
        {
            DisposeWallpaper();
            renderedTone=Prefs.Tone; renderedNight=Prefs.Dark;
            using var stream=Library.Resource($"dock/tone-{Prefs.Tone}.jpg");
            using var image=Image.FromStream(stream);
            wall=new Bitmap(ClientSize.Width, ClientSize.Height, PixelFormat.Format32bppPArgb);
            float ratio=Math.Max((float)wall.Width/image.Width,(float)wall.Height/image.Height);
            float w=image.Width*ratio,h=image.Height*ratio;
            using(var ctx=Graphics.FromImage(wall))
            {
                ctx.InterpolationMode=InterpolationMode.Bilinear;
                ctx.DrawImage(image,(wall.Width-w)/2-1,(wall.Height-h)/2-1,w+2,h+2);
                if(Prefs.Dark)
                {
                    using var tint=new SolidBrush(Navy(80));
                    ctx.FillRectangle(tint,0,0,wall.Width,wall.Height);
                }
            }
            haze=new Bitmap(Math.Max(width/36,22), Math.Max(height/36,14),PixelFormat.Format32bppPArgb);
            using var diffuse=Graphics.FromImage(haze);
            diffuse.InterpolationMode=InterpolationMode.HighQualityBilinear;
            diffuse.DrawImage(wall,new Rectangle(Point.Empty,haze.Size));
        }
        var state=g.Save();
        g.ResetTransform();
        g.DrawImageUnscaled(wall,0,0);
        g.Restore(state);
    }

    void Glass(Rectangle r, int radius, bool bright=false)
    {
        Shadow(r,radius,15,7,3);
        using var shape=Round(r,radius);
        var state=g.Save();
        g.SetClip(shape,CombineMode.Intersect);
        g.InterpolationMode=InterpolationMode.Bilinear;
        g.DrawImage(haze!,new Rectangle(0,0,width,height));
        Box(r,bright?White(44):Navy(64));
        using var gradient=new LinearGradientBrush(r,White(bright?27:34),White(12),48f);
        g.FillRectangle(gradient,r);
        g.Restore(state);
        Box(r,Color.Transparent,radius,White(99));
        Rule(White(65),r.X+radius,r.Y+1,r.Right-radius,r.Y+1);
    }

    void WhiteLabel(string text,Rectangle r,int size,StringAlignment align=StringAlignment.Center)
    {
        Label(text,new Rectangle(r.X,r.Y+1,r.Width,r.Height),size,Navy(115),true,align);
        Label(text,r,size,Color.White,true,align);
    }

    void DockLink(string id,string name,string glyph,Rectangle r,Action action,bool active=false,bool onlyIcon=false)
    {
        bool over=Hotspot(id,name,r,action);
        if(over||active) Box(r,White(active?46:32),r.Height/2);
        Glyph(glyph,onlyIcon ? r : new(r.X+6,r.Y,27,r.Height),17,Color.White);
        if(!onlyIcon) WhiteLabel(name,new(r.X+35,r.Y,r.Width-39,r.Height),14,StringAlignment.Near);
    }

    void DrawDock()
    {
        Wallpaper();
        int edge=(int)(width*.033), mid=height<710?28:35;
        var home=new Rectangle(edge-8,mid-20,175,40);
        if(Hotspot("home",T("Jirka Store · domů", "Jirka Store · Home"),home,()=>{catalogOpen=false; Navigate("all");})) Box(home,White(23),18);
        int bx=edge,by=mid-13;
        using(var handle=new Pen(Color.White,2.4f)) g.DrawArc(handle,bx+5,by+1,13,16,180,180);
        Box(new(bx,by+8,23,17),Color.White,4);
        Rule(C("7768CF"),bx+7,by+14,bx+11,by+18,2.5f);
        Rule(C("7768CF"),bx+11,by+18,bx+16,by+14,2.5f);
        WhiteLabel("Jirka Store",new(bx+32,mid-20,132,40),21,StringAlignment.Near);
        int right=width-edge+8;
        DockLink("settings",T("Nastavení", "Settings"),"\uE713",new(right-38,mid-19,38,38),Configure,onlyIcon:true);
        DockLink("skinDock",T("Změnit vzhled obchodu", "Change Store layout"),"\uE790",new(right-83,mid-19,38,38),ChooseSkin,onlyIcon:true);
        DockLink("navfavorites",T("Oblíbené", "Favorites"),"\uEB51",new(right-200,mid-19,113,38),()=>Navigate("favorites"),tab=="favorites");
        DockLink("navinstalled",T("Knihovna", "Library"),"\uE8B7",new(right-318,mid-19,114,38),()=>Navigate("installed"),tab=="installed");
        int updates=library.Entries.Count(e=>e.Update)+(library.StoreUpdate==null?0:1);
        if(updates>0||tab=="updates"||tab=="installed")
            DockLink("navupdates",T("Aktualizace", "Updates")+(updates==0?"":" · "+updates),"\uE895",new(right-466,mid-19,144,38),
                ()=>Navigate("updates"),tab=="updates");

        int dockHeight=Math.Clamp((height-504)/3,54,74);
        int dockY=height-dockHeight-Math.Clamp((height-540)/10,12,27);
        int searchH=height>=800?52:44;
        int gap=height>=850?26:height>=700?18:12;
        int panelW=Math.Min(height>=850?1040:986,(int)(width*.92));
        int maxH=dockY-2*mid-searchH-gap-34;
        int panelH=Math.Min(catalogOpen?660:512,maxH);
        int sy=2*mid+Math.Max(9,(dockY-2*mid-panelH-gap-searchH)/2-4);
        var panel=new Rectangle((width-panelW)/2,sy+searchH+gap,panelW,panelH);
        var field=new Rectangle(width/2-243,sy,486,searchH);
        Color fieldFill=Prefs.Dark ? C("312E60") : Prefs.Tone switch {1=>C("146375"),2=>C("934044"),_=>C("4A43BB")};
        if(search.Focused) Box(Rectangle.Inflate(field,3,3),White(64),field.Height/2+3);
        Box(field,fieldFill,searchH/2,White(119));
        Glyph("\uE721",new(field.X+12,sy,40,searchH),18,Color.White);
        Hotspot("search",T("Hledat na ploše", "Search the desktop"),field,()=>search.Focus());
        PlaceSearch(new(field.X+56,sy,field.Width-159,searchH),fieldFill,Color.White,16);
        if(search.Text.Length>0) DockLink("clear",T("Vymazat hledání", "Clear search"),"\uE711",new(field.Right-86,sy+searchH/2-17,34,34),()=>search.Clear(),onlyIcon:true);
        DockLink("sort",Prefs.Alphabetical?T("Obnovit výchozí řazení", "Restore default order"):T("Seřadit podle názvu", "Sort by name"),"\uE8CB",
            new(field.Right-49,sy+searchH/2-18,36,36),()=>{Prefs.Alphabetical=!Prefs.Alphabetical;dockPage=0;ResetScroll();WriteSettings();},Prefs.Alphabetical,true);

        Glass(panel,Math.Min(40,panelH/10));
        int top=panel.Y+Math.Clamp((panelH-330)/6,12,28);
        int barH=panelH>=425?46:38;
        DrawPlatforms(top,barH,panelW);
        var content=new Rectangle(panel.X+24,top+barH+9,panelW-48,panel.Bottom-(top+barH+9)-45);
        if(catalogOpen) DrawCatalogList(content);
        else
        {
            scroll.Visible=false;
            scroll.Value=0;
            pendingScroll=-1;
            if(results.Count==0) DockEmpty(content);
            int start=dockPage*PageSize;
            for(int i=0;i<Math.Min(PageSize,results.Count-start);i++)
            {
                int col=i%6, row=i/6;
                int x=content.X+col*content.Width/6;
                int y=content.Y+row*content.Height/2;
                DockItem(results[start+i],new(x+2,y,content.Width/6-4,content.Height/2));
            }
        }
        DockPager(panel);
        DockBar(dockY,dockHeight,edge);
    }

    void DrawPlatforms(int y,int h,int panelW)
    {
        var visible=Tabs.Where(t=>t.Key is "all" or "pc" or "linux" or "macos" or "homeassistant" or "android" or "esp32"
            || (t.Key is "web" or "other" && library.Entries.Any(e=>e.App.Category==t.Key))).ToArray();
        int font=panelW<920?13:14;
        int pad=visible.Length>7?21:34;
        int SizeOf(string s) => (int)Math.Ceiling(g.MeasureString(s,Face(font,"Segoe UI Semibold")).Width)+pad;
        int total=visible.Sum(t=>SizeOf(t.Name))+10;
        int x=(width-total)/2;
        Box(new(x,y,total,h),Navy(71),h/2);
        x+=5;
        foreach(var item in visible)
        {
            int w=SizeOf(item.Name);
            var r=new Rectangle(x,y+5,w,h-10);
            bool active=tab==item.Key;
            bool hot=Hotspot("nav"+item.Key,item.Name,r,()=>Navigate(item.Key));
            if(active) Box(r,White(239),h/2);
            else if(hot) Box(r,White(39),h/2);
            Label(item.Name,r,font,active?C("262447"):Color.White,true,StringAlignment.Center);
            x+=w;
        }
    }

    void DockItem(Entry e,Rectangle r)
    {
        string id=e.App.Id;
        bool hot=Hotspot("card"+id,e.App.DisplayName+" · "+e.Platform,r,()=>ShowEntry(e)) || hover=="star"+id;
        if(hot) Box(Rectangle.Inflate(r,-1,-1),White(32),18);
        int size=Math.Clamp(r.Height-66,52,82);
        if(hot) size+=3;
        int x=r.X+r.Width/2, top=r.Y+Math.Max(4,(r.Height-size-48)/2)-(hot?3:0);
        var icon=new Rectangle(x-size/2,top,size,size);
        Shadow(icon,size/4,8,6,9);
        DrawLogo(e,icon);
        if(e.Installed!="" || e.Update || e.Broken)
        {
            var badge=new Rectangle(icon.Right-17,icon.Bottom-17,22,22);
            Box(badge,e.Update?C("614CC9"):e.Broken?C("97420D"):C("207752"),11,Color.White);
            Glyph(e.Update?"\uE895":e.Broken?"\uE783":"\uE73E",badge,12,Color.White);
        }
        int titleY=icon.Bottom+(r.Height<135?3:8);
        int font=r.Width>=152?14:13;
        string title=e.App.DisplayName;
        if(g.MeasureString(title,Face(font,"Segoe UI Semibold")).Width>r.Width-3) font=12;
        // Balance long titles over two lines, reserving room for the platform.
        int split = g.MeasureString(title,Face(font,"Segoe UI Semibold")).Width>r.Width-3
            ? Enumerable.Range(0,title.Length).Where(i=>title[i]==' ')
                .OrderBy(i=>Math.Abs(i-title.Length/2)).FirstOrDefault() : 0;
        if(split>0)
        {
            titleY-=3;
            WhiteLabel(title[..split],new(r.X,titleY,r.Width,17),font);
            WhiteLabel(title[(split+1)..],new(r.X,titleY+16,r.Width,17),font);
            titleY+=12;
        }
        else WhiteLabel(title,new(r.X,titleY,r.Width,22),font);
        WhiteLabel(e.Platform,new(r.X,titleY+21,r.Width,18),11);
        bool liked=Prefs.Favorites.Contains(id);
        var star=new Rectangle(r.Right-32,r.Y+4,27,27);
        bool over=Hotspot("star"+id,(liked?T("Odebrat z oblíbených · ", "Remove from favorites · "):T("Přidat do oblíbených · ", "Add to favorites · "))+title,star,()=>Favorite(e));
        if(over||liked||hot)
        {
            Box(star,Navy(over?160:99),14);
            Glyph(liked?"\uEB52":"\uEB51",star,14,Color.White);
        }
    }

    void Turn(int direction)
    {
        if(Pages<2)return;
        dockPage=(dockPage+direction+Pages)%Pages;
        focusId=hover="";
        Invalidate();
    }

    void DockPager(Rectangle panel)
    {
        int y=panel.Bottom-41;
        int center=width/2;
        if(tab=="installed")
            DockLink("folder",T("Složka aplikací", "Apps folder"),"\uE8B7",new(panel.X+29,y,160,32),()=>Folder());
        if(tab=="updates" && results.Any(e=>e.Update) && !Busy)
            DockLink("updateAll",T("Aktualizovat vše", "Update all"),"\uE895",new(panel.X+29,y,166,32),()=>Install(results.Where(e=>e.Update).ToArray()));
        if(Pages<=1 || catalogOpen)
        {
            int n=results.Count;
            string section=tab is "favorites" or "installed" or "updates" or "draft"?Tabs.First(t=>t.Key==tab).Name+"   ·   ":"";
            WhiteLabel(section+n+" "+T(n >= 1 && n <= 4 ? "aplikace" : "aplikací", n == 1 ? "app" : "apps"),new(center-163,y,326,31),13);
            return;
        }
        int count=Math.Min(Pages,7), start=Math.Clamp(dockPage-count/2,0,Pages-count), x=center-count*10;
        DockLink("prev",T("Předchozí strana", "Previous page"),"\uE76B",new(x-35,y,30,30),()=>Turn(-1),onlyIcon:true);
        for(int i=0;i<count;i++,x+=20)
        {
            int page=start+i;
            bool over=Hotspot("page"+page,T("Strana ", "Page ")+(page+1)+T(" z ", " of ")+Pages,new(x,y,20,30),()=>{dockPage=page;Invalidate();});
            Dot(White(dockPage==page?255:over?200:105),x+6,y+11,8);
        }
        DockLink("next",T("Další strana", "Next page"),"\uE76C",new(x+5,y,30,30),()=>Turn(1),onlyIcon:true);
    }

    void DockEmpty(Rectangle r)
    {
        string text=searchText!=""?T("Hledání neodpovídá žádná aplikace.", "No apps match your search."):tab switch
        {
            "favorites"=>T("Oblíbené aplikace přidáte srdíčkem u ikony.", "Select the heart next to an app to add it to favorites."),
            "installed"=>T("Tady se zobrazí programy nainstalované přes Store.", "Apps you install through the Store will appear here."),
            "updates"=>T("Pro vaše programy nejsou dostupné nové verze.", "All your apps are up to date."),
            _=>T("V této kategorii zatím nejsou žádné aplikace.", "There are no apps in this category yet.")
        };
        int cy=r.Y+r.Height/2;
        WhiteLabel(text,new(r.X,cy-43,r.Width,40),18);
        var back=new Rectangle(width/2-94,cy+9,188,38);
        bool hot=Hotspot("reset",T("Zobrazit všechny", "Show all"),back,()=>Navigate("all"));
        Box(back,White(hot?255:224),19);
        Label(T("Zobrazit všechny", "Show all"),back,14,C("292448"),true,StringAlignment.Center);
    }

    void DrawCatalogList(Rectangle area)
    {
        const int pitch=68;
        int content=results.Count*pitch;
        SetScroll(area,content);
        if(results.Count==0){ DockEmpty(area);return; }
        var saved=g.Save();
        clipArea=area; g.SetClip(area,CombineMode.Intersect);
        for(int i=scroll.Value/pitch;i<results.Count;i++)
        {
            int y=area.Y+i*pitch-scroll.Value;
            if(y>=area.Bottom) break;
            var e=results[i];
            var r=new Rectangle(area.X,y+2,area.Width-25,pitch-5);
            bool hot=Hotspot("card"+e.App.Id,e.App.DisplayName+T(" · detail", " · details"),r,()=>ShowEntry(e));
            Box(r,hot?White(35):Navy(65),14);
            DrawLogo(e,new(r.X+14,r.Y+10,43,43));
            WhiteLabel(e.App.DisplayName,new(r.X+73,r.Y+4,r.Width-339,28),16,StringAlignment.Near);
            WhiteLabel(e.Platform+"   ·   "+e.Type+"   "+e.Version,new(r.X+73,r.Y+31,r.Width-339,23),13,StringAlignment.Near);
            var star=new Rectangle(r.Right-224,r.Y+14,36,36);
            if(Hotspot("star"+e.App.Id,T("Oblíbené · ", "Favorites · ")+e.App.DisplayName,star,()=>Favorite(e)))Box(star,White(35),16);
            Glyph(Prefs.Favorites.Contains(e.App.Id)?"\uEB52":"\uEB51",star,17,Color.White);
            Button("action"+e.App.Id,ActionText(e),new(r.Right-176,r.Y+12,162,39),()=>Primary(e),enabled:!Busy&&e.App.Kind!="draft");
        }
        g.Restore(saved);clipArea=new(0,0,width,height);
    }

    void DockBar(int y,int h,int edge)
    {
        int mid=y+h/2;
        for(int i=0;i<Tones.Length;i++)
        {
            int index=i;
            var r=new Rectangle(edge+i*34-3,mid-15,30,30);
            bool over=Hotspot("tone"+i,Tones[i],r,()=>{Prefs.Tone=index;WriteSettings();});
            using var brush=new LinearGradientBrush(r,i==1?C("9EF1EB"):i==2?C("FFD3AC"):C("FFD1D1"),
                i==1?C("00888C"):i==2?C("E33837"):C("5342E0"),67f);
            g.FillEllipse(brush,r.X+4,r.Y+4,22,22);
            using var pen=new Pen(White(over||Prefs.Tone==i?245:79),Prefs.Tone==i?1.7f:1);
            g.DrawEllipse(pen,Prefs.Tone==i?r:Rectangle.Inflate(r,-4,-4));
        }
        var pins=library.Filter("favorites","").Take(5).ToList();
        bool fav=pins.Count>0;
        if(!fav)
        {
            var all=library.Filter("all","");
            foreach(string id in new[]{"cooltakt","oleaf-ha","workflow-media","freecad-fusion","fakturocel-ha"})
                if(all.Find(a=>a.App.Id==id) is { } e) pins.Add(e);
            if(pins.Count==0) pins.AddRange(all.Take(5));
        }
        int size=h-24, gap=13, w=(pins.Count+2)*(size+gap)+gap+44;
        int x=(width-w)/2;
        var bar=new Rectangle(x,y,w,h);
        Glass(bar,h/3,true);
        x+=gap;
        void Endcap(bool first)
        {
            var tile=new Rectangle(x,y+12,size,size);
            bool over=Hotspot(first?"collection":"library",first?(fav?T("Oblíbené", "Favorites"):T("Všechny aplikace", "All apps")):T("Moje knihovna", "My library"),tile,
                ()=>{catalogOpen=false;Navigate(first?(fav?"favorites":"all"):"installed");});
            if(over)tile.Offset(0,-5);
            Shadow(tile,10,5,3,9);
            Box(tile,first?C("F3F4FF"):C("4283DD"),size/4,White(110));
            if(first&&!fav)
            {
                int d=size<40?5:7, cx=tile.X+size/2,cy=tile.Y+size/2;
                foreach(int dx in new[]{-d-2,2})
                    foreach(int dy in new[]{-d-2,2})Box(new(cx+dx,cy+dy,d,d),Color.Transparent,1,C("5658BC"));
            }
            else Glyph(first?"\uEB51":"\uE896",tile,size<40?16:21,first?C("5458B4"):Color.White);
            x+=size+gap;
        }
        void Separator()
        {
            Rule(White(99),x+3,y+17,x+3,y+h-17);
            x+=22;
        }
        Endcap(true); Separator();
        foreach(var e in pins)
        {
            var tile=new Rectangle(x,y+12,size,size);
            if(Hotspot("pin"+e.App.Id,e.App.DisplayName+" · "+e.Platform,tile,()=>ShowEntry(e)))
            { tile.Inflate(3,3); tile.Offset(0,-7); }
            Shadow(tile,10,5,3,9);
            DrawLogo(e,tile);
            x+=size+gap;
        }
        Separator(); Endcap(false);
        var allButton=new Rectangle(width-edge-150,mid-20,155,40);
        if(Hotspot("list",catalogOpen?T("Zpět na plochu", "Back to desktop"):T("Celý katalog", "Full catalog"),allButton,()=>{
            catalogOpen=!catalogOpen;Navigate("all");}))Box(allButton,White(30),18);
        WhiteLabel(catalogOpen?T("Zpět na plochu", "Back to desktop"):T("Celý katalog", "Full catalog"),new(allButton.X,mid-19,121,38),14,StringAlignment.Far);
        Glyph(catalogOpen?"\uE72B":"\uE8A7",new(allButton.Right-32,mid-16,32,32),15,Color.White);
        DrawDockStatus(edge);
    }

    void DrawDockStatus(int edge)
    {
        // Keep status and cancellation reachable without covering the icons or dock.
        int max=Math.Min(455,width-2*edge-658);
        int x=edge+190;
        int y=height<710?12:19;
        bool hot=Hotspot(Busy?"cancel":"refresh",Busy?T("Zrušit · ", "Cancel · ")+status:T("Obnovit katalog (F5) · ", "Refresh catalog (F5) · ")+status,
            new(x,y,max,32),()=>{if(Busy)operation?.Cancel();else Reload();});
        if(hot||Busy) Box(new(x,y,max,32),Navy(72),16);
        Glyph(Busy?"\uE711":"\uE72C",new(x+2,y,32,32),14,Color.White);
        if(Busy || library.Custom || status != T("Uložený katalog", "Saved catalog") && status != T("Přibalený katalog", "Bundled catalog") || hot)
            WhiteLabel(status,new(x+34,y,max-39,32),12,StringAlignment.Near);
    }
}
