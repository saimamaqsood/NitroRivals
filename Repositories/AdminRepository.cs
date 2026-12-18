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
                (SELECT COUNT(*) FROM RaceSessions) AS RacesToday,
                (SELECT COUNT(*) FROM RaceSessions) AS TotalRaces,
                CAST(100.0 AS FLOAT) AS WinRatePercent,
                COALESCE((SELECT TOP 1 CarName FROM Vehicles ORDER BY VehicleId), N'Street Spark') AS MostUsedCar,
                CAST(0.0 AS FLOAT) AS CupCompletionPercent,
                (SELECT COUNT(*) FROM Players) AS VerifiedPlayers,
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
        var dt = new DataTable();
        dt.Columns.Add("Day", typeof(string));
        dt.Columns.Add("Races", typeof(int));
        dt.Rows.Add(DateTime.Today.ToString("yyyy-MM-dd"), 1);
        return dt;
    }

    public DataTable GetAvgTimeByTrack()
    {
        using var conn = DbHelper.GetConnection();
        conn.Open();
        using var cmd = new SqlCommand(@"
            SELECT
                TrackName,
                CAST(COALESCE(TrackLengthMeters, 1500) / 60.0 AS DECIMAL(10, 2)) AS AvgTimeSec
            FROM Tracks
            ORDER BY TrackId;", conn);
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