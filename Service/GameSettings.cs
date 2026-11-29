namespace NitroRivals.Services;

public static class GameSettings
{
    public const string ConnectionString =
        @"Server=(localdb)\MSSQLLocalDB;Database=NitroRivals;Integrated Security=true;TrustServerCertificate=true";

    /// <summary>true = OTP is shown in a MessageBox instead of being emailed.</summary>
    public static bool DevMode { get; set; } = false;

    // SMTP (only used when DevMode = false). Use a Gmail App Password.
    public static string SmtpHost { get; set; } = "smtp.gmail.com";
    public static int    SmtpPort { get; set; } = 587;
    public static string SmtpUser { get; set; } = "YOUR_GMAIL@gmail.com";
    public static string SmtpPassword { get; set; } = "YOUR_16_CHAR_APP_PASSWORD";
    public static string SmtpFrom { get; set; } = "YOUR_GMAIL@gmail.com";
}
