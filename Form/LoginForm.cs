using NitroRivals.Services;

namespace NitroRivals.Forms;

public class LoginForm : Form
{
    private readonly TextBox _txtUser;
    private readonly TextBox _txtPass;
    private readonly Button _btnTogglePass;
    private readonly Button _btnLogin;
    private readonly Panel _card;
    private readonly AuthService _auth = new();

    private bool _showPass;

    public LoginForm()
    {
        FormUi.Setup(this, "Nitro Rivals - Login", 480, 450);
        BackColor = Theme.Background;
        Theme.AddStripe(this);

        _card = new Panel
        {
            Size = new Size(480, 450),
            BackColor = Color.Transparent
        };
        Controls.Add(_card);

        // Title in two colours
        var h1 = FormUi.AddLabel(_card, "NITRO", 50, 24, 28f, true);
        h1.ForeColor = Theme.Cyan;
        var h2 = FormUi.AddLabel(_card, "RIVALS", 50 + h1.PreferredWidth + 6, 24, 28f, true);
        h2.ForeColor = Theme.Orange;
        var sub = FormUi.AddLabel(_card, "Race. Upgrade. Win.", 52, 80, 11.5f, muted: true);

        var lblUser = FormUi.AddLabel(_card, "Username", 50, 128, 11f);
        _txtUser = FormUi.AddTextBox(_card, 50, 156);
        _txtUser.Size = new Size(380, 32);
        _txtUser.Font = new Font(_txtUser.Font.FontFamily, 11f);
        _txtUser.BackColor = Theme.Panel;

        var lblPass = FormUi.AddLabel(_card, "Password", 50, 206, 11f);
        _txtPass = FormUi.AddTextBox(_card, 50, 234, password: true);
        _txtPass.Size = new Size(334, 32);
        _txtPass.Font = new Font(_txtPass.Font.FontFamily, 11f);
        _txtPass.BackColor = Theme.Panel;

        _btnTogglePass = new Button
        {
            Text = "👁",
            Location = new Point(390, 234),
            Size = new Size(40, 32),
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.Panel,
            ForeColor = Theme.Muted,
            TabStop = false,
            Cursor = Cursors.Hand
        };
        _btnTogglePass.FlatAppearance.BorderColor = Theme.Purple;
        _btnTogglePass.Click += (s, e) =>
        {
            _showPass = !_showPass;
            _txtPass.UseSystemPasswordChar = !_showPass;
            _txtPass.PasswordChar = _showPass ? '\0' : '*';
            _btnTogglePass.ForeColor = _showPass ? Theme.Lime : Theme.Muted;
        };
        _card.Controls.Add(_btnTogglePass);

        _btnLogin = FormUi.AddButton(_card, "LOGIN", 50, 300, 380, 48);
        _btnLogin.Font = new Font(_btnLogin.Font.FontFamily, 11.5f, FontStyle.Bold);
        Theme.StyleButton(_btnLogin, Theme.Cyan, Theme.Background, Theme.CyanHover);

        var link = FormUi.AddLink(_card, "New player? Create an account", 50, 370);
        link.Font = new Font(link.Font.FontFamily, 10.5f);
        link.LinkColor = Theme.Lime;
        link.VisitedLinkColor = Theme.Lime;
        link.ActiveLinkColor = Theme.Orange;

        AcceptButton = _btnLogin;
        _btnLogin.Click += OnLogin;
        link.LinkClicked += (s, e) =>
        {
            using var f = new SignUpForm();
            Hide();
            f.ShowDialog();
            Show();
        };

        Load += (_, _) => CenterCard();
        Resize += (_, _) => CenterCard();
        CenterCard();
    }

    private void CenterCard()
    {
        int x = Math.Max(0, (ClientSize.Width - _card.Width) / 2);
        int y = Math.Max(8, (ClientSize.Height - _card.Height) / 2);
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
        menu.FormClosed += (s, e) =>
        {
            Session.Clear();
            _showPass = false;
            _txtPass.UseSystemPasswordChar = true;
            _txtPass.PasswordChar = '*';
            _btnTogglePass.ForeColor = Theme.Muted;
            _txtPass.Clear();
            Show();
        };
        Hide();
        menu.Show();
    }
}