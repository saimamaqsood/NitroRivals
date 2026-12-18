using System.Data;
using Microsoft.Data.SqlClient;

namespace NitroRivals.Repositories;

public class AdminRepository
{
    public DataRow GetKpis()
    {
        using var conn = DbHelper.GetConnection();
        conn.Open();
        using var cmd = new SqlCommand(@"
            SELECT
                COALESCE((SELECT TotalRaces FROM dbo.vw_RacesPerDay WHERE RaceDate = CAST(SYSUTCDATETIME() AS DATE)), 0) AS RacesToday,
                COALESCE((SELECT SUM(TotalRaces) FROM dbo.vw_RacesPerDay), 0) AS TotalRaces,
                (SELECT WinRatePercent FROM dbo.vw_WinRate) AS WinRatePercent,
                COALESCE((SELECT TOP 1 VehicleName FROM dbo.vw_MostUsedCar ORDER BY RaceCount DESC, VehicleId), N'No races') AS MostUsedCar,
                (SELECT CupCompletionPercent FROM dbo.vw_CupCompletion) AS CupCompletionPercent,
                (SELECT COUNT(*) FROM Players WHERE IsVerified = 1) AS VerifiedPlayers,
                COALESCE((SELECT SUM(Coins) FROM Players), 0) AS CoinsInCirculation;", conn);
        using var adapter = new SqlDataAdapter(cmd);
        var dt = new DataTable();
        adapter.Fill(dt);

        if (dt.Rows.Count == 0)
        {
            dt.Columns.Add("RacesToday", typeof(int));
            dt.Columns.Add("TotalRaces", typeof(int));
            dt.Columns.Add("WinRatePercent", typeof(double));
            dt.Columns.Add("MostUsedCar", typeof(string));
            dt.Columns.Add("CupCompletionPercent", typeof(double));
            dt.Columns.Add("VerifiedPlayers", typeof(int));
            dt.Columns.Add("CoinsInCirculation", typeof(int));
            dt.Rows.Add(0, 0, 0.0, "Street Spark", 0.0, 0, 0);
        }

        return dt.Rows[0];
    }

    public DataTable GetRacesPerDay()
    {
        return DbHelper.ExecuteTable(@"
            SELECT RaceDate, TotalRaces FROM dbo.vw_RacesPerDay
            WHERE RaceDate >= DATEADD(DAY, -6, CAST(SYSUTCDATETIME() AS DATE))
            ORDER BY RaceDate DESC;");
    }

    public DataTable GetAvgTimeByTrack()
    {
        using var conn = DbHelper.GetConnection();
        conn.Open();
        using var cmd = new SqlCommand(@"
            SELECT TrackName, RaceCount, AvgTimeSec FROM dbo.vw_AvgTimeByTrack ORDER BY TrackId;", conn);
        using var adapter = new SqlDataAdapter(cmd);
        var dt = new DataTable();
        adapter.Fill(dt);
        return dt;
    }

    public DataTable GetAllCups()
    {
        using var conn = DbHelper.GetConnection();
        conn.Open();
        using var cmd = new SqlCommand(@"
            SELECT
                CupId,
                CupName,
                COALESCE(RequiredTierOrder, 1) AS TierLevel,
                COALESCE(EntryFeeCoins, 0) AS EntryFee,
                COALESCE(PrizeCoins, 0) AS PrizePool,
                AiDifficulty,
                TotalRounds AS TotalRaces,
                IsActive
            FROM ChampionshipCups
            ORDER BY CupId;", conn);
        using var adapter = new SqlDataAdapter(cmd);
        var dt = new DataTable();
        adapter.Fill(dt);
        return dt;
    }

    public void CreateCup(int adminId, string name, int tier, int fee, int prize, int difficulty, int rounds)
    {
        name = name.Trim();
        if (name.Length == 0 || name.Length > 80)
            throw new ArgumentException("Enter a cup name between 1 and 80 characters.");

        using var conn = DbHelper.GetConnection();
        conn.Open();
        using var cmd = new SqlCommand(@"
            IF NOT EXISTS (SELECT 1 FROM Admins WHERE AdminId = @AdminId)
                THROW 50042, 'An admin account is required.', 1;
            INSERT INTO ChampionshipCups
                (CupName, EntryFeeCoins, PrizeCoins, RequiredTierOrder, IsUnlockedByDefault, AiDifficulty, TotalRounds)
            VALUES (@Name, @Fee, @Prize, @Tier, 0, @Ai, @Rounds);", conn);
        cmd.Parameters.AddWithValue("@AdminId", adminId);
        cmd.Parameters.AddWithValue("@Name", name);
        cmd.Parameters.AddWithValue("@Fee", fee);
        cmd.Parameters.AddWithValue("@Prize", prize);
        cmd.Parameters.AddWithValue("@Tier", tier);
        cmd.Parameters.AddWithValue("@Ai", difficulty);
        cmd.Parameters.AddWithValue("@Rounds", rounds);
        cmd.ExecuteNonQuery();
    }

    public string RemoveCup(int adminId, int cupId)
    {
        using var conn = DbHelper.GetConnection();
        conn.Open();
        using var cmd = new SqlCommand(@"
            SET XACT_ABORT ON;
            IF NOT EXISTS (SELECT 1 FROM Admins WHERE AdminId = @AdminId)
                THROW 50042, 'An admin account is required.', 1;
            BEGIN TRANSACTION;
            DECLARE @Existing INT = (SELECT CupId FROM ChampionshipCups WITH (UPDLOCK, HOLDLOCK) WHERE CupId = @CupId);
            IF @Existing IS NULL THROW 50043, 'This cup was not found.', 1;
            DECLARE @Status NVARCHAR(12);
            IF EXISTS (SELECT 1 FROM CupStandings WHERE CupId = @CupId)
                OR EXISTS (SELECT 1 FROM LadderLevels WHERE CupId = @CupId)
            BEGIN
                UPDATE ChampionshipCups SET IsActive = 0 WHERE CupId = @CupId;
                SET @Status = N'Deactivated';
            END
            ELSE
            BEGIN
                DELETE FROM ChampionshipCups WHERE CupId = @CupId;
                SET @Status = N'Deleted';
            END;
            COMMIT TRANSACTION;
            SELECT @Status;", conn);
        cmd.Parameters.AddWithValue("@AdminId", adminId);
        cmd.Parameters.AddWithValue("@CupId", cupId);
        return (string)cmd.ExecuteScalar()!;
    }
}
