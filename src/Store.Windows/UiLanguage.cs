using WorkFlow;
using static Jirka.Store.StoreText;

namespace Jirka.Store.Desktop;

internal sealed class Confirmation : Form
{
    internal Confirmation(Icon icon, string message)
    {
        Style.Window(this, "Jirka Hub");
        Icon = icon;
        ShowInTaskbar = MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimumSize = Size.Empty;
        int available = Math.Min(380, Screen.FromPoint(Cursor.Position).WorkingArea.Height / 2);
        var text = Style.Label(message);
        text.ForeColor = Style.Ink;
        text.MaximumSize = new Size(460, 0);
        int height = Math.Clamp(text.GetPreferredSize(new Size(460, 0)).Height + 10, 55, available);
        ClientSize = new Size(535, height + 96);
        var body = Style.Layout(this, -1, 44);
        var content = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        content.Controls.Add(text);
        var yes = Style.Button(T("Ano", "Yes"), true);
        var no = Style.Button(T("Ne", "No"));
        yes.DialogResult = DialogResult.Yes;
        no.DialogResult = DialogResult.No;
        var actions = Style.Actions(no, yes);
        actions.FlowDirection = FlowDirection.RightToLeft;
        body.Controls.Add(content, 0, 0);
        body.Controls.Add(actions, 0, 1);
        Controls.Add(body);
        CancelButton = no;
        ActiveControl = no;
    }
}
