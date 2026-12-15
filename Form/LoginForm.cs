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

    public LoginForm()
    {
        FormUi.Setup(this, "Nitro Rivals - Login", 380, 380);
        BackColor = Theme.Background;
        Theme.AddStripe(this);

        // Title in two colours
        var h1 = FormUi.AddLabel(this, "NITRO", 50, 25, 22f, true);
        h1.ForeColor = Theme.Cyan;
        var h2 = FormUi.AddLabel(this, "RIVALS", 50 + h1.PreferredWidth + 2, 25, 22f, true);
        h2.ForeColor = Theme.Orange;
        FormUi.AddLabel(this, "Race. Upgrade. Win.", 52, 70, 10f, muted: true);

        FormUi.AddLabel(this, "Username", 50, 115);
        _txtUser = FormUi.AddTextBox(this, 50, 140);
        _txtUser.BackColor = Theme.Panel;

        FormUi.AddLabel(this, "Password", 50, 180);
        _txtPass = FormUi.AddTextBox(this, 50, 205, password: true);
        _txtPass.Width = 240;
        _txtPass.BackColor = Theme.Panel;

        _btnTogglePass = new Button
        {
            Text = "👁",
            Location = new Point(296, 204),
            Size = new Size(34, 24),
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
            _txtPass.PasswordChar = _showPass ? '\0' : '●';
            _btnTogglePass.ForeColor = _showPass ? Theme.Lime : Theme.Muted;
        };
        Controls.Add(_btnTogglePass);

        _btnLogin = FormUi.AddButton(this, "LOGIN", 50, 255, 280);
        Theme.StyleButton(_btnLogin, Theme.Cyan, Theme.Background, Theme.CyanHover);

        var link = FormUi.AddLink(this, "New player? Create an account", 50, 310);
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
    }

    private void OnLogin(object? sender, EventArgs e)
    {
        if (_txtUser.Text.Trim() == "" || _txtPass.Text == "")
        {
            FormUi.Error("Please enter your username and password.");
            return;
        }

        try
        {
            LoginResult result = _auth.Login(_txtUser.Text, _txtPass.Text,
                out int playerId, out string email);

            switch (result)
            {
                case LoginResult.InvalidCredentials:
                    FormUi.Error("Incorrect username or password.");
                    break;

                case LoginResult.NotVerified:
                    FormUi.Info("Your account is not verified yet. Please enter the code sent to your email.");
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
            FormUi.Error("Could not log in: " + ex.Message);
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
            _txtPass.Clear();
            Show();
        };
        Hide();
        menu.Show();
    }
}