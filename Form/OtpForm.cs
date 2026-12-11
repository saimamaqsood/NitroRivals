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

    private static readonly Color ErrorColor = Color.FromArgb(255, 80, 80);
    private static readonly Color OkColor = Color.FromArgb(90, 210, 120);

    public OtpForm(int playerId, string email)
    {
        _playerId = playerId;
        _email = email;

        FormUi.Setup(this, "Nitro Rivals - Verify Email", 380, 360);

        FormUi.AddLabel(this, "VERIFY EMAIL", 50, 20, 18f, true);
        FormUi.AddLabel(this, $"Enter the 6-digit code sent to\n{email}", 50, 62, 9.5f, muted: true);

        _txtOtp = FormUi.AddTextBox(this, 50, 120, 280);
        _txtOtp.MaxLength = 6;
        _txtOtp.Font = new Font("Segoe UI", 16f);
        _txtOtp.TextAlign = HorizontalAlignment.Center;
        // digits only
        _txtOtp.KeyPress += (s, e) =>
        {
            if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar)) e.Handled = true;
        };

        _btnVerify = FormUi.AddButton(this, "VERIFY", 50, 175, 280);
        _btnResend = FormUi.AddButton(this, "Resend code", 50, 225, 135, primary: false);
        var btnLater = FormUi.AddButton(this, "Later", 195, 225, 135, primary: false);

        // Status message (red = error, green = success)
        _lblStatus = new Label
        {
            Text = "",
            ForeColor = ErrorColor,
            BackColor = Color.Transparent,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            AutoSize = false,
            Location = new Point(50, 275),
            Size = new Size(280, 40),
            TextAlign = ContentAlignment.TopCenter
        };
        Controls.Add(_lblStatus);

        AcceptButton = _btnVerify;
        _btnVerify.Click += OnVerify;
        _btnResend.Click += OnResend;
        btnLater.Click += (s, e) => Close();

        _timer.Tick += OnTimerTick;
        FormClosed += (s, e) => _timer.Dispose();

        StartCooldown(); // code was just sent, so resend waits 30s
    }

    private void OnVerify(object? sender, EventArgs e)
    {
        _lblStatus.Text = "";
        try
        {
            _auth.VerifyOtp(_playerId, _email, _txtOtp.Text.Trim());
            FormUi.Info("Account verified!\nYou received 500 coins and a starter car.\nYou can log in now.");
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

    private void StartCooldown()
    {
        _cooldown = 30;
        _btnResend.Enabled = false;
        _btnResend.Text = $"Resend in {_cooldown}s";
        _timer.Start();
    }

    private void OnTimerTick(object? sender, EventArgs e)
    {
        _cooldown--;
        if (_cooldown <= 0)
        {
            _timer.Stop();
            _btnResend.Enabled = true;
            _btnResend.Text = "Resend code";
        }
        else
        {
            _btnResend.Text = $"Resend in {_cooldown}s";
        }
    }
}