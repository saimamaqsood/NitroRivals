using System;
using System.Drawing;
using System.Windows.Forms;

namespace NitroRivals;

public class NitroDialog : Form
{
    // Aap apni theme ke colors yahan set kar sakte hain
    private static readonly Color BgColor = Color.FromArgb(18, 20, 28);
    private static readonly Color BorderColor = Color.FromArgb(255, 68, 51); // Nitro accent
    private static readonly Color TextColor = Color.FromArgb(240, 244, 248);
    private static readonly Color MutedText = Color.FromArgb(165, 173, 189);
    private static readonly Color ButtonBg = Color.FromArgb(220, 53, 40);
    private static readonly Color ButtonHover = Color.FromArgb(245, 72, 58);

    private NitroDialog(string title, string message, bool isError)
    {
        Text = title;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(390, 175);
        BackColor = BgColor;
        ShowInTaskbar = false;
        KeyPreview = true;

        // Top bar / Title
        var lblTitle = new Label
        {
            Text = title.ToUpperInvariant(),
            ForeColor = MutedText,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            Location = new Point(18, 14),
            AutoSize = true
        };

        // Close 'X' button
        var btnClose = new Button
        {
            Text = "✕",
            ForeColor = MutedText,
            BackColor = BgColor,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            Size = new Size(30, 28),
            Location = new Point(ClientSize.Width - 42, 10),
            Cursor = Cursors.Hand,
            TabStop = false
        };
        btnClose.FlatAppearance.BorderSize = 0;
        btnClose.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };

        // Badge icon (Error X or Info)
        var badgeColor = isError ? Color.FromArgb(224, 62, 45) : Color.FromArgb(0, 180, 216);
        var pnlBadge = new Panel
        {
            Size = new Size(40, 40),
            Location = new Point(22, 56),
            BackColor = Color.Transparent
        };
        pnlBadge.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var brush = new SolidBrush(badgeColor);
            e.Graphics.FillEllipse(brush, 1, 1, 37, 37);

            using var pen = new Pen(Color.White, 2.5f);
            if (isError)
            {
                e.Graphics.DrawLine(pen, 12, 12, 27, 27);
                e.Graphics.DrawLine(pen, 27, 12, 12, 27);
            }
            else
            {
                e.Graphics.FillEllipse(Brushes.White, 18, 10, 4, 4);
                e.Graphics.FillRectangle(Brushes.White, 18, 17, 4, 12);
            }
        };

        // Message text
        var lblMessage = new Label
        {
            Text = message,
            ForeColor = TextColor,
            Font = new Font("Segoe UI", 10.5f, FontStyle.Regular),
            Location = new Point(76, 54),
            Size = new Size(290, 52),
            TextAlign = ContentAlignment.MiddleLeft
        };

        // OK button
        var btnOk = new Button
        {
            Text = "OK",
            ForeColor = Color.White,
            BackColor = ButtonBg,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            Size = new Size(96, 34),
            Location = new Point(ClientSize.Width - 118, ClientSize.Height - 50),
            Cursor = Cursors.Hand
        };
        btnOk.FlatAppearance.BorderSize = 0;
        btnOk.MouseEnter += (_, _) => btnOk.BackColor = ButtonHover;
        btnOk.MouseLeave += (_, _) => btnOk.BackColor = ButtonBg;
        btnOk.Click += (_, _) => { DialogResult = DialogResult.OK; Close(); };

        AcceptButton = btnOk;
        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
                Close();
            }
        };

        Controls.Add(lblTitle);
        Controls.Add(btnClose);
        Controls.Add(pnlBadge);
        Controls.Add(lblMessage);
        Controls.Add(btnOk);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var borderPen = new Pen(BorderColor, 1.5f);
        e.Graphics.DrawRectangle(borderPen, 0.75f, 0.75f, ClientSize.Width - 1.5f, ClientSize.Height - 1.5f);
    }

    public static void ShowError(IWin32Window? owner, string message, string title = "Nitro Rivals")
    {
        using var dlg = new NitroDialog(title, message, isError: true);
        dlg.ShowDialog(owner);
    }

    public static void ShowInfo(IWin32Window? owner, string message, string title = "Nitro Rivals")
    {
        using var dlg = new NitroDialog(title, message, isError: false);
        dlg.ShowDialog(owner);
    }
}
