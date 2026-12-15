namespace NitroRivals.Forms;

public class ThemedDialog : Form
{
    private ThemedDialog(string title, string message, string buttonText, Color accent)
    {
        FormUi.Setup(this, "Nitro Rivals", 420, 290);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Theme.Background;
        Theme.AddStripe(this);

        var lblTitle = FormUi.AddLabel(this, title, 0, 30, 20f, true);
        lblTitle.AutoSize = false;
        lblTitle.Size = new Size(ClientSize.Width, 40);
        lblTitle.TextAlign = ContentAlignment.MiddleCenter;
        lblTitle.ForeColor = accent;

        var lblMsg = FormUi.AddLabel(this, message, 40, 85, 11f);
        lblMsg.AutoSize = false;
        lblMsg.Size = new Size(ClientSize.Width - 80, 100);
        lblMsg.TextAlign = ContentAlignment.TopCenter;
        lblMsg.ForeColor = Theme.Text;

        var btn = FormUi.AddButton(this, buttonText, 110, 205, 200);
        Theme.StyleButton(btn, accent, Theme.Background, ControlPaint.Light(accent));
        btn.Click += (s, e) => Close();
        AcceptButton = btn;
        CancelButton = btn;
    }

    public static void Show(IWin32Window owner, string title, string message,
        Color accent, string buttonText = "LET'S RACE")
    {
        using var d = new ThemedDialog(title, message, buttonText, accent);
        d.ShowDialog(owner);
    }
}