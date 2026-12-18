using System;
using System.Drawing;
using System.Windows.Forms;
using NitroRivals.Exceptions;
using NitroRivals.Services;

namespace NitroRivals.Forms;

public class OtpForm : Form
{
    private readonly int _playerId;
    private readonly string _email;
    private readonly TextBox _txtOtp;
    private readonly Button _btnVerify;
    private readonly Button _btnResend;
    private readonly Label _lblStatus;
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 1000 };
    private readonly AuthService _auth = new();
    private int _cooldown;

    private static readonly Color ErrorColor = Theme.Pink;
    private static readonly Color OkColor = Theme.Lime;

    public OtpForm(int playerId, string email)
    {
        _playerId = playerId;
        _email = email;

        FormUi.Setup(this, "Nitro Rivals - Verify Email", 440, 440);
        BackColor = Theme.Background;
        Theme.AddStripe(this);

        // Two-tone Header: » VERIFY EMAIL «
        var chevronLeft = FormUi.AddLabel(this, "»", 56, 24, 20f, true);
        chevronLeft.ForeColor = Theme.Cyan;

        var h1 = FormUi.AddLabel(this, "VERIFY", 82, 24, 20f, true);
        h1.ForeColor = Theme.Cyan;

        var h2 = FormUi.AddLabel(this, "EMAIL", 82 + h1.PreferredWidth + 4, 24, 20f, true);
        h2.ForeColor = Theme.Orange;

        var chevronRight = FormUi.AddLabel(this, "«", h2.Left + h2.PreferredWidth + 4, 24, 20f, true);
        chevronRight.ForeColor = Theme.Orange;

        // Rounded Card Container
        var card = FormUi.AddRoundedCard(
            this,
            x: 36,
            y: 74,
            width: 368,
            height: 326,
            radius: 14,
            fill: Theme.CardSurface,
            border: Color.FromArgb(45, 0, 212, 255));

        var lblPrompt = new Label
        {
            Text = "Enter the 6-digit verification code sent to",
            ForeColor = Theme.Muted,
            BackColor = Color.Transparent,
            Font = new Font("Segoe UI", 9.5f),
            AutoSize = false,
            Location = new Point(20, 20),
            Size = new Size(328, 20),
            TextAlign = ContentAlignment.MiddleCenter
        };
        card.Controls.Add(lblPrompt);

        var lblMail = new Label
        {
            Text = email,
            ForeColor = Theme.Lime,
            BackColor = Color.Transparent,
            Font = new Font("Segoe UI", 10f, FontStyle.Bold),
            AutoSize = false,
            Location = new Point(20, 42),
            Size = new Size(328, 22),
            TextAlign = ContentAlignment.MiddleCenter
        };
        card.Controls.Add(lblMail);

        // Rounded 6-Digit OTP Input
        _txtOtp = FormUi.AddRoundedTextBox(card, 24, 80, 320, height: 54, placeholder: "000000");
        _txtOtp.MaxLength = 6;
        _txtOtp.Font = new Font("Segoe UI", 20f, FontStyle.Bold);
        _txtOtp.TextAlign = HorizontalAlignment.Center;
        _txtOtp.Location = new Point(12, 9);

        // Digits only
        _txtOtp.KeyPress += (_, e) =>
        {
            if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar))
                e.Handled = true;
        };

        // Primary & Secondary Buttons
        _btnVerify = FormUi.AddButton(card, "VERIFY    [ENTER]", 24, 152, 320, height: 44);
        Theme.StyleButton(_btnVerify, Theme.Cyan, Theme.Background, Theme.CyanHover);
        _btnVerify.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold);

        _btnResend = FormUi.AddButton(card, "Resend code", 24, 210, 154, height: 40, primary: false);
        Theme.StyleButton(_btnResend, Theme.Purple, Theme.Text, Theme.PurpleHover);
        _btnResend.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);

        var btnLater = FormUi.AddButton(card, "Later  [ESC]", 190, 210, 154, height: 40, primary: false);
        Theme.StyleButton(btnLater, Theme.Panel, Theme.Text, Theme.OrangeHover);
        btnLater.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);

        // Status message (pink = error, lime = success)
        _lblStatus = new Label
        {
            Text = "",
            ForeColor = ErrorColor,
            BackColor = Color.Transparent,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            AutoSize = false,
            Location = new Point(24, 264),
            Size = new Size(320, 44),
            TextAlign = ContentAlignment.TopCenter
        };
        card.Controls.Add(_lblStatus);

        AcceptButton = _btnVerify;
        CancelButton = btnLater;

        _btnVerify.Click += OnVerify;
        _btnResend.Click += OnResend;
        btnLater.Click += (_, _) => Close();

        _timer.Tick += OnTimerTick;
        FormClosed += (_, _) => _timer.Dispose();

        StartCooldown(); // code was just sent, so resend waits 30s
    }

    private void OnVerify(object? sender, EventArgs e)
    {
        _lblStatus.Text = "";
        try
        {
            _auth.VerifyOtp(_playerId, _email, _txtOtp.Text.Trim());
            ThemedDialog.Show(
                this,
                "WELCOME TO THE GRID!",
                "Account verified. Engine's warm!\n+500 coins in your pocket and a starter car in your garage.\nGo make your rivals cry a little. You can log in now.",
                Theme.Lime);
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (OtpExpiredException ex) { ShowError(ex.Message); }
        catch (InvalidOtpException ex) { ShowError(ex.Message); }
        catch (ArgumentException ex)   { ShowError(ex.Message); }
        catch (Exception ex)           { ShowError("Verification failed: " + ex.Message); }
    }

    private void OnResend(object? sender, EventArgs e)
    {
        try
        {
            _auth.ResendOtp(_playerId, _email);

            // fresh code: unlock the form and clear old state
            _txtOtp.Enabled = true;
            _btnVerify.Enabled = true;
            _txtOtp.Clear();
            _txtOtp.Focus();

            _lblStatus.ForeColor = OkColor;
            _lblStatus.Text = "New code sent. Check your inbox.";
            StartCooldown();
        }
        catch (Exception ex)
        {
            ShowError("Could not resend the code: " + ex.Message);
        }
    }

    private void ShowError(string message)
    {
        _lblStatus.ForeColor = ErrorColor;
        _lblStatus.Text = message;

        // blocked or expired: only Resend makes sense now
        if (message.Contains("request a new", StringComparison.OrdinalIgnoreCase))
        {
            _txtOtp.Enabled = false;
            _btnVerify.Enabled = false;
        }
        else
        {
            _txtOtp.SelectAll();
            _txtOtp.Focus();
        }
    }

    private void SetResendActive(bool active)
    {
        _btnResend.Enabled = active;
        _btnResend.BackColor = active ? Theme.Purple : Theme.Panel;
        _btnResend.ForeColor = active ? Theme.Text : Theme.Muted;
    }

    private void StartCooldown()
    {
        _cooldown = 30;
        SetResendActive(false);
        _btnResend.Text = $"Resend in {_cooldown}s";
        _timer.Start();
    }

    private void OnTimerTick(object? sender, EventArgs e)
    {
        _cooldown--;
        if (_cooldown <= 0)
        {
            _timer.Stop();
            SetResendActive(true);
            _btnResend.Text = "Resend code";
        }
        else
        {
            _btnResend.Text = $"Resend in {_cooldown}s";
        }
    }
}
