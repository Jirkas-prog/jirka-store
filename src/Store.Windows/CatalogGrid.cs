using System.Drawing.Drawing2D;
using System.Globalization;
using static Jirka.Store.StoreText;

namespace Jirka.Store.Desktop;

internal sealed partial class StoreWindow
{
    const int Footer = 36, Filters = 60, Gap = 18, CardHeight = 166, Row = CardHeight+16;
    string packageType = "";
    List<Entry> updates = [];
    int columns;
    int MarginX => Math.Clamp(width / 38, 20, 54);
    int OrderMode => Prefs.Alphabetical ? 1 : Prefs.SortOrder;
    static string[] Orders => [T("Výchozí řazení","Default order"),T("Název A–Z","Name A–Z"),T("Typ aplikace","App type"),T("Verze sestupně","Version ↓")];

    List<Entry> OrderResults(List<Entry> apps)
    {
        var names = StringComparer.Create(CultureInfo.GetCultureInfo(English ? "en-US" : "cs-CZ"), true);
        var term=Library.SearchKey(searchText);
        int Relevance(Entry e)
        {
            if(term.Length==0) return 0;
            var cs=Library.SearchKey(e.App.Name);
            var en=Library.SearchKey(e.App.NameEn??e.App.DisplayName);
            if(cs==term || en==term) return 0;
            if(cs.StartsWith(term,StringComparison.Ordinal) || en.StartsWith(term,StringComparison.Ordinal)) return 1;
            return cs.Contains(term) || en.Contains(term) ? 2 : 3;
        }
        return OrderMode switch
        {
            1 => apps, // Library.Filter applies the user's alphabetical setting.
            2 => apps.OrderBy(e=>e.Type,names).ThenBy(e=>e.App.DisplayName,names).ToList(),
            3 => apps.OrderByDescending(e=>CatalogIO.ParseVersion(e.App.Version)).ToList(),
            _ => apps.OrderBy(Relevance)
                .ThenBy(e=>e.WindowsApp ? 0 : e.Installed!="" ? 1 : 2)
                .ThenBy(e=>e.WindowsApp ? e.App.Id : "", StringComparer.Ordinal).ToList()
        };
    }

    void FilterType(string key)
    {
        packageType=key;
        ResetScroll();
        UpdateResults();
    }

    void DrawHeader()
    {
        Box(new(0,0,width,Bar),Header);
        Rule(Line,0,Bar,width,Bar);
        int x=MarginX;
        bool narrow=width<1060;
        HubMark(x-4,10,42);
        if (!narrow)
            Label("JIRKA HUB",new(x+42,0,148,Bar),20,Ink,font:"Segoe UI Black");
        x+=narrow?48:Math.Clamp(width/6,194,260);
        void Section(string key,string name,int w)
        {
            var r=new Rectangle(x,12,w,38);
            bool active=tab==key;
            bool hot=Hotspot("tab-"+key,name,r,()=>Navigate(key));
            Box(r,active?Wash:hot?Hot:Panel,0,Line);
            Label(name,r,14,active||hot ? Ink : Muted,active,StringAlignment.Center);
            if (active) Box(new(x+1,r.Bottom-2,w-1,2),C("526CF6"));
            x+=w;
        }
        Section("all",T("Aplikace","Apps"),narrow?80:96);
        Section("installed",T("Nainstalované","Installed"),English?94:123);
        Section("favorites",T("Oblíbené","Favorites"),94);
        int right=width-151;
        var bell=new Rectangle(right-76,12,38,38);
        void Tool(string id,string name,string glyph,Rectangle rect,Action command,bool active=false)
        {
            bool over=Hotspot(id,name,rect,command);
            Box(rect,active?Wash:over?Hot:Panel,0,Line);
            Glyph(glyph,rect,17,active?Accent:over?Ink:Muted);
        }
        Tool("updates",T("Aktualizace","Updates")+" · "+updates.Count,"\uEA8F",bell,()=>Navigate("updates"),tab=="updates");
        Tool("settings",T("Nastavení","Settings"),"\uE713",new(right-38,12,38,38),Configure);
        if(updates.Count>0)
        {
            var badge=new Rectangle(bell.Right-19,bell.Top-6,19,19);
            Dot(Header,badge.X-2,badge.Y-2,23);
            Dot(ActionColor,badge.X,badge.Y,19);
            Label(updates.Count>9?"9+":updates.Count.ToString(),badge,11,Color.White,true,StringAlignment.Center);
        }
        Caption();

        int span=bell.Left-x;
        int w=Math.Min(520,span-2*Math.Clamp(span/9,12,120));
        var field=new Rectangle(x+(span-w)/2,12,w,38);
        Box(field,Panel,0,search.Focused?Accent:Edge);
        Hotspot("focus-search",T("Hledat aplikace","Search apps")+" · Ctrl+K",field,()=>search.Focus());
        Glyph("\uE721",new(field.X+1,12,34,38),14,Muted);
        bool hasText=search.TextLength!=0;
        int hint=hasText?36:w>250?61:8;
        PlaceSearch(new(field.X+34,12,w-34-hint,38),Panel,Ink);
        if (hasText)
            IconButton("clear",T("Vymazat hledání","Clear search"),"\uE711",new(field.Right-34,15,32,32),()=>{search.Clear(); search.Focus();});
        else if (hint>8)
            Label("Ctrl+K",new(field.Right-58,12,48,38),12,Muted,align:StringAlignment.Far);
    }

    void DrawStatus()
    {
        int y=height-Footer, x=MarginX;
        Box(new(0,y,width,Footer),Header);
        Rule(Line,0,y,width,y);
        Dot(Busy||catalogCheck!=null?Accent:library.Custom?C("CE8433"):dark?C("65CCBA"):C("12816D"),x,y+15,7);
        Label(status,new(x+14,y,width-x*2-167,Footer),13,Muted);
        if (Busy)
        {
            if (queue.Count != 0)
            {
                Label(T("Ve frontě ", "In queue ") + queue.Count(j => j.Work == null),
                    new(width-x-150,y,150,Footer),13,Muted,align:StringAlignment.Far);
                return;
            }
            if (activeTransfer?.Percent is int percent)
                Box(new(0,y-1,width*percent/100,2),Accent);
            if (applyingWindows)
                Label(T("Čekám na Windows","Waiting for Windows"),new(width-x-160,y,160,Footer),13,Muted,align:StringAlignment.Far);
            else Button("cancel",T("Zrušit","Cancel"),new(width-x-90,y+4,90,28),()=>operation?.Cancel());
        }
        else if (catalogCheck!=null)
            Button("stop-check",T("Přerušit kontrolu","Stop checking"),new(width-x-154,y+4,154,28),()=>
            {
                StopCatalogCheck();
                Message(T("Kontrola přerušena.","Check stopped."));
            });
        else if (offset>Filters && Detail==null && !settings)
        {
            var r=new Rectangle(width-x-150,y+2,150,Footer-4);
            string title=T("Zpět nahoru","Back to top");
            bool hot=Hotspot("top",title,r,()=>ResetScroll());
            if(hot) Box(r,Hot);
            Glyph("\uE70E",new(r.X+7,r.Y,25,r.Height),13,Accent);
            Label(title,new(r.X+35,r.Y,108,r.Height),13,Accent,true);
        }
        else
            Label("Jirka Hub  "+WindowsUpdate.Version,new(width-x-154,y,156,Footer),12,Muted,align:StringAlignment.Far);
    }

    void DrawFilters(int y)
    {
        int x=MarginX,right=width-x;
        void Selector(string id,string title,string glyph,Rectangle r,Action<Rectangle> open)
        {
            bool over=Hotspot(id,title,r,()=>open(r));
            if (over) Box(r,Hot);
            Glyph(glyph,new(r.X,r.Y,27,34),15,Muted);
            int w=(int)g.MeasureString(title,Face(14,"Segoe UI Semibold")).Width;
            Label(title,new(r.X+31,r.Y,r.Width-50,34),14,Ink,true);
            Glyph("\uE70D",new(r.X+34+Math.Min(w,r.Width-50),r.Y,16,34),10,Muted);
        }
        if(tab=="updates") DrawBatch(x,y,right);
        else
        {
            var label=packageType=="" ? T("Všechny typy","All types") : PackageTypes.First(t=>t.Key==packageType).Name;
            int w=(int)g.MeasureString(label,Face(14,"Segoe UI Semibold")).Width+55;
            Selector("filters",label,"\uE71C",new(x-5,y,w,34),TypeMenu);
            x+=w+9;
            if(packageType!="")
            {
                IconButton("clear-type",T("Zrušit filtr typu","Clear type filter"),"\uE711",new(x-9,y+2,30,30),()=>FilterType(""));
                x+=32;
            }
            Rule(Line,x,y+9,x,y+25);
            int n=results.Count;
            var count=English ? n==1?"app":"apps" : n is >=1 and <=4?"aplikace":"aplikací";
            Label($"{n} {count}",new(x+16,y,126,34),14,Muted);
        }
        Selector("sort",Orders[OrderMode],"\uE8CB",new(right-214,y,164,34),SortMenu);
        Rule(Line,right-44,y+8,right-44,y+26);
        IconButton("refresh",T("Obnovit katalog","Refresh catalog")+" · F5","\uE72C",new(right-31,y,34,34),()=>Reload(),catalogCheck!=null);
    }

    void DrawCatalog()
    {
        DrawHeader();
        int available=width-2*MarginX;
        PrepareGrid(Math.Clamp((available+Gap)/(362+Gap),2,5));
        DrawFilters(Bar+14);
        var viewport=new Rectangle(0,Bar+Filters+1,width,height-Bar-Filters-Footer-1);
        SetScroll(viewport,Row*((results.Count+columns-1)/columns));
        var saved=g.Save();
        g.SetClip(clipArea=viewport,CombineMode.Intersect);
        int top=viewport.Top-offset;
        if(results.Count==0) DrawEmpty(viewport);
        int first=offset/Row*columns;
        for(int i=first;i<results.Count;i++)
        {
            int y=top+(i/columns)*Row;
            if(y>=viewport.Bottom) break;
            int x=MarginX+i%columns*(available+Gap)/columns;
            int end=MarginX+(i%columns+1)*(available+Gap)/columns-Gap;
            DrawCard(results[i],new(x,y,end-x,CardHeight));
        }
        g.Restore(saved);
        clipArea=ClientRectangleLogical;
        DrawScroll();
        DrawStatus();
    }
    Rectangle ClientRectangleLogical => new(0,0,width,height);

    void DrawEmpty(Rectangle viewport)
    {
        bool filter=searchText!="" || packageType!="";
        bool checking=catalogCheck!=null;
        int mid=(viewport.Top+viewport.Bottom)/2;
        if(tab=="updates" && !filter)
        {
            bool cached=library.UsedSavedEntries && !library.Custom;
            string title=checking ? T("Kontroluji aktualizace…","Checking for updates…") :
                cached ? T("Aktuálnost nelze potvrdit","Couldn’t verify all versions") :
                T("Žádné nové aktualizace","No updates found");
            string detail=checking ? T("Mezitím můžete dál používat obchod.","You can keep browsing the Store.") :
                cached ? T("V uloženém katalogu nejsou novější verze. Zkuste kontrolu zopakovat.",
                    "The saved catalog lists no newer versions. Try checking again.") :
                library.Custom ? T("Vlastní katalog nenabízí novější verze.","Your custom catalog lists no newer versions.") :
                    T("V katalogu nejsou novější verze vašich aplikací.","The catalog has no newer versions of your apps.");
            Glyph(checking?"\uE895":cached?"\uE946":"\uE73E",new(0,mid-98,width,50),34,Accent);
            Label(title,new(0,mid-44,width,38),22,Ink,true,StringAlignment.Center);
            Label(detail,new(20,mid,width-40,29),14,Muted,align:StringAlignment.Center);
            if(!checking)
                Button("recheck",T("Zkontrolovat znovu","Check again"),new(width/2-103,mid+50,206,39),()=>Reload(),enabled:!Busy);
            return;
        }
        string heading=filter ? T("Žádné výsledky","No results") : tab switch
        {
            "installed"=>T("Zatím tu nejsou žádné instalace","No installed apps yet"),
            "favorites"=>T("Zatím nemáte oblíbené aplikace","No favorite apps yet"),
            _=>T("Katalog je prázdný","No apps available")
        };
        Glyph(!filter && tab=="favorites"?"\uEB51":"\uE721",new(0,mid-74,width,48),34,Accent);
        Label(heading,new(0,mid-20,width,38),22,Ink,true,StringAlignment.Center);
        bool broader=filter && searchText!="" && (tab!="all" || packageType!="");
        int left=width/2-(broader?242:102);
        Button("reset",filter?T("Zrušit filtry","Clear filters"):T("Procházet aplikace","Browse apps"),
            new(left,mid+35,204,39),()=>Navigate(filter?tab:"all",clear:filter));
        if(broader)
            Button("search-all",T("Hledat ve všech aplikacích","Search all apps"),new(left+218,mid+35,266,39),()=>
            {
                var term=search.Text;
                Navigate("all",clear:true);
                search.Text=term;
                search.Focus();
            },true);
    }

    Color Brand(Entry entry) => C(library.Brand(entry, dark, dark ? "93A9FF" : "294DC7"));

    void CardTitle(string name,Rectangle r,Color color)
    {
        var font=Face(17,"Segoe UI Semibold");
        int split=name.IndexOf(' ')+1;
        if(split==0)
            for(int i=1;i<name.Length;i++)
                if(char.IsUpper(name[i])&&char.IsLower(name[i-1])) { split=i; break; }
        using var fmt=(StringFormat)StringFormat.GenericTypographic.Clone();
        fmt.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
        if(split<1 || g.MeasureString(name,font).Width>r.Width)
        {
            Label(name,r,17,Ink,true);
            return;
        }
        int pre=(int)Math.Round(g.MeasureString(name[..split],font,int.MaxValue,fmt).Width);
        Label(name[..split],r,17,Ink,true);
        Label(name[split..],new(r.X+pre,r.Y,r.Width-pre,r.Height),17,color,true);
    }

    void DrawCard(Entry e,Rectangle r)
    {
        string id=e.App.Id, name=e.App.DisplayName;
        if (!library.Custom && id == "immich-windows") name = "Immich Expander";
        Color color=Brand(e);
        int x=r.X+19, y=r.Y, right=r.Right-19, tx=x+72;
        bool over=Hotspot("card-"+id,name+" · "+e.App.DisplayDescription,r,()=>ShowEntry(e));
        Box(r,Panel,0,over?Edge:Line);
        DrawLogo(e,new(x+2,y+22,56,56));
        var more=new Rectangle(right-32,y+12,32,32);
        bool hot=Hotspot("more-"+id,T("Další možnosti","More options")+" · "+name,more,()=>AppMenu(e,more));
        Box(more,hot?Wash:Panel,0,hot?Accent:Edge);
        Glyph("\uE712",more,14,hot?Ink:Muted);
        bool selectable=tab=="updates" && e.Update;
        if (selectable)
        {
            bool included=Included(e);
            SelectionBox("pick-"+id,(included?T("Vyřadit z aktualizace","Exclude from update"):T("Vybrat k aktualizaci","Include in update"))+" · "+name,
                new(more.Left-38,y+12,32,32),included,()=>ToggleUpdate(e));
        }
        else Star(e, more.Left-38, y+12, "favorite-");
        CardTitle(name,new(tx,y+19,more.Left-tx-40,28),color);
        Label(library.Summary(e),new(tx,y+46,right-tx,25),14,Muted);

        bool self=OwnCard(e);
        string current=self?WindowsUpdate.Version:e.Installed;
        string version=current!=""?current:e.Version.TrimStart('v');
        var caption=e.Broken?T("Vyžaduje opravu","Repair needed"):current!=""?T("Nainstalovaná verze","Installed version"):T("Verze","Version");
        int infoX=tx;
        int infoWidth=right-infoX;
        if(version!="")
        {
            int vw=Math.Min(95,(int)Math.Ceiling(g.MeasureString(version,Face(13,"Segoe UI Semibold")).Width));
            Label(version,new(right-vw+2,y+78,vw,25),13,color,true,StringAlignment.Far);
            int cw=(int)Math.Ceiling(g.MeasureString(caption+" ·",Face(13)).Width);
            if(infoWidth-vw-cw<75 && current!="" && !e.Broken) caption=T("Nainstalováno","Installed");
            Label(caption+" ·",new(infoX+85,y+78,infoWidth-85-vw,25),13,e.Broken?Danger:Muted,align:StringAlignment.Far);
            infoWidth-=vw+(int)Math.Ceiling(g.MeasureString(caption+" ·",Face(13)).Width)+4;
        }
        Label(e.Platform,new(infoX,y+78,infoWidth,25),13,Ink,true);

        var button=new Rectangle(x,r.Bottom-54,right-x,38);
        if (DrawTransfer(e,button)) return;
        if(e.Update && !e.Broken)
        {
            int half=(button.Width-12)/2;
            Button("open-"+id,T("Otevřít","Open"),new(x,button.Y,half,38),()=>Launch(e),enabled:CanAct(e));
            button=new(x+half+12,button.Y,button.Width-half-12,38);
        }
        var action=e.Update && !e.Broken || self && e==library.StoreUpdate
            ? T("Aktualizovat na ","Update to ")+e.App.Version
            : current!="" && !e.Broken && !self ? T("Otevřít","Open") : ActionText(e);
        Button("action-"+id,action,button,()=>Primary(e),enabled:CanAct(e));
    }
}
