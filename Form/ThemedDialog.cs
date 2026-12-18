using System.Drawing;
using System.Windows.Forms;

namespace NitroRivals.Forms;

public class ThemedDialog : Form
{
    private ThemedDialog(string title, string message, string buttonText, Color accent)
    {
        FormUi.Setup(this, "Nitro Rivals", 380, 210);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Theme.Background;
        Theme.AddStripe(this);

        var lblTitle = FormUi.AddLabel(this, title, 0, 18, 16f, true);
        lblTitle.AutoSize = false;
        lblTitle.Size = new Size(ClientSize.Width, 30);
        lblTitle.TextAlign = ContentAlignment.MiddleCenter;
        lblTitle.ForeColor = accent;

        var lblMsg = FormUi.AddLabel(this, message, 24, 56, 10f);
        lblMsg.AutoSize = false;
        lblMsg.Size = new Size(ClientSize.Width - 48, 76);
        lblMsg.TextAlign = ContentAlignment.TopCenter;
        lblMsg.ForeColor = Theme.Text;

        int btnWidth = 160;
        int btnLeft = (ClientSize.Width - btnWidth) / 2;
        var btn = FormUi.AddButton(this, buttonText, btnLeft, 146, btnWidth);
        btn.Height = 36;
        Theme.StyleButton(btn, accent, Theme.Background, ControlPaint.Light(accent));
        btn.Click += (_, _) =>
        {
            DialogResult = DialogResult.OK;
            Close();
        };

        AcceptButton = btn;
        CancelButton = btn;
    }

    public static void Show(IWin32Window? owner, string title, string message,
        Color accent, string buttonText = "LET'S RACE")
    {
        using var d = new ThemedDialog(title, message, buttonText, accent);
        d.ShowDialog(owner);
    }
}
