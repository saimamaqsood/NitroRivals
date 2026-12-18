using System.Net;
using System.Net.Mail;
using System.Text.Json;

namespace NitroRivals.Services;

public static class EmailService
{
    private static JsonElement? _cfg;

    private static JsonElement LoadConfig()
    {
        if (_cfg.HasValue) return _cfg.Value;

        string path = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
        if (!File.Exists(path))
            throw new FileNotFoundException(
                "appsettings.json nahi mili. appsettings.example.json ki copy banayen, " +
                "naam appsettings.json rakhein aur apni Gmail aur App Password bharein.");

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        _cfg = doc.RootElement.GetProperty("Smtp").Clone();
        return _cfg.Value;
    }

    public static void SendOtp(string email, string otp)
    {
        // Testing mode: email nahi jati, sirf code screen par dikhta hai
        if (GameSettings.DevMode)
        {
            MessageBox.Show($"[DEV MODE] Verification code for {email}:\n\n{otp}",
                "Nitro Rivals", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var cfg = LoadConfig();
        string host = cfg.GetProperty("Host").GetString()!;
        int port = cfg.GetProperty("Port").GetInt32();
        string user = cfg.GetProperty("User").GetString()!;
        string pass = cfg.GetProperty("AppPassword").GetString()!;
        string fromName = cfg.GetProperty("FromName").GetString() ?? "Nitro Rivals";

        if (string.IsNullOrWhiteSpace(user) || string.IsNullOrWhiteSpace(pass))
            throw new InvalidOperationException("appsettings.json mein User ya AppPassword khali hai.");

        using var message = new MailMessage
        {
            From = new MailAddress(user, fromName),
            Subject = "Nitro Rivals - Your verification code",
            IsBodyHtml = true,
            Body = $@"<h2>Welcome to Nitro Rivals!</h2>
                      <p>Your verification code is:</p>
                      <h1 style='letter-spacing:6px'>{otp}</h1>
                      <p>This code expires in 5 minutes. Do not share it with anyone.</p>"
        };
        message.To.Add(email);

        using var client = new SmtpClient(host, port)
        {
            EnableSsl = true,
            Credentials = new NetworkCredential(user, pass.Replace(" ", "")),
            Timeout = 15000
        };

        client.Send(message);
    }
}