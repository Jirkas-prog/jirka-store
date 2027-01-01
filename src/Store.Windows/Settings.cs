using static Jirka.Store.StoreText;

namespace Jirka.Store.Desktop;

internal sealed partial class StoreWindow
{
    bool settings;

    void Configure()
    {
        Dismiss();
        RememberSection();
        settings=true;
        search.Visible=false;
        address.Text=Prefs.Source;
        address.Visible=true;
        ActiveControl=null;
        ResetScroll();
    }

    void FinishSettings()
    {
        ActiveControl=null;
        address.Visible=false;
        settings=false;
        var saved=sections.GetValueOrDefault(tab);
        ResetScroll();
        pendingPosition=saved?.Place;
        focusId=pendingPosition?.Focus??"";
        UpdateResults();
        OfferStoreUpdate();
    }

    void ChangeLanguage(string language)
    {
        library.SetLanguage(language);
        search.AccessibleName=T("Hledat aplikaci","Search for an app");
        tips.RemoveAll();
        if (!Busy) status=library.LoadedSource=="embedded"?T("Přibalený katalog","Bundled catalog"):
            library.Custom?T("Vlastní katalog","Custom catalog"):T("Uložený katalog","Saved catalog");
        search.Invalidate();
        UpdateResults();
    }

    void ChooseFile()
    {
        using var picker=new OpenFileDialog
        {
            Title=T("Vybrat katalog","Choose catalog"),
            Filter=T("Katalog (*.json)|*.json","Catalog (*.json)|*.json")
        };
        if (picker.ShowDialog(this)==DialogResult.OK) address.Text=picker.FileName;
    }

    void ApplySource()
    {
        if (Busy || address.Text.Trim()==Prefs.Source) return;
        string source=address.Text.Trim();
        if (source.Length==0) source=CatalogIO.DesktopSource;
        address.Text=source;
        Reload(source);
    }

    void DrawSettings()
    {
        limit=0;
        Box(new(0,0,width,Bar),Header);
        Rule(Line,0,Bar,width,Bar);
        Caption();
        Button("back",T("Zpět","Back"),new(22,13,104,36),Back,glyph:"\uE72B");
        Label(T("Nastavení","Settings"),new(151,8,width-310,46),19,Ink,true);

        if (!library.Custom)
        {
            string caption=library.StoreUpdate is { } offered ? T("Aktualizovat Hub na ","Update Hub to ")+offered.App.Version :
                T("Zkontrolovat aktualizace Hubu","Check Hub for updates");
            Button("check-hub",caption,new(width-442,13,267,36),()=>
            {
                if(library.StoreUpdate is { } update) AskForStoreUpdate(update);
                else CheckHub();
            },enabled:!Busy);
        }

        int w=Math.Min(width-60,814), x=(width-w)/2;
        int top=Bar+Math.Clamp((height-Bar-Footer-414)/3,12,65);
        int right=x+w-25, left=x+25, control=right-418;
        Box(new(x,top,w,234),Panel,0,Line);
        void RowLabel(int y,string title)
        {
            Label(title,new(left,y,control-left-8,34),15,Ink,true);
            if(y<top+170) Rule(Line,left,y+46,right,y+46);
        }
        void Pick(string key,string label,int px,int py,int size,bool active,Action action)
        {
            var r=new Rectangle(px,py,size,34);
            bool hot=Hotspot(key,label+(active?T(" · vybráno"," · selected"):""),r,action);
            Box(r,active?Wash:hot?Hot:Panel,0,Edge);
            Label(label,r,14,active?Accent:Ink,active,StringAlignment.Center);
            if(active) Box(new(px+1,r.Bottom-2,size-1,2),C("526CF6"));
        }
        int y=top+12;
        RowLabel(y,T("Vzhled","Appearance"));
        void Theme(string key,string name,int offset,int size) =>
            Pick("theme-"+key,name,control+offset,y,size,Prefs.Theme==key,()=>
            {
                Prefs.Theme=key;
                ApplyTheme();
                WriteSettings();
            });
        Theme("system",T("Podle systému","Match system"),0,164);
        Theme("light",T("Světlý","Light"),164,127);
        Theme("dark",T("Tmavý","Dark"),291,127);

        y+=58;
        RowLabel(y,T("Jazyk","Language"));
        Pick("lang-cs","Čeština",control,y,209,Prefs.Language=="cs",()=>ChangeLanguage("cs"));
        Pick("lang-en","English",control+209,y,209,Prefs.Language=="en",()=>ChangeLanguage("en"));
        y+=58;
        RowLabel(y,T("Velikost rozhraní","Interface scale"));
        void Zoom(int value) { Prefs.Zoom=Math.Clamp(value,85,125); WriteSettings(); }
        Button("minus","−",new(control,y,54,34),()=>Zoom(Prefs.Zoom-5),enabled:Prefs.Zoom>85);
        Label(Prefs.Zoom+" %",new(control+54,y,118,34),15,Ink,true,StringAlignment.Center);
        Button("plus","+",new(control+172,y,54,34),()=>Zoom(Prefs.Zoom+5),enabled:Prefs.Zoom<125);
        Button("default-zoom",T("Obnovit 100 %","Reset to 100%"),new(right-174,y,174,34),()=>Zoom(100));
        y+=58;
        RowLabel(y,T("Připravované aplikace","Upcoming apps"));
        Pick("draft-off",T("Skrýt","Hide"),control,y,209,!Prefs.ShowDrafts,()=>{Prefs.ShowDrafts=false;WriteSettings();});
        Pick("draft-on",T("Zobrazit","Show"),control+209,y,209,Prefs.ShowDrafts,()=>{Prefs.ShowDrafts=true;WriteSettings();});

        y=top+252;
        Box(new(x,y,w,161),Panel,0,Line);
        address.AccessibleName=T("Zdroj katalogu","Catalog source");
        Label(address.AccessibleName,new(left,y+8,220,32),15,Ink,true);
        Label(T("Používejte pouze důvěryhodné zdroje.","Use only sources you trust."),
            new(right-475,y+8,475,32),13,Muted,align:StringAlignment.Far);
        Box(new(left,y+47,right-left,38),Hot,0,address.Focused?Accent:Edge);
        address.BackColor=Hot;
        address.Font=Face((int)Math.Round(14*scale));
        address.SetBounds((int)((left+12)*scale),(int)((y+66)*scale-address.PreferredHeight/2),
            (int)((w-74)*scale),address.PreferredHeight);
        Button("choose-file",T("Vybrat soubor","Choose file"),new(left,y+103,154,36),ChooseFile);
        Button("default-source",T("Výchozí katalog","Default catalog"),new(left+165,y+103,156,36),()=>address.Text=CatalogIO.DesktopSource);
        Button("apply-source",T("Použít zdroj","Apply source"),new(right-160,y+103,160,36),ApplySource,true,
            enabled:!Busy&&address.Text.Trim()!=Prefs.Source);
        DrawStatus();
    }
}
