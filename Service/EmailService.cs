using System.Threading.Tasks;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace NitroRivals.Services;

public static class EmailService
{
    public static void SendOtp(string toEmail, string otp)
    {
        SendOtpAsync(toEmail, otp).GetAwaiter().GetResult();
    }

    public static async Task SendOtpAsync(string toEmail, string otp)
    {
        try
        {
            var message = new MimeMessage();
            message.From.Add(new MailboxAddress("Nitro Rivals", GameSettings.SmtpFrom.Trim()));
            message.To.Add(MailboxAddress.Parse(toEmail.Trim()));
            message.Subject = "Nitro Rivals - Email Verification OTP";
            message.Body = new TextPart("plain")
            {
                Text = $"Your 6-digit verification code is: {otp}\n\nThis code is valid for 5 minutes."
            };

            using var client = new SmtpClient();
            await client.ConnectAsync("smtp.gmail.com", 587, SecureSocketOptions.StartTls);
            await client.AuthenticateAsync(GameSettings.SmtpUser.Trim(), GameSettings.SmtpPassword.Trim());
            await client.SendAsync(message);
            await client.DisconnectAsync(true);
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"Mail send failed: {ex.Message}", ex);
        }
    }
}