namespace NitroRivals.Services;

public static class GameSettings
{
    public const string ConnectionString =
        @"Server=(localdb)\MSSQLLocalDB;Database=NitroRivals;Integrated Security=true;TrustServerCertificate=true";

    /// <summary>true = OTP is shown in a MessageBox instead of being emailed.</summary>
    public static bool DevMode { get; set; } = false;

    // SMTP settings are read from appsettings.json (see EmailService).
}