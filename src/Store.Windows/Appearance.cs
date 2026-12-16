using System.Drawing.Drawing2D;

namespace Jirka.Store.Desktop;

internal sealed partial class StoreWindow
{
    bool choosing;

    void ChooseSkin()
    {
        if (choosing) return;
        previousY = scroll.Value;
        choosing = true;
        ActiveControl = null;
        ResetScroll();
        UpdateResults();
    }

    void ApplySkin(string skin)
    {
        if (skin is not ("dock" or "desk")) return;
        string from = Prefs.Skin;
        Prefs.Skin = skin;
        choosing = catalogOpen = zoomImage = false;
        selected = "";
        if (tab == "draft" && skin == "dock" && !Prefs.ShowDrafts) tab = "all";
        if (from == "dock" && results.Count > 0)
            deskSelection = results[Math.Min(results.Count-1, dockPage * PageSize)].App.Id;
        dockPage = 0;
        ResetScroll();
        WriteSettings();
        if (skin == "dock" && from == "desk")
            dockPage = Math.Max(0,results.FindIndex(e=>e.App.Id==deskSelection)) / PageSize;
        if (skin=="desk" && deskRowHeight>0) DeskMove(0);
        ActiveControl = null;
        StartUpdates();
    }

    void DrawChooser()
    {
        scroll.Visible=false;
        using var bg = new LinearGradientBrush(clipArea,Prefs.Dark?C("16162B"):C("F8F8FF"),
            Prefs.Dark?C("24203D"):C("E7E5F8"),65f);
        g.FillRectangle(bg,clipArea);
        int gap=24, w=Math.Min(525, Math.Min((width-108-gap)/2,(int)((height-320)*1.6)));
        w=Math.Max(395,w);
        int shot=w*5/8;
        int h=shot+124;
        int x=width/2-w-gap/2;
        int top=Math.Max(18,(height-h-196)/2);
        int y=top+132;
        Label("Jirka Store",new(0,top,width,31),18,Accent,true,StringAlignment.Center);
        Label("Vyberte si vzhled obchodu",new(0,top+34,width,51),36,Ink,true,StringAlignment.Center);
        Label("V obou najdete stejné aplikace, knihovnu i oblíbené položky.",
            new(0,top+86,width,30),16,Muted,false,StringAlignment.Center);

        void Option(string key,string name,string text,int left)
        {
            var card=new Rectangle(left,y,w,h);
            bool active=Prefs.Skin==key;
            bool hot=Hotspot("choose-"+key,"Použít vzhled "+name,card,()=>ApplySkin(key));
            Shadow(card,21,12,6,3);
            Box(card,Panel,21,hot||active ? Accent:Line);
            var shotRect=new Rectangle(left+12,y+12,w-24,shot-15);
            using var mask=Round(shotRect,13);
            var saved=g.Save();
            g.SetClip(mask,CombineMode.Intersect);
            if(Artwork("dock/preview-"+key+".jpg") is { } img) g.DrawImage(img,shotRect);
            else Box(shotRect,Wash);
            g.Restore(saved);
            Box(shotRect,Color.Transparent,13,Line);
            int tx=left+22, ty=y+shot+9;
            Label(name,new(tx,ty,w-135,34),23,Ink,true);
            if(active) Label("Aktivní",new(card.Right-119,ty,94,34),13,Accent,true,StringAlignment.Far);
            Label(text,new(tx,ty+35,w-42,28),14,Muted);
            Label("Použít vzhled",new(tx,ty+68,160,29),15,Accent,true);
            var arrow=new Rectangle(card.Right-57,ty+65,35,35);
            Box(arrow,hot?ActionColor:Wash,18);
            Glyph("\uE72A",arrow,16,hot?Color.White:Accent);
        }

        Option("dock","Dok","Velké ikony a oblíbené aplikace ve spodní liště.",x);
        Option("desk","Pracovní stůl","Seznam aplikací a stálý náhled s podrobnostmi.",x+w+gap);
        Label("Vzhled můžete kdykoli změnit v nastavení.",new(0,y+h+16,width,32),14,Muted,false,StringAlignment.Center);
        if(Prefs.Skin!="") IconButton("closeChooser","Zavřít výběr vzhledu","\uE711",new(width-64,22,40,40),Back);
    }
}

// Windows draws its standard placeholder in a fixed gray, illegible on the dark Dock search field.
internal sealed class SearchBox : TextBox
{
    public string Hint { get; set; } = "Hledat v katalogu";
    public Color HintColor { get; set; } = Color.Gray;
    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg != 0x000F || TextLength != 0 || !IsHandleCreated) return;
        using var canvas=Graphics.FromHwnd(Handle);
        TextRenderer.DrawText(canvas,Hint,Font,ClientRectangle,HintColor,
            TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);
    }
}
