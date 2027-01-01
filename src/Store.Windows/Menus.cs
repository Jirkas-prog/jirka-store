using static Jirka.Store.StoreText;

namespace Jirka.Store.Desktop;

internal sealed partial class StoreWindow
{
    sealed record Choice(string Key, string Label, string Glyph, Action Run, bool Danger=false);
    sealed record Popup(Rectangle Anchor, List<Choice> Items, bool AlignRight);
    Popup? popup;
    int menuCursor = -1;
    string returnFocus = "";

    void Dismiss()
    {
        if(popup==null) return;
        popup=null;
        hover="";
        focusId=returnFocus;
        Invalidate();
    }

    void ShowMenu(Rectangle anchor, List<Choice> items, bool right=true)
    {
        returnFocus=focusId;
        ActiveControl=null;
        popup=new(anchor,items,right);
        menuCursor=focusId==""?-1:0;
        focusId=menuCursor<0?"":"menu-"+items[0].Key;
        hover="";
        Invalidate();
    }

    void TypeMenu(Rectangle r)
    {
        var matches=library.Filter(tab,searchText);
        var counts=matches.GroupBy(e=>e.PackageType).ToDictionary(group=>group.Key,group=>group.Count());
        List<Choice> choices=[new("all",T("Všechny typy","All types")+"  ·  "+matches.Count,
            packageType==""?"\uE73E":"\uECA5",()=>FilterType(""))];
        foreach(var (key,name,icon) in PackageTypes)
        {
            if(!counts.TryGetValue(key,out var count))continue;
            choices.Add(new(key,name+"  ·  "+count,packageType==key?"\uE73E":icon,()=>FilterType(key)));
        }
        ShowMenu(r,choices,false);
    }

    void SortMenu(Rectangle r)
    {
        ShowMenu(r,Orders.Select((order,index)=>new Choice("sort-"+index,order,OrderMode==index?"\uE73E":"",()=>
        {
            Prefs.Alphabetical=index==1;
            Prefs.SortOrder=index>1?index:0;
            ResetScroll();
            WriteSettings();
        })).ToList());
    }

    void CardMenuAt(Point location, bool keyboard)
    {
        if (settings || Detail!=null) return;
        if (popup!=null) { Dismiss(); return; }
        var card=targets.Find(t=>t.Id.StartsWith("card-") && t.Bounds.Contains(location));
        if(card==null || results.Find(e=>e.App.Id==card.Id[5..]) is not { } entry) return;
        if(!keyboard) focusId="";
        var anchor=keyboard ? targets.Find(t=>t.Id=="more-"+entry.App.Id)?.Bounds : null;
        AppMenu(entry,anchor??new Rectangle(location,Size.Empty),anchor!=null);
    }

    void AppMenu(Entry e,Rectangle r,bool alignRight=true)
    {
        var pinned=Prefs.Favorites.Contains(e.App.Id);
        List<Choice> choices=[
            new("details",T("Podrobnosti","App details"),"\uE946",()=>ShowEntry(e)),
            new("favorite",pinned?T("Odebrat z oblíbených","Remove from favorites"):T("Přidat do oblíbených","Add to favorites"),
                pinned?"\uEB52":"\uEB51",()=>Favorite(e))
        ];
        if(CanAddShortcut(e)) choices.Add(new("shortcut",T("Přidat zástupce na plochu","Add desktop shortcut"),"\uE7F4",()=>AddShortcut(e)));
        if(e.Installed!="") choices.Add(new("folder",T("Otevřít složku","Open folder"),"\uE8B7",()=>Folder(e)));
        if(!string.IsNullOrEmpty(e.App.Repository)) choices.Add(new("source",T("Otevřít projekt","View project"),"\uE8A7",()=>Open(e.App.Repository)));
        if(e.CanUninstall&&!Busy) choices.Add(new("remove",T("Odinstalovat","Uninstall"),"\uE74D",()=>Uninstall(e),true));
        ShowMenu(r,choices,alignRight);
    }

    void DrawPopup()
    {
        if (popup is not { } menu) return;
        int w=menu.Items.Any(item=>item.Key=="shortcut")?256:236, h=menu.Items.Count*37+10;
        int x=Math.Clamp(menu.AlignRight?menu.Anchor.Right-w:menu.Anchor.Left,10,width-w-10);
        int y=menu.Anchor.Bottom+5;
        if(y+h>height-Footer) y=menu.Anchor.Top-h-5;
        var popupBounds=new Rectangle(x,Math.Clamp(y,Bar+2,height-Footer-h),w,h);
        targets.Clear();
        Hotspot("dismiss",T("Zavřít nabídku","Close menu"),ClientRectangleLogical,Dismiss);
        Box(Rectangle.Inflate(popupBounds,4,4),Color.FromArgb(22,0,0,0));
        Box(popupBounds,Panel,0,Edge);
        int top=popupBounds.Top+5;
        foreach(var item in menu.Items)
        {
            var row=new Rectangle(x+5,top,w-10,37);
            bool hot=Hotspot("menu-"+item.Key,item.Label,row,()=>{ Dismiss(); item.Run(); });
            if (hot) Box(row,item.Danger?(dark?C("44242D"):C("FFE7EB")):Wash);
            if (item.Danger) Rule(Line,x+12,top,x+w-12,top);
            if (item.Glyph!="") Glyph(item.Glyph,new(x+9,top,32,37),15,item.Danger?Danger:Muted);
            Label(item.Label,new(x+44,top,w-51,37),14,item.Danger?Danger:Ink);
            top+=37;
        }
    }
}
