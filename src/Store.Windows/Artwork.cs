using System.Drawing.Drawing2D;
using System.Drawing.Text;
using WorkFlow;

namespace Jirka.Store.Desktop;

internal sealed partial class StoreWindow
{
    static Color C(string code) => ColorTranslator.FromHtml("#" + code);
    Color Ink => Prefs.Dark ? C("F6F5FF") : C("1E1F35");
    Color Muted => Prefs.Dark ? C("BEBBD5") : C("605F76");
    Color Accent => Prefs.Dark ? C("C5B9FF") : C("6044CC");
    Color Page => Prefs.Dark ? C("14141F") : C("F8F8FC");
    Color Panel => Prefs.Dark ? C("202031") : Color.White;
    Color Line => Prefs.Dark ? C("38384B") : C("E8E7F0");
    Color Wash => Prefs.Dark ? C("393253") : C("EEEAFF");
    Color Hot => Prefs.Dark ? C("2C2C41") : C("F5F4FB");
    Color ActionColor => Prefs.Dark ? C("7459DE") : C("6549D4");
    readonly Dictionary<(int,string),Font> fonts = [];
    readonly Dictionary<string,Bitmap?> art = [];
    Graphics g = null!;

    Font Face(int size, string name = "Segoe UI")
    {
        if (!fonts.TryGetValue((size,name), out var font))
            fonts[(size,name)] = font = new Font(name, size, FontStyle.Regular, GraphicsUnit.Pixel);
        return font;
    }

    void Label(string s, Rectangle box, int size, Color ink, bool strong = false,
        StringAlignment align = StringAlignment.Near, bool wrap = false, string? font = null)
    {
        if (box.Width < 1 || box.Height < 1 || string.IsNullOrEmpty(s)) return;
        using var paint = new SolidBrush(ink);
        using var format = new StringFormat
        {
            Alignment = align, LineAlignment = wrap ? StringAlignment.Near : StringAlignment.Center,
            Trimming = StringTrimming.EllipsisCharacter,
            FormatFlags = wrap ? StringFormatFlags.LineLimit : StringFormatFlags.NoWrap
        };
        g.DrawString(s, Face(size, font ?? (strong ? "Segoe UI Semibold" : "Segoe UI")), paint, box, format);
    }

    void Glyph(string glyph, Rectangle r, int size, Color ink)
    {
        if (glyph == "\uE8B7")
        {
            int x = r.X + r.Width/2 - 8, y=r.Y+r.Height/2-6;
            using var pen = new Pen(ink,1.35f) { LineJoin = LineJoin.Round };
            g.DrawPolygon(pen,new Point[]{new(x,y),new(x+6,y),new(x+8,y+2),new(x+16,y+2),new(x+16,y+12),new(x,y+12)});
            Rule(ink,x,y+5,x+16,y+5);
            return;
        }
        Label(glyph, r, size, ink, align:StringAlignment.Center, font:"Segoe MDL2 Assets");
    }

    static GraphicsPath Round(RectangleF r, float radius)
    {
        var path = new GraphicsPath();
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        if (d <= 0) { path.AddRectangle(r); return path; }
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right-d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right-d, r.Bottom-d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom-d, d, d, 90, 90);
        path.CloseFigure(); return path;
    }
    void Box(Rectangle r, Color fill, int radius = 0, Color? stroke = null)
    {
        using var brush = new SolidBrush(fill);
        using var path = Round(r, radius);
        g.FillPath(brush, path);
        if (stroke is Color color) { using var pen = new Pen(color, 1); g.DrawPath(pen, path); }
    }
    void Dot(Color color, float x, float y, float diameter)
    {
        using var b = new SolidBrush(color);
        g.FillEllipse(b, x, y, diameter, diameter);
    }
    void Rule(Color color, float x, float y, float x2, float y2, float width = 1)
    {
        using var p = new Pen(color, width) { StartCap=LineCap.Round, EndCap=LineCap.Round };
        g.DrawLine(p, x,y,x2,y2);
    }
    void Shape(Color color, params PointF[] points)
    {
        using var b = new SolidBrush(color);
        g.FillPolygon(b, points);
    }
    Bitmap? ImageFor(string id) => Artwork("screen/" + id + ".jpg");
    Bitmap? Artwork(string resource)
    {
        if(library.MediaPath(resource) is { } path)
        {
            if(art.TryGetValue(path,out var remote) && remote!=null)return remote;
            if(!art.ContainsKey(path))
            {
                try
                {
                    using var originalMedia=Image.FromFile(path);
                    return art[path]=new Bitmap(originalMedia);
                }
                catch(Exception e) when(e is IOException or ArgumentException or OutOfMemoryException or UnauthorizedAccessException)
                { art[path]=null; }
            }
        }
        if (art.TryGetValue(resource, out var cached)) return cached;
        using var stream = typeof(Library).Assembly.GetManifestResourceStream(resource);
        if (stream == null) return art[resource] = null;
        using var original = Image.FromStream(stream);
        return art[resource] = new Bitmap(original);
    }

    void DrawLogo(Entry e, Rectangle r)
    {
        var image=Artwork("icon/" + e.App.Id + ".png");
        if(image==null && e.App.Id is "jirka-store-linux" or "jirka-store-macos")image=Artwork("icon/jirka-store-windows.png");
        if (image is { } icon) g.DrawImage(icon, r);
        else
        {
            Box(r, ActionColor, Math.Max(3,r.Width/4));
            Label(System.Globalization.StringInfo.GetNextTextElement(e.App.DisplayName), r,
                Math.Max(11,r.Height/2), Color.White, true, StringAlignment.Center);
        }
    }

    void Shadow(Rectangle r, int radius, int spread=12, int offset=5, int alpha=6)
    {
        r.Offset(0,offset);
        for (int i=spread; i>=0; i-=2)
            Box(Rectangle.Inflate(r,i,i), Color.FromArgb(alpha,19,15,66), radius+i);
    }

    void Preview(Entry e, Rectangle r, bool fit, int radius = 9)
    {
        var img = ImageFor(e.App.Id);
        var saved = g.Save();
        using var clip = Round(r, radius);
        g.SetClip(clip, CombineMode.Intersect);
        Box(r, Prefs.Dark ? C("0F2026") : C("E7EFF1"));
        if (img == null)
        {
            Diagram(e, r);
        }
        else
        {
            float ratio = fit ? Math.Min((float)r.Width/img.Width, (float)r.Height/img.Height) :
                Math.Max((float)r.Width/img.Width, (float)r.Height/img.Height);
            float w = img.Width * ratio, h = img.Height * ratio;
            g.DrawImage(img, r.X+(r.Width-w)/2, r.Y+(r.Height-h)*(fit ? .5f : .16f), w, h);
        }
        g.Restore(saved);
    }
    void Diagram(Entry e, Rectangle r)
    {
        using var fill = new LinearGradientBrush(r, C("194E50"), C("0B293A"), 25f);
        g.FillRectangle(fill, r);
        int x = r.X+r.Width/2, y = r.Y+r.Height/2;
        for(int i=-5;i<=5;i++)
        {
            Rule(C("316163"), x-150, y+i*14, x+150, y+i*14);
            Rule(C("316163"), x+i*24, y-80, x+i*24, y+80);
        }
        if(e.App.Id=="jirka-store-windows") { Bag(x-31,y-31,62); return; }
        Box(new(x-42,y-29,84,58),C("0B3136"),8,C("85D5C2"));
        for(int i=0;i<8;i++)
            foreach(int direction in new[]{-1,1})
                Rule(C("F1CF78"),x-32+i*9,y+direction*29,x-32+i*9,y+direction*35,3);
        Glyph(e.App.Category=="pc" ? "\uE701" : "\uE950",new(x-30,y-25,60,50),30,C("AAEDCC"));
    }
    void Bag(int x,int y,int size)
    {
        if (Artwork("icon/jirka-store-windows.png") is { } mark)
        {
            g.DrawImage(mark, new Rectangle(x, y, size, size));
            return;
        }
        var state = g.Save();
        g.TranslateTransform(x,y); g.ScaleTransform(size/42f,size/42f);
        Box(new(0,0,42,42),Style.Accent,12);
        using var handle = new Pen(C("F7CA73"),2.6f);
        g.DrawArc(handle,14,7,14,16,180,180);
        Box(new(9,15,24,19),C("FFF6DD"),3);
        Rule(Style.Accent,21,19,21,28,2.4f);
        Rule(Style.Accent,17,24,21,28,2.4f);
        Rule(Style.Accent,25,24,21,28,2.4f);
        g.Restore(state);
    }
}
