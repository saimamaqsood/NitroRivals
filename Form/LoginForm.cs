using System.Drawing.Drawing2D;
using NitroRivals.Services;

namespace NitroRivals.Forms;

public class LoginForm : Form
{
    private readonly TextBox _txtUser;
    private readonly TextBox _txtPass;
    private readonly Button _btnTogglePass;
    private readonly Button _btnLogin;
    private readonly AuthService _auth = new();

    private bool _showPass;
    private bool _userFocused;
    private bool _passFocused;

    public LoginForm()
    {
        FormUi.Setup(this, "Nitro Rivals - Login", 440, 480);
        DoubleBuffered = true;
        BackColor = Theme.Background;
        Theme.AddStripe(this);

        // Centered Logo Header: » NITRO RIVALS «
        var chevronLeft = FormUi.AddLabel(this, "»", 58, 28, 22f, true);
        chevronLeft.ForeColor = Theme.Cyan;

        var h1 = FormUi.AddLabel(this, "NITRO", 84, 28, 22f, true);
        h1.ForeColor = Theme.Cyan;

        var h2 = FormUi.AddLabel(this, "RIVALS", 84 + h1.PreferredWidth + 4, 28, 22f, true);
        h2.ForeColor = Theme.Orange;

        var chevronRight = FormUi.AddLabel(this, "«", h2.Left + h2.PreferredWidth + 4, 28, 22f, true);
        chevronRight.ForeColor = Theme.Orange;

        var tagline = FormUi.AddLabel(this, "Race. Upgrade. Win.", 142, 72, 10.5f, muted: true);
        tagline.Font = new Font(tagline.Font, FontStyle.Italic);

        // Main Rounded Card Panel
        var card = new Panel
        {
            Location = new Point(36, 108),
            Size = new Size(368, 320),
            BackColor = Color.Transparent
        };
        card.Paint += (s, e) =>
        {
            DrawRoundedBox(e.Graphics, card.ClientRectangle, 14,
                Color.FromArgb(17, 28, 45),
                Color.FromArgb(45, 34, 211, 238));
        };
        Controls.Add(card);

        // Username Field
        var lblUser = FormUi.AddLabel(card, "👤  Username", 26, 24, 10f, true);
        lblUser.ForeColor = Color.White;

        var userBox = CreateInputWrapper(card, new Point(26, 50), new Size(316, 40), () => _userFocused);
        _txtUser = new TextBox
        {
            BorderStyle = BorderStyle.None,
            BackColor = Color.FromArgb(21, 36, 56),
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 10.5f),
            PlaceholderText = "Enter your username",
            Location = new Point(14, 10),
            Width = 288
        };
        _txtUser.Enter += (s, e) => { _userFocused = true; userBox.Invalidate(); };
        _txtUser.Leave += (s, e) => { _userFocused = false; userBox.Invalidate(); };
        userBox.Controls.Add(_txtUser);

        // Password Field
        var lblPass = FormUi.AddLabel(card, "🔒  Password", 26, 106, 10f, true);
        lblPass.ForeColor = Color.White;

        var passBox = CreateInputWrapper(card, new Point(26, 132), new Size(268, 40), () => _passFocused);
        _txtPass = new TextBox
        {
            BorderStyle = BorderStyle.None,
            BackColor = Color.FromArgb(21, 36, 56),
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 10.5f),
            PlaceholderText = "••••••••",
            UseSystemPasswordChar = true,
            PasswordChar = '●',
            Location = new Point(14, 10),
            Width = 240
        };
        _txtPass.Enter += (s, e) => { _passFocused = true; passBox.Invalidate(); };
        _txtPass.Leave += (s, e) => { _passFocused = false; passBox.Invalidate(); };
        passBox.Controls.Add(_txtPass);

        // Aligned Eye Toggle Button
        _btnTogglePass = new Button
        {
            Text = "👁",
            Location = new Point(300, 132),
            Size = new Size(42, 40),
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(21, 36, 56),
            ForeColor = Theme.Muted,
            Font = new Font("Segoe UI Emoji", 11f),
            TabStop = false,
            Cursor = Cursors.Hand
        };
        _btnTogglePass.FlatAppearance.BorderSize = 1;
        _btnTogglePass.FlatAppearance.BorderColor = Color.FromArgb(45, 68, 98);
        _btnTogglePass.Click += (s, e) =>
        {
            _showPass = !_showPass;
            _txtPass.UseSystemPasswordChar = !_showPass;
            _txtPass.PasswordChar = _showPass ? '\0' : '●';
            _btnTogglePass.ForeColor = _showPass ? Theme.Cyan : Theme.Muted;
            _btnTogglePass.FlatAppearance.BorderColor = _showPass
                ? Theme.Cyan
                : Color.FromArgb(45, 68, 98);
        };
        card.Controls.Add(_btnTogglePass);

        // Primary LOGIN Button with [ENTER] badge look
        _btnLogin = FormUi.AddButton(card, "LOGIN    [ENTER]", 26, 196, 316);
        _btnLogin.Height = 46;
        _btnLogin.Font = new Font("Segoe UI", 11f, FontStyle.Bold);
        Theme.StyleButton(_btnLogin, Theme.Cyan, Theme.Background, Theme.CyanHover);

        // Sign Up Link (clean cyan, underlines on hover)
        var link = FormUi.AddLink(card, "New player? Create an account", 26, 264);
        link.LinkColor = Theme.Cyan;
        link.VisitedLinkColor = Theme.Cyan;
        link.ActiveLinkColor = Theme.Orange;
        link.LinkBehavior = LinkBehavior.HoverUnderline;

        AcceptButton = _btnLogin;
        _btnLogin.Click += OnLogin;
        link.LinkClicked += (s, e) =>
        {
            using var f = new SignUpForm();
            Hide();
            f.ShowDialog();
            Show();
        };
    }

    private static Panel CreateInputWrapper(Control parent, Point location, Size size, Func<bool> isFocused)
    {
        var wrapper = new Panel
        {
            Location = location,
            Size = size,
            BackColor = Color.Transparent,
            Cursor = Cursors.IBeam
        };
        wrapper.Paint += (s, e) =>
        {
            Color border = isFocused() ? Theme.Cyan : Color.FromArgb(45, 68, 98);
            DrawRoundedBox(e.Graphics, wrapper.ClientRectangle, 8, Color.FromArgb(21, 36, 56), border);
        };
        wrapper.Click += (s, e) =>
        {
            if (wrapper.Controls.Count > 0)
                wrapper.Controls[0].Focus();
        };
        parent.Controls.Add(wrapper);
        return wrapper;
    }

    private static void DrawRoundedBox(Graphics g, Rectangle bounds, int radius, Color fill, Color border)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(bounds.X, bounds.Y, bounds.Width - 1, bounds.Height - 1);
        int d = radius * 2;
        using var path = new GraphicsPath();
        path.AddArc(rect.X, rect.Y, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure();

        using var brush = new SolidBrush(fill);
        using var pen = new Pen(border, 1.2f);
        g.FillPath(brush, path);
        g.DrawPath(pen, path);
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
        menu.FormClosed += (s, e) =>
        {
            Session.Clear();
            _showPass = false;
            _txtPass.UseSystemPasswordChar = true;
            _txtPass.PasswordChar = '●';
            _btnTogglePass.ForeColor = Theme.Muted;
            _btnTogglePass.FlatAppearance.BorderColor = Color.FromArgb(45, 68, 98);
            _txtPass.Clear();
            Show();
        };
        Hide();
        menu.Show();
    }
}
