using System;
using System.Drawing;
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
    private readonly Button _btnTogglePass;
    private readonly Button _btnToggleConfirm;
    private readonly Button _btnSignUp;
    private readonly AuthService _auth = new();

    private bool _showPass;
    private bool _showConfirm;

    public SignUpForm()
    {
        FormUi.Setup(this, "Nitro Rivals - Sign Up", 440, 610);
        BackColor = Theme.Background;
        Theme.AddStripe(this);

        // Two-tone Header: » CREATE ACCOUNT «
        var chevronLeft = FormUi.AddLabel(this, "»", 48, 24, 20f, true);
        chevronLeft.ForeColor = Theme.Cyan;

        var h1 = FormUi.AddLabel(this, "CREATE", 74, 24, 20f, true);
        h1.ForeColor = Theme.Cyan;

        var h2 = FormUi.AddLabel(this, "ACCOUNT", 74 + h1.PreferredWidth + 4, 24, 20f, true);
        h2.ForeColor = Theme.Orange;

        var chevronRight = FormUi.AddLabel(this, "«", h2.Left + h2.PreferredWidth + 4, 24, 20f, true);
        chevronRight.ForeColor = Theme.Orange;

        var subtitle = FormUi.AddLabel(this, "Internet is needed only for this step.", 104, 64, 9.5f, muted: true);
        subtitle.Font = new Font(subtitle.Font, FontStyle.Italic);

        // Rounded Card Container
        var card = FormUi.AddRoundedCard(
            this,
            x: 36,
            y: 96,
            width: 368,
            height: 478,
            radius: 14,
            fill: Theme.CardSurface,
            border: Color.FromArgb(45, 0, 212, 255));

        // Username
        var lblUser = FormUi.AddLabel(card, "👤  Username", 24, 20, 10f, bold: true);
        lblUser.ForeColor = Theme.Text;
        _txtUser = FormUi.AddRoundedTextBox(card, 24, 46, 320, height: 38, placeholder: "Choose a driver username");

        // Email
        var lblEmail = FormUi.AddLabel(card, "✉  Email", 24, 98, 10f, bold: true);
        lblEmail.ForeColor = Theme.Text;
        _txtEmail = FormUi.AddRoundedTextBox(card, 24, 124, 320, height: 38, placeholder: "you@example.com");

        // Password
        var lblPass = FormUi.AddLabel(card, "🔒  Password (min 6 characters)", 24, 176, 10f, bold: true);
        lblPass.ForeColor = Theme.Text;
        _txtPass = FormUi.AddRoundedTextBox(card, 24, 202, 270, height: 38, password: true, placeholder: "••••••••");
        _txtPass.PasswordChar = '●';

        _btnTogglePass = CreateEyeButton(302, 202);
        _btnTogglePass.Click += (_, _) =>
        {
            _showPass = !_showPass;
            ApplyPasswordVisibility(_txtPass, _btnTogglePass, _showPass);
        };
        card.Controls.Add(_btnTogglePass);

        // Confirm Password
        var lblConfirm = FormUi.AddLabel(card, "🔒  Confirm Password", 24, 254, 10f, bold: true);
        lblConfirm.ForeColor = Theme.Text;
        _txtConfirm = FormUi.AddRoundedTextBox(card, 24, 280, 270, height: 38, password: true, placeholder: "••••••••");
        _txtConfirm.PasswordChar = '●';

        _btnToggleConfirm = CreateEyeButton(302, 280);
        _btnToggleConfirm.Click += (_, _) =>
        {
            _showConfirm = !_showConfirm;
            ApplyPasswordVisibility(_txtConfirm, _btnToggleConfirm, _showConfirm);
        };
        card.Controls.Add(_btnToggleConfirm);

        // Primary & Secondary Buttons
        _btnSignUp = FormUi.AddButton(card, "SIGN UP    [ENTER]", 24, 344, 320, height: 44);
        Theme.StyleButton(_btnSignUp, Theme.Cyan, Theme.Background, Theme.CyanHover);
        _btnSignUp.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold);

        var btnBack = FormUi.AddButton(card, "BACK TO LOGIN    [ESC]", 24, 402, 320, height: 40, primary: false);
        Theme.StyleButton(btnBack, Theme.Panel, Theme.Text, Theme.PurpleHover);
        btnBack.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);

        AcceptButton = _btnSignUp;
        CancelButton = btnBack;

        _btnSignUp.Click += OnSignUp;
        btnBack.Click += (_, _) => Close();
    }

    private static Button CreateEyeButton(int x, int y)
    {
        var btn = new Button
        {
            Text = "👁",
            Location = new Point(x, y),
            Size = new Size(42, 38),
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.Panel,
            ForeColor = Theme.Muted,
            Font = new Font("Segoe UI Emoji", 10.5f),
            TabStop = false,
            Cursor = Cursors.Hand
        };
        btn.FlatAppearance.BorderSize = 1;
        btn.FlatAppearance.BorderColor = Theme.FieldBorder;
        Theme.Round(btn, 8);
        return btn;
    }

    private static void ApplyPasswordVisibility(TextBox box, Button btn, bool visible)
    {
        box.UseSystemPasswordChar = !visible;
        box.PasswordChar = visible ? '\0' : '●';
        btn.ForeColor = visible ? Theme.Cyan : Theme.Muted;
        btn.FlatAppearance.BorderColor = visible ? Theme.Cyan : Theme.FieldBorder;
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
        catch (ArgumentException ex)         { FormUi.Error(ex.Message); }
        catch (DuplicateAccountException ex) { FormUi.Error(ex.Message); }
        catch (Exception ex)                 { FormUi.Error("Sign up failed: " + ex.Message); }
        finally
        {
            Cursor = Cursors.Default;
            if (!IsDisposed) _btnSignUp.Enabled = true;
        }
    }
}
