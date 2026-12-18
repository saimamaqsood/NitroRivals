using System.Data;
using Microsoft.Data.SqlClient;
using NitroRivals.Services;

namespace NitroRivals.Repositories;

public class RaceRepository
{
    public int? GetTimeTrialBest(int playerId, int trackId)
    {
        object? result = DbHelper.ExecuteScalar(@"
            SELECT MIN(TimeMs) FROM RaceResults
            WHERE PlayerId = @PlayerId AND TrackId = @TrackId AND Mode = N'TimeTrial';",
            DbHelper.Param("@PlayerId", playerId), DbHelper.Param("@TrackId", trackId));
        return result is int best ? best : null;
    }

    public DataTable GetTracks()
    {
        using var conn = DbHelper.GetConnection();
        conn.Open();
        using var cmd = new SqlCommand(@"
            SELECT
                TrackId,
                TrackName,
                COALESCE(TrackLengthMeters, 1500) AS TrackLengthMeters,
                CAST(COALESCE(TrackLengthMeters, 1500) AS FLOAT) AS LengthMeters,
                CAST(GREATEST(4, COALESCE(TrackLengthMeters, 1500) / 180) AS INT) AS HurdleCount,
                COALESCE(DifficultyRating, 3) AS DifficultyRating,
                CAST(COALESCE(DifficultyRating, 3) AS INT) AS CornerCount,
                COALESCE(LapCount, 1) AS LapCount,
                CASE WHEN TrackName LIKE '%Coast%' THEN N'Coastal'
                     WHEN TrackName LIKE '%Speedway%' OR TrackName LIKE '%Desert%' THEN N'Desert'
                     ELSE N'City at night' END AS SurfaceType
            FROM Tracks
            ORDER BY TrackId;", conn);
        using var adapter = new SqlDataAdapter(cmd);
        var dt = new DataTable();
        adapter.Fill(dt);
        return dt;
    }

    public DataTable GetLevels(int playerId)
    {
        using var conn = DbHelper.GetConnection();
        conn.Open();
        using var cmd = new SqlCommand(@"
            WITH OrderedLevels AS (
                SELECT
                    ll.LevelId,
                    ll.LevelNumber,
                    ll.LevelTitle,
                    ll.CupId,
                    ll.RequiredTierId,
                    ll.TargetScore,
                    ll.RewardCoins,
                    LAG(ll.LevelId) OVER (ORDER BY ll.LevelNumber) AS PrevLevelId
                FROM LadderLevels ll
            ),
            RankedTracks AS (
                SELECT *, ROW_NUMBER() OVER (ORDER BY TrackId) AS TrackIndex,
                    COUNT(*) OVER () AS TrackCount
                FROM Tracks
            )
            SELECT
                ol.LevelId,
                ol.LevelNumber,
                COALESCE(ol.LevelTitle, N'Level ' + CAST(ol.LevelNumber AS NVARCHAR(10))) AS LevelTitle,
                dt.TrackId,
                dt.TrackName,
                CAST(dt.TrackLengthMeters AS FLOAT) AS LengthMeters,
                CAST(dt.DifficultyRating AS INT) AS CornerCount,
                CAST(LEAST(10, GREATEST(1, ol.LevelNumber + 1)) AS INT) AS AiDifficulty,
                COALESCE(ol.RewardCoins, 100) AS RewardCoins,
                COALESCE(plp.BestScore, 0) AS BestScore,
                CAST(plp.BestTimeMs / 1000.0 AS DECIMAL(9,2)) AS BestTimeSec,
                COALESCE(plp.StarsEarned, 0) AS StarsEarned,
                COALESCE(plp.IsCompleted, 0) AS TimesCompleted,
                CAST(CASE
                    WHEN ol.LevelNumber = 1 THEN 1
                    WHEN prev.IsCompleted = 1 OR plp.IsCompleted = 1 THEN 1
                    ELSE 0
                END AS BIT) AS IsUnlocked
            FROM OrderedLevels ol
            INNER JOIN RankedTracks dt ON dt.TrackIndex = (ol.LevelNumber - 1) % dt.TrackCount + 1
            LEFT JOIN PlayerLevelProgress plp
                ON plp.LevelId = ol.LevelId AND plp.PlayerId = @PlayerId
            LEFT JOIN PlayerLevelProgress prev
                ON prev.LevelId = ol.PrevLevelId AND prev.PlayerId = @PlayerId
            ORDER BY ol.LevelNumber;", conn);

        cmd.Parameters.AddWithValue("@PlayerId", playerId);
        using var adapter = new SqlDataAdapter(cmd);
        var dt = new DataTable();
        adapter.Fill(dt);
        dt.Columns.Add("HurdleCount", typeof(int));
        foreach (DataRow row in dt.Rows)
            row["HurdleCount"] = HurdleSpawner.CareerHurdleCount(row.Field<int>("LevelNumber"));
        return dt;
    }

    public DataRow SaveRaceResult(
        RaceRequest request, int playerId, int playerCarId, int position, double time, int coinsCollected = 0)
    {
        int elapsedMs = Math.Max(1, (int)Math.Round(time * 1000.0));
        DataTable rows = DbHelper.ExecuteTable("dbo.sp_SaveRaceResult",
            DbHelper.Param("@PlayerId", playerId),
            DbHelper.Param("@TrackId", request.TrackId),
            DbHelper.Param("@VehicleId", playerCarId),
            DbHelper.Param("@Mode", SqlDbType.NVarChar, request.Mode, 16),
            DbHelper.Param("@Position", position),
            DbHelper.Param("@TimeMs", elapsedMs),
            DbHelper.Param("@Collected", Math.Max(0, coinsCollected)),
            DbHelper.Param("@LevelId", SqlDbType.Int, request.LevelId),
            DbHelper.Param("@CupEntryId", SqlDbType.Int, request.CupEntryId),
            DbHelper.Param("@CupRound", SqlDbType.Int, request.RoundNumber));
        return rows.Rows[0];
    }

    public DataTable GetLeaderboard() => DbHelper.ExecuteTable(@"
        SELECT TOP 20 Position, RacerName, RankTier, RankPoints
        FROM dbo.vw_Leaderboard ORDER BY Position;");
}
