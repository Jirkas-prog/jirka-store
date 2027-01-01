using Microsoft.Win32;
using System.Runtime.InteropServices;
using static Jirka.Store.StoreText;

namespace Jirka.Store.Desktop;

internal sealed partial class StoreWindow
{
    bool dark;
    static bool SystemDark()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        { return false; }
    }

    void ApplyTheme()
    {
        dark = Prefs.Theme == "dark" || Prefs.Theme == "system" && SystemDark();
        BackColor = Page;
        ForeColor = Ink;
        search.BackColor = address.BackColor = Panel;
        search.ForeColor = address.ForeColor = Ink;
        search.HintColor = Muted;
        search.Invalidate();
        Invalidate();
    }

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    [DllImport("user32.dll")]
    static extern bool IsZoomed(IntPtr hwnd);

    void StyleDialog(Form dialog)
    {
        void PaintControls(Control c)
        {
            if (c is Button b)
            {
                bool primary = b.ForeColor == Color.White;
                b.BackColor = primary ? ActionColor : Hot;
                b.ForeColor = primary ? Color.White : Ink;
                b.FlatAppearance.BorderColor = primary ? ActionColor : Edge;
            }
            else
            {
                c.BackColor = Panel;
                c.ForeColor = Ink;
            }
            foreach (Control child in c.Controls) PaintControls(child);
        }
        PaintControls(dialog);
        int useDark = dark ? 1 : 0;
        DwmSetWindowAttribute(dialog.Handle, 20, ref useDark, sizeof(int));
    }

    // Keep the native resizable frame, caption dragging, system menu and snapping.
    // Replace only the drawing area so the catalog toolbar can share the title row.
    protected override void WndProc(ref Message m)
    {
        const int NcCalcSize = 0x83, NcHitTest = 0x84;
        if (m.Msg == NcCalcSize)
        {
            if (m.WParam != IntPtr.Zero && IsZoomed(m.HWnd))
            {
                var bounds = Screen.FromHandle(m.HWnd).WorkingArea;
                Marshal.WriteInt32(m.LParam, 0, bounds.Left);
                Marshal.WriteInt32(m.LParam, 4, bounds.Top);
                Marshal.WriteInt32(m.LParam, 8, bounds.Right);
                Marshal.WriteInt32(m.LParam, 12, bounds.Bottom);
            }
            m.Result = IntPtr.Zero;
            return;
        }
        if (m.Msg == NcHitTest && scale > 0)
        {
            var p = PointToClient(new Point(unchecked((int)m.LParam)));
            if (WindowState == FormWindowState.Normal)
            {
                int border = Math.Max(5, DeviceDpi / 16);
                bool left = p.X < border, right = p.X >= ClientSize.Width - border;
                int edge = p.Y < border ? left ? 13 : right ? 14 : 12 :
                    p.Y >= ClientSize.Height-border ? left ? 16 : right ? 17 : 15 : left ? 10 : right ? 11 : 0;
                if (edge != 0) { m.Result = edge; return; }
            }
            m.Result = Logical(p).Y < Bar && At(p) == null && !zoomImage && popup == null ? 2 : 1;
            return;
        }
        base.WndProc(ref m);
        if (m.Msg is 0x1A or 0x31A && library != null && Prefs.Theme == "system" && !IsDisposed)
            ApplyTheme();
    }

    const int Bar = 62;
    void Caption()
    {
        bool max = WindowState == FormWindowState.Maximized;
        void Command(int index, string id, string name, string icon, Action click)
        {
            var r = new Rectangle(width - 43 * index, 0, 43, Bar);
            bool hot = Hotspot(id, name, r, click);
            if (hot) Box(r, index == 1 ? C("C42B36") : Wash);
            Glyph(icon, r, 12, hot && index == 1 ? Color.White : hot ? Ink : Muted);
        }
        Rule(Line, width-130, 0, width-130, Bar);
        Command(3, "min", T("Minimalizovat", "Minimize"), "\uE921", () => WindowState = FormWindowState.Minimized);
        Command(2, "max", max ? T("Obnovit", "Restore") : T("Maximalizovat", "Maximize"), max ? "\uE923" : "\uE922",
            () => WindowState = max ? FormWindowState.Normal : FormWindowState.Maximized);
        Command(1, "close", T("Zavřít", "Close"), "\uE8BB", Close);
    }
}

internal sealed class SearchBox : TextBox
{
    public string Hint { get; set; } = T("Hledat v katalogu", "Search the catalog");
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
