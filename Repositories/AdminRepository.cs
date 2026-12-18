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
                (SELECT COUNT(*) FROM RaceResults WHERE PlayedAt >= CAST(SYSUTCDATETIME() AS DATE)) AS RacesToday,
                (SELECT COUNT(*) FROM RaceResults) AS TotalRaces,
                COALESCE((SELECT AVG(CASE WHEN Position = 1 THEN 100.0 ELSE 0.0 END)
                    FROM RaceResults WHERE Mode <> N'TimeTrial'), 0) AS WinRatePercent,
                COALESCE((SELECT TOP 1 v.VehicleName FROM RaceResults r JOIN Vehicles v ON v.VehicleId = r.VehicleId
                    GROUP BY v.VehicleId, v.VehicleName ORDER BY COUNT(*) DESC, v.VehicleId), N'No races') AS MostUsedCar,
                COALESCE((SELECT AVG(CASE WHEN CompletedRounds >= 3 THEN 100.0 ELSE 0.0 END)
                    FROM CupStandings), 0) AS CupCompletionPercent,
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
            SELECT TOP 14 CAST(PlayedAt AS DATE) AS Day, COUNT(*) AS Races
            FROM RaceResults GROUP BY CAST(PlayedAt AS DATE) ORDER BY Day DESC;");
    }

    public DataTable GetAvgTimeByTrack()
    {
        using var conn = DbHelper.GetConnection();
        conn.Open();
        using var cmd = new SqlCommand(@"
            SELECT
                t.TrackName,
                CAST(AVG(r.TimeMs / 1000.0) AS DECIMAL(10, 2)) AS AvgTimeSec
            FROM RaceResults r JOIN Tracks t ON t.TrackId = r.TrackId
            GROUP BY t.TrackId, t.TrackName
            ORDER BY t.TrackId;", conn);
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
                CAST(COALESCE(RequiredTierOrder, 1) * 2 AS INT) AS AiDifficulty,
                CAST(3 AS INT) AS TotalRaces,
                CAST(1 AS BIT) AS IsActive
            FROM ChampionshipCups
            ORDER BY CupId;", conn);
        using var adapter = new SqlDataAdapter(cmd);
        var dt = new DataTable();
        adapter.Fill(dt);
        return dt;
    }

    public void CreateCup(int adminId, string name, int tier,
        object? arg4 = null, object? arg5 = null, object? arg6 = null, object? arg7 = null)
    {
        int fee = arg4 is int i4 ? i4 : Convert.ToInt32(arg4 ?? 0);
        int prize = arg5 is int i5 ? i5 : Convert.ToInt32(arg5 ?? 500);

        using var conn = DbHelper.GetConnection();
        conn.Open();
        using var cmd = new SqlCommand(@"
            INSERT INTO ChampionshipCups (CupName, EntryFeeCoins, PrizeCoins, RequiredTierOrder, IsUnlockedByDefault)
            VALUES (@Name, @Fee, @Prize, @Tier, 1);", conn);
        cmd.Parameters.AddWithValue("@Name", name ?? string.Empty);
        cmd.Parameters.AddWithValue("@Fee", fee);
        cmd.Parameters.AddWithValue("@Prize", prize);
        cmd.Parameters.AddWithValue("@Tier", tier);
        cmd.ExecuteNonQuery();
    }

    public string DeleteCup(int cupId)
    {
        using var conn = DbHelper.GetConnection();
        conn.Open();
        using var cmd = new SqlCommand("DELETE FROM ChampionshipCups WHERE CupId = @CupId;", conn);
        cmd.Parameters.AddWithValue("@CupId", cupId);
        int rows = cmd.ExecuteNonQuery();
        return rows > 0 ? "Cup deleted successfully." : "Cup not found.";
    }
}
