using NitroRivals.Forms;
using NitroRivals.Repositories;
using NitroRivals.Services;

namespace NitroRivals;

internal static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();

        try
        {
            if (args.Contains("--set-admin-password", StringComparer.Ordinal))
            {
                new AuthService().SetAdminPassword(Environment.GetEnvironmentVariable("NITRO_RIVALS_ADMIN_PASSWORD"));
                MessageBox.Show("Admin password saved.", "Nitro Rivals");
                return;
            }

            if (DbHelper.ExecuteScalar("SELECT OBJECT_ID(N'dbo.RaceResults', N'U');") is not int)
                throw new InvalidOperationException("Run Database/03_race_progress.sql on the game database.");
            if (DbHelper.ExecuteScalar("SELECT OBJECT_ID(N'dbo.vw_Leaderboard', N'V');") is not int)
                throw new InvalidOperationException("Run Database/04_proposal_features.sql on the game database.");
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "Nitro Rivals could not complete setup.\n\n" + ex.Message,
                "Nitro Rivals", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        Application.Run(new LoginForm());
    }
}
