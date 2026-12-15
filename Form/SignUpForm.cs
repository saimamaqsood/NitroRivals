using NitroRivals.Exceptions;
using NitroRivals.Services;

namespace NitroRivals.Forms;

public class SignUpForm : Form
{
    private readonly TextBox _txtUser;
    private readonly TextBox _txtEmail;
    private readonly TextBox _txtPass;
    private readonly TextBox _txtConfirm;
    private readonly Button _btnTogglePass;
    private readonly Button _btnToggleConfirm;
    private readonly Button _btnSignUp;
    private readonly AuthService _auth = new();

    private bool _showPass;
    private bool _showConfirm;

    public SignUpForm()
    {
        FormUi.Setup(this, "Nitro Rivals - Sign Up", 380, 520);
        BackColor = Theme.Background;
        Theme.AddStripe(this);

        // Title in two colours
        var h1 = FormUi.AddLabel(this, "CREATE", 50, 20, 18f, true);
        h1.ForeColor = Theme.Cyan;
        var h2 = FormUi.AddLabel(this, "ACCOUNT", 50 + h1.PreferredWidth + 2, 20, 18f, true);
        h2.ForeColor = Theme.Orange;
        FormUi.AddLabel(this, "Internet is needed only for this step.", 50, 58, 9f, muted: true);

        FormUi.AddLabel(this, "Username", 50, 95);
        _txtUser = FormUi.AddTextBox(this, 50, 120);

        FormUi.AddLabel(this, "Email", 50, 160);
        _txtEmail = FormUi.AddTextBox(this, 50, 185);

        FormUi.AddLabel(this, "Password (min 6 characters)", 50, 225);
        _txtPass = FormUi.AddTextBox(this, 50, 250, password: true);
        _txtPass.Width = 240;

        var togglePass = CreateEyeButton(296, 249);
        togglePass.Click += (s, e) =>
        {
            _showPass = !_showPass;
            ApplyPasswordVisibility(_txtPass, togglePass, _showPass);
        };
        _btnTogglePass = togglePass;
        Controls.Add(_btnTogglePass);

        FormUi.AddLabel(this, "Confirm password", 50, 290);
        _txtConfirm = FormUi.AddTextBox(this, 50, 315, password: true);
        _txtConfirm.Width = 240;

        var toggleConfirm = CreateEyeButton(296, 314);
        toggleConfirm.Click += (s, e) =>
        {
            _showConfirm = !_showConfirm;
            ApplyPasswordVisibility(_txtConfirm, toggleConfirm, _showConfirm);
        };
        _btnToggleConfirm = toggleConfirm;
        Controls.Add(_btnToggleConfirm);

        _btnSignUp = FormUi.AddButton(this, "SIGN UP", 50, 375, 280);
        var btnBack = FormUi.AddButton(this, "Back to login", 50, 425, 280, primary: false);

        Theme.StyleButton(_btnSignUp, Theme.Cyan,   Theme.Background, Theme.CyanHover);
        Theme.StyleButton(btnBack,    Theme.Purple, Theme.Text,       Theme.PurpleHover);

        AcceptButton = _btnSignUp;
        _btnSignUp.Click += OnSignUp;
        btnBack.Click += (s, e) => Close();
    }

    private static Button CreateEyeButton(int x, int y)
    {
        var btn = new Button
        {
            Text = "👁",
            Location = new Point(x, y),
            Size = new Size(34, 24),
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.Panel,
            ForeColor = Theme.Muted,
            TabStop = false,
            Cursor = Cursors.Hand
        };
        btn.FlatAppearance.BorderColor = Theme.Purple;
        return btn;
    }

    private static void ApplyPasswordVisibility(TextBox box, Button btn, bool visible)
    {
        box.UseSystemPasswordChar = !visible;
        box.PasswordChar = visible ? '\0' : '●';
        btn.ForeColor = visible ? Theme.Lime : Theme.Muted;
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
        catch (ArgumentException ex)            { FormUi.Error(ex.Message); }
        catch (DuplicateAccountException ex)    { FormUi.Error(ex.Message); }
        catch (Exception ex)                    { FormUi.Error("Sign up failed: " + ex.Message); }
        finally
        {
            Cursor = Cursors.Default;
            if (!IsDisposed) _btnSignUp.Enabled = true;
        }
    }
}