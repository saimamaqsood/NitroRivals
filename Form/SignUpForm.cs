using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using NitroRivals.Exceptions;
using NitroRivals.Services;

namespace NitroRivals.Forms;

public class SignUpForm : Form
{
    private readonly TextBox _txtUser;
    private readonly TextBox _txtEmail;
    private readonly TextBox _txtPass;
    private readonly TextBox _txtConfirm;
    private readonly Panel _userBox;
    private readonly Panel _emailBox;
    private readonly Panel _passBox;
    private readonly Panel _confirmBox;
    private readonly Button _btnTogglePass;
    private readonly Button _btnToggleConfirm;
    private readonly Button _btnSignUp;
    private readonly Button _btnBack;
    private readonly Panel _card;
    private readonly AuthService _auth = new();

    private bool _showPass;
    private bool _showConfirm;

    public SignUpForm()
    {
        FormUi.Setup(this, "Nitro Rivals - Sign Up", 480, 668);
        BackColor = Theme.Background;
        DoubleBuffered = true;
        Theme.AddStripe(this);

        _card = new Panel
        {
            Size = new Size(436, 602),
            BackColor = Color.Transparent
        };
        FormUi.EnableDoubleBuffer(_card);
        Controls.Add(_card);

        var subtitle = FormUi.AddLabel(_card, "Internet is needed only for this step.", 0, 68, 9.5f, muted: true);
        subtitle.AutoSize = false;
        subtitle.Size = new Size(_card.Width, 22);
        subtitle.TextAlign = ContentAlignment.MiddleCenter;
        subtitle.Font = new Font("Segoe UI", 9.5f, FontStyle.Italic);

        // Username
        var lblUser = FormUi.AddLabel(_card, "Username", 32, 108, 10f, bold: true);
        lblUser.ForeColor = Theme.Text;

        _userBox = new Panel { Location = new Point(32, 134), Size = new Size(372, 46) };
        _txtUser = new TextBox();
        _userBox.Controls.Add(_txtUser);
        Theme.StyleInputContainer(_userBox, _txtUser, "Choose a driver username");
        _card.Controls.Add(_userBox);

        // Email
        var lblEmail = FormUi.AddLabel(_card, "Email", 32, 194, 10f, bold: true);
        lblEmail.ForeColor = Theme.Text;

        _emailBox = new Panel { Location = new Point(32, 220), Size = new Size(372, 46) };
        _txtEmail = new TextBox();
        _emailBox.Controls.Add(_txtEmail);
        Theme.StyleInputContainer(_emailBox, _txtEmail, "you@example.com");
        _card.Controls.Add(_emailBox);

        // Password
        var lblPass = FormUi.AddLabel(_card, "Password (min 6 characters)", 32, 280, 10f, bold: true);
        lblPass.ForeColor = Theme.Text;

        _passBox = new Panel { Location = new Point(32, 306), Size = new Size(318, 46) };
        _txtPass = new TextBox();
        _passBox.Controls.Add(_txtPass);
        Theme.StyleInputContainer(_passBox, _txtPass, "Create a password", isPassword: true);
        _card.Controls.Add(_passBox);

        _btnTogglePass = CreateEyeButton(358, 306, () => _showPass);
        _btnTogglePass.Click += (_, _) =>
        {
            _showPass = !_showPass;
            ApplyPasswordVisibility(_txtPass, _btnTogglePass, _passBox, _showPass);
        };
        _card.Controls.Add(_btnTogglePass);

        // Confirm Password
        var lblConfirm = FormUi.AddLabel(_card, "Confirm Password", 32, 366, 10f, bold: true);
        lblConfirm.ForeColor = Theme.Text;

        _confirmBox = new Panel { Location = new Point(32, 392), Size = new Size(318, 46) };
        _txtConfirm = new TextBox();
        _confirmBox.Controls.Add(_txtConfirm);
        Theme.StyleInputContainer(_confirmBox, _txtConfirm, "Re-enter your password", isPassword: true);
        _card.Controls.Add(_confirmBox);

        _btnToggleConfirm = CreateEyeButton(358, 392, () => _showConfirm);
        _btnToggleConfirm.Click += (_, _) =>
        {
            _showConfirm = !_showConfirm;
            ApplyPasswordVisibility(_txtConfirm, _btnToggleConfirm, _confirmBox, _showConfirm);
        };
        _card.Controls.Add(_btnToggleConfirm);

        // Primary CTA Button
        _btnSignUp = FormUi.AddButton(_card, "SIGN UP", 32, 464, 372, 50);
        Theme.StyleGradientButton(
            _btnSignUp,
            Theme.Cyan,
            Theme.TealGlow,
            Theme.Background,
            radius: 10,
            showChevron: true);
        _btnSignUp.Font = new Font("Segoe UI Bold", 11f);

        // Secondary Back Button
        _btnBack = FormUi.AddButton(_card, "BACK TO LOGIN    [ESC]", 32, 530, 372, 44, primary: false);
        Theme.StyleButton(_btnBack, Theme.FieldFill, Theme.Text, Theme.PurpleHover);
        _btnBack.Font = new Font("Segoe UI Semibold", 9.5f);

        AcceptButton = _btnSignUp;
        CancelButton = _btnBack;

        _btnSignUp.Click += OnSignUp;
        _btnBack.Click += (_, _) => Close();

        _card.Paint += OnCardPaint;
        Load += (_, _) => CenterCard();
        Resize += (_, _) => { CenterCard(); Invalidate(); };
        CenterCard();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Theme.DrawHudGrid(e.Graphics, ClientRectangle);
    }

    private void OnCardPaint(object? sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var cardRect = new Rectangle(0, 0, _card.Width - 1, _card.Height - 1);
        using var cardPath = Theme.CreateRoundPath(cardRect, 14);
        using (var fill = new SolidBrush(Color.FromArgb(228, Theme.CardSurface)))
            g.FillPath(fill, cardPath);

        using var borderGrad = new LinearGradientBrush(cardRect, Theme.Cyan, Theme.Purple, 45f);
        using (var border = new Pen(borderGrad, 1.5f))
            g.DrawPath(border, cardPath);

        DrawHeader(g, new Rectangle(16, 18, _card.Width - 32, 46));
    }

    private static void DrawHeader(Graphics g, Rectangle bounds)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        using var font = new Font("Segoe UI Black", 20f, FontStyle.Italic);
        const string leftText = "» CREATE";
        const string rightText = "ACCOUNT «";

        Size leftSize = TextRenderer.MeasureText(g, leftText, font, bounds.Size, TextFormatFlags.NoPadding);
        Size rightSize = TextRenderer.MeasureText(g, rightText, font, bounds.Size, TextFormatFlags.NoPadding);
        const int gap = 10;
        int totalWidth = leftSize.Width + gap + rightSize.Width;
        int startX = bounds.X + (bounds.Width - totalWidth) / 2;
        int y = bounds.Y + (bounds.Height - leftSize.Height) / 2;

        var leftRect = new Rectangle(startX, y, leftSize.Width + 6, leftSize.Height + 4);
        var rightRect = new Rectangle(startX + leftSize.Width + gap, y, rightSize.Width + 6, rightSize.Height + 4);

        using var leftGrad = new LinearGradientBrush(leftRect, Theme.Cyan, Theme.TealGlow, LinearGradientMode.Vertical);
        using var rightGrad = new LinearGradientBrush(rightRect, Theme.Orange, Theme.Pink, LinearGradientMode.Vertical);

        using var leftPath = new GraphicsPath();
        leftPath.AddString(leftText, font.FontFamily, (int)font.Style, g.DpiY * font.Size / 72f, leftRect, StringFormat.GenericTypographic);

        using var rightPath = new GraphicsPath();
        rightPath.AddString(rightText, font.FontFamily, (int)font.Style, g.DpiY * font.Size / 72f, rightRect, StringFormat.GenericTypographic);

        g.FillPath(leftGrad, leftPath);
        g.FillPath(rightGrad, rightPath);
    }

    private static Button CreateEyeButton(int x, int y, Func<bool> isRevealed)
    {
        var btn = new Button
        {
            Location = new Point(x, y),
            Size = new Size(46, 46),
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.FieldFill,
            ForeColor = Theme.Muted,
            TabStop = false,
            Cursor = Cursors.Hand
        };
        FormUi.EnableDoubleBuffer(btn);
        btn.FlatAppearance.BorderSize = 0;
        Theme.Round(btn, 8);
        btn.SizeChanged += (_, _) => { Theme.Round(btn, 8); btn.Invalidate(); };
        btn.Paint += (s, e) => PaintEyeButton((Button)s!, e, isRevealed());
        return btn;
    }

    private static void PaintEyeButton(Button btn, PaintEventArgs e, bool revealed)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Theme.FieldFill);

        var rect = new Rectangle(0, 0, btn.Width - 1, btn.Height - 1);
        using var path = Theme.CreateRoundPath(rect, 8);
        Color border = revealed ? Theme.Cyan : Theme.FieldBorder;
        using (var pen = new Pen(border, revealed ? 1.5f : 1f))
            g.DrawPath(pen, path);

        Color color = revealed ? Theme.Cyan : Theme.Muted;
        using var penIcon = new Pen(color, 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round };

        int cx = btn.Width / 2;
        int cy = btn.Height / 2;

        using var eye = new GraphicsPath();
        eye.AddBezier(cx - 10, cy, cx - 4.5f, cy - 6, cx + 4.5f, cy - 6, cx + 10, cy);
        eye.AddBezier(cx + 10, cy, cx + 4.5f, cy + 6, cx - 4.5f, cy + 6, cx - 10, cy);
        g.DrawPath(penIcon, eye);

        using var pupil = new SolidBrush(color);
        g.FillEllipse(pupil, cx - 2.8f, cy - 2.8f, 5.6f, 5.6f);

        if (!revealed)
        {
            using var mask = new Pen(Theme.FieldFill, 3f);
            g.DrawLine(mask, cx - 9, cy + 8, cx + 9, cy - 8);
            g.DrawLine(penIcon, cx - 9, cy + 8, cx + 9, cy - 8);
        }
    }

    private static void ApplyPasswordVisibility(TextBox box, Button btn, Panel container, bool visible)
    {
        box.UseSystemPasswordChar = !visible;
        btn.Invalidate();
        container.Invalidate();
    }

    private void CenterCard()
    {
        int x = Math.Max(0, (ClientSize.Width - _card.Width) / 2);
        int y = Math.Max(12, (ClientSize.Height - _card.Height) / 2);
        _card.Location = new Point(x, y);
    }

    private void OnSignUp(object? sender, EventArgs e)
    {
        try
        {
            _btnSignUp.Enabled = false;
            Cursor = Cursors.WaitCursor;

            int playerId = _auth.Register(_txtUser.Text, _txtEmail.Text, _txtPass.Text, _txtConfirm.Text);

            using var otpForm = new OtpForm(playerId, _txtEmail.Text.Trim());
            otpForm.ShowDialog(this);
            Close();   // back to LoginForm either way
        }
        catch (ArgumentException ex)         { ThemedDialog.Show(this, "INVALID INPUT", ex.Message, Theme.Orange, "OK"); }
        catch (DuplicateAccountException ex) { ThemedDialog.Show(this, "ACCOUNT EXISTS", ex.Message, Theme.Orange, "OK"); }
        catch (Exception ex)                 { ThemedDialog.Show(this, "SIGN UP ERROR", "Sign up failed: " + ex.Message, Theme.Orange, "OK"); }
        finally
        {
            Cursor = Cursors.Default;
            if (!IsDisposed) _btnSignUp.Enabled = true;
        }
    }
}