using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using NitroRivals.Services;

namespace NitroRivals.Forms;

public class LoginForm : Form
{
    private readonly TextBox _txtUser;
    private readonly TextBox _txtPass;
    private readonly Panel _userBox;
    private readonly Panel _passBox;
    private readonly Button _btnTogglePass;
    private readonly Button _btnLogin;
    private readonly LinkLabel _linkCreateAccount;
    private readonly Panel _card;
    private readonly AuthService _auth = new();

    private bool _showPass;

    public LoginForm()
    {
        FormUi.Setup(this, "Nitro Rivals - Login", 480, 480);
        BackColor = Theme.Background;
        DoubleBuffered = true;
        Theme.AddStripe(this);

        _card = new Panel
        {
            Size = new Size(432, 424),
            BackColor = Color.Transparent
        };
        FormUi.EnableDoubleBuffer(_card);
        Controls.Add(_card);

        var sub = FormUi.AddLabel(_card, "RACE. UPGRADE. WIN.", 0, 74, 9.5f, muted: true);
        sub.AutoSize = false;
        sub.Size = new Size(_card.Width, 22);
        sub.TextAlign = ContentAlignment.MiddleCenter;
        sub.Font = new Font("Segoe UI Semibold", 9.5f);

        var lblUser = FormUi.AddLabel(_card, "Username", 32, 114, 10f, bold: true);
        lblUser.ForeColor = Theme.Text;

        _userBox = new Panel { Location = new Point(32, 140), Size = new Size(368, 46) };
        _txtUser = new TextBox();
        _userBox.Controls.Add(_txtUser);
        Theme.StyleInputContainer(_userBox, _txtUser, "Enter your username");
        _card.Controls.Add(_userBox);

        var lblPass = FormUi.AddLabel(_card, "Password", 32, 202, 10f, bold: true);
        lblPass.ForeColor = Theme.Text;

        _passBox = new Panel { Location = new Point(32, 228), Size = new Size(314, 46) };
        _txtPass = new TextBox();
        _passBox.Controls.Add(_txtPass);
        Theme.StyleInputContainer(_passBox, _txtPass, "Enter your password", isPassword: true);
        _card.Controls.Add(_passBox);

        _btnTogglePass = new Button
        {
            Location = new Point(354, 228),
            Size = new Size(46, 46),
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.FieldFill,
            ForeColor = Theme.Muted,
            TabStop = false,
            Cursor = Cursors.Hand
        };
        FormUi.EnableDoubleBuffer(_btnTogglePass);
        _btnTogglePass.FlatAppearance.BorderSize = 0;
        Theme.Round(_btnTogglePass, 8);
        _btnTogglePass.SizeChanged += (_, _) => { Theme.Round(_btnTogglePass, 8); _btnTogglePass.Invalidate(); };
        _btnTogglePass.Paint += OnTogglePassPaint;
        _btnTogglePass.Click += (_, _) => TogglePasswordVisibility();
        _card.Controls.Add(_btnTogglePass);

        _btnLogin = FormUi.AddButton(_card, "LOGIN", 32, 300, 368, 50);
        Theme.StyleGradientButton(
            _btnLogin,
            Theme.Cyan,
            Theme.TealGlow,
            Theme.Background,
            radius: 10,
            showChevron: true);

        _linkCreateAccount = FormUi.AddLink(_card, "New player? Create an account", 32, 372);
        _linkCreateAccount.Font = new Font("Segoe UI", 9.5f);
        _linkCreateAccount.LinkColor = Theme.Muted;
        _linkCreateAccount.VisitedLinkColor = Theme.Muted;
        _linkCreateAccount.ActiveLinkColor = Theme.Cyan;
        _linkCreateAccount.LinkBehavior = LinkBehavior.HoverUnderline;

        AcceptButton = _btnLogin;
        _btnLogin.Click += OnLogin;
        _linkCreateAccount.LinkClicked += (_, _) =>
        {
            using var f = new SignUpForm();
            Hide();
            f.ShowDialog();
            Show();
        };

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
        using (var border = new Pen(Theme.CardBorder, 1.2f))
            g.DrawPath(border, cardPath);

        var titleRect = new Rectangle(16, 18, _card.Width - 32, 54);
        Theme.DrawBrandWordmark(g, titleRect, 29f);
    }

    private void OnTogglePassPaint(object? sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Theme.FieldFill);

        var rect = new Rectangle(0, 0, _btnTogglePass.Width - 1, _btnTogglePass.Height - 1);
        using var path = Theme.CreateRoundPath(rect, 8);
        Color border = _showPass ? Theme.Cyan : Theme.FieldBorder;
        using (var pen = new Pen(border, _showPass ? 1.5f : 1f))
            g.DrawPath(pen, path);

        Color color = _showPass ? Theme.Cyan : Theme.Muted;
        using var penIcon = new Pen(color, 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round };

        int cx = _btnTogglePass.Width / 2;
        int cy = _btnTogglePass.Height / 2;

        using var eye = new GraphicsPath();
        eye.AddBezier(cx - 10, cy, cx - 4.5f, cy - 6, cx + 4.5f, cy - 6, cx + 10, cy);
        eye.AddBezier(cx + 10, cy, cx + 4.5f, cy + 6, cx - 4.5f, cy + 6, cx - 10, cy);
        g.DrawPath(penIcon, eye);

        using var pupil = new SolidBrush(color);
        g.FillEllipse(pupil, cx - 2.8f, cy - 2.8f, 5.6f, 5.6f);

        if (!_showPass)
        {
            using var mask = new Pen(Theme.FieldFill, 3f);
            g.DrawLine(mask, cx - 9, cy + 8, cx + 9, cy - 8);
            g.DrawLine(penIcon, cx - 9, cy + 8, cx + 9, cy - 8);
        }
    }

    private void TogglePasswordVisibility()
    {
        _showPass = !_showPass;
        _txtPass.UseSystemPasswordChar = !_showPass;
        _btnTogglePass.Invalidate();
        _passBox.Invalidate();
    }

    private void CenterCard()
    {
        int x = Math.Max(0, (ClientSize.Width - _card.Width) / 2);
        int y = Math.Max(12, (ClientSize.Height - _card.Height) / 2);
        _card.Location = new Point(x, y);
    }

    private void OnLogin(object? sender, EventArgs e)
    {
        if (_txtUser.Text.Trim() == "" || _txtPass.Text == "")
        {
            ThemedDialog.Show(this, "MISSING FIELDS",
                "Please enter your username and password.",
                Theme.Orange, "OK");
            return;
        }

        try
        {
            LoginResult result = _auth.Login(_txtUser.Text, _txtPass.Text,
                out int playerId, out string email);

            switch (result)
            {
                case LoginResult.InvalidCredentials:
                    ThemedDialog.Show(this, "LOGIN FAILED",
                        "Incorrect username or password.",
                        Theme.Orange, "TRY AGAIN");
                    break;

                case LoginResult.NotVerified:
                    ThemedDialog.Show(this, "VERIFY ACCOUNT",
                        "Your account is not verified yet. Please enter the code sent to your email.",
                        Theme.Cyan, "CONTINUE");
                    using (var otp = new OtpForm(playerId, email))
                    {
                        otp.ShowDialog(this);
                    }
                    break;

                case LoginResult.Success:
                    OpenMainMenu();
                    break;
            }
        }
        catch (Exception ex)
        {
            ThemedDialog.Show(this, "LOGIN ERROR",
                "Could not log in: " + ex.Message,
                Theme.Orange, "OK");
        }
    }

    private void OpenMainMenu()
    {
        var menu = new MainMenuForm();
        menu.FormClosed += (_, _) =>
        {
            Session.Clear();
            _showPass = false;
            _txtPass.UseSystemPasswordChar = true;
            _txtPass.Clear();
            _btnTogglePass.Invalidate();
            _userBox.Invalidate();
            _passBox.Invalidate();
            Show();
        };
        Hide();
        menu.Show();
    }
}