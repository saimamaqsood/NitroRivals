namespace NitroRivals.Forms;

public class ThemedDialog : Form
{
    private ThemedDialog(string title, string message, string buttonText, Color accent, string? secondary = null)
    {
        // Grow the dialog with the number of text lines so nothing hides behind the button.
        int lineCount = message.Split('\n').Length;
        int baseHeight = secondary is null ? 290 : 360;
        int extraHeight = Math.Max(0, lineCount - 4) * 22;
        int height = baseHeight + extraHeight;

        FormUi.Setup(this, "Nitro Rivals", 460, height);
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
        lblMsg.Size = new Size(ClientSize.Width - 80, height - 155);
        lblMsg.TextAlign = ContentAlignment.TopCenter;
        lblMsg.ForeColor = Theme.Text;

        var btn = FormUi.AddButton(this, buttonText, secondary is null ? 130 : 40, height - 72, secondary is null ? 200 : 180);
        Theme.StyleButton(btn, accent, Theme.Background, ControlPaint.Light(accent));
        btn.DialogResult = DialogResult.OK;
        AcceptButton = btn;
        if (secondary is not null)
        {
            var back = FormUi.AddButton(this, secondary, 240, height - 72, 180, primary: false);
            back.DialogResult = DialogResult.Cancel;
            CancelButton = back;
        }
        else
        {
            CancelButton = btn;
        }
    }

    public static void Show(IWin32Window owner, string title, string message,
        Color accent, string buttonText = "LET'S RACE")
    {
        using var d = new ThemedDialog(title, message, buttonText, accent);
        d.ShowDialog(owner);
    }

    public static bool Retry(IWin32Window owner, string title, string message, Color accent)
    {
        using var dialog = new ThemedDialog(title, message, "Retry", accent, "Back");
        return dialog.ShowDialog(owner) == DialogResult.OK;
    }
}