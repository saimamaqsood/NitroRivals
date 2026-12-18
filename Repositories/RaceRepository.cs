using System.Data;
using Microsoft.Data.SqlClient;
using NitroRivals.Services;

namespace NitroRivals.Repositories;

public class RaceRepository
{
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
                CAST(GREATEST(4, COALESCE(TrackLengthMeters, 1500) / 250) AS INT) AS HurdleCount,
                COALESCE(DifficultyRating, 3) AS DifficultyRating,
                CAST(COALESCE(DifficultyRating, 3) AS INT) AS CornerCount,
                COALESCE(LapCount, 1) AS LapCount,
                N'Asphalt' AS SurfaceType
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
            DefaultTrack AS (
                SELECT TOP 1
                    TrackId,
                    TrackName,
                    COALESCE(TrackLengthMeters, 1500) AS TrackLengthMeters,
                    COALESCE(DifficultyRating, 3) AS DifficultyRating
                FROM Tracks
                ORDER BY TrackId
            )
            SELECT
                ol.LevelId,
                ol.LevelNumber,
                COALESCE(ol.LevelTitle, N'Level ' + CAST(ol.LevelNumber AS NVARCHAR(10))) AS LevelTitle,
                dt.TrackId,
                dt.TrackName,
                CAST(dt.TrackLengthMeters AS FLOAT) AS LengthMeters,
                CAST(dt.DifficultyRating AS INT) AS CornerCount,
                CAST(GREATEST(4, dt.TrackLengthMeters / 250) AS INT) AS HurdleCount,
                CAST(LEAST(10, GREATEST(1, ol.LevelNumber + 1)) AS INT) AS AiDifficulty,
                COALESCE(ol.RewardCoins, 100) AS RewardCoins,
                CAST(COALESCE(ol.RewardCoins, 100) AS INT) AS RewardRankPts,
                COALESCE(plp.IsCompleted, 0) AS TimesCompleted,
                CAST(CASE
                    WHEN ol.LevelNumber = 1 THEN 1
                    WHEN prev.IsCompleted = 1 THEN 1
                    ELSE 0
                END AS BIT) AS IsUnlocked
            FROM OrderedLevels ol
            CROSS JOIN DefaultTrack dt
            LEFT JOIN PlayerLevelProgress plp
                ON plp.LevelId = ol.LevelId AND plp.PlayerId = @PlayerId
            LEFT JOIN PlayerLevelProgress prev
                ON prev.LevelId = ol.PrevLevelId AND prev.PlayerId = @PlayerId
            ORDER BY ol.LevelNumber;", conn);

        cmd.Parameters.AddWithValue("@PlayerId", playerId);
        using var adapter = new SqlDataAdapter(cmd);
        var dt = new DataTable();
        adapter.Fill(dt);
        return dt;
    }

    public DataRow SaveRaceResult(RaceRequest request, int playerId, int playerCarId, int position, double time, int coinsCollected = 0)
    {
        int rewardCoins = position == 1 ? 150 : position == 2 ? 100 : 60;
        int safeCollected = Math.Max(0, coinsCollected);
        int coinsEarned = rewardCoins + safeCollected;
        int pointsEarned = position == 1 ? 50 : position == 2 ? 30
            : (request.Mode == RaceModes.Cup && position > 3) ? 0 : 15;
        int newCoins = Session.Coins + coinsEarned;
        bool unlockedNext = false;

        int elapsedMs = Math.Max(1, (int)Math.Round(time * 1000.0));
        int scoreEarned = position == 1 ? 1000 : position == 2 ? 750 : position == 3 ? 500 : 250;
        byte starsEarned = (byte)(position == 1 ? 3 : position == 2 ? 2 : position == 3 ? 1 : 0);

        using var conn = DbHelper.GetConnection();
        conn.Open();
        using var tx = conn.BeginTransaction();

        try
        {
            using (var updateCoins = new SqlCommand(@"
                UPDATE Players
                SET Coins = COALESCE(Coins, 0) + @CoinsEarned
                WHERE PlayerId = @PlayerId;
                SELECT COALESCE(Coins, @NewCoins) FROM Players WHERE PlayerId = @PlayerId;", conn, tx))
            {
                updateCoins.Parameters.AddWithValue("@CoinsEarned", coinsEarned);
                updateCoins.Parameters.AddWithValue("@PlayerId", playerId);
                updateCoins.Parameters.AddWithValue("@NewCoins", newCoins);
                object? coinResult = updateCoins.ExecuteScalar();
                if (coinResult != null && coinResult != DBNull.Value)
                    newCoins = Convert.ToInt32(coinResult);
            }

            if (request.Mode == RaceModes.Cup && request.CupEntryId.HasValue)
            {
                using var addCupPoints = new SqlCommand(@"
                    UPDATE CupStandings
                    SET TotalPoints = COALESCE(TotalPoints, 0) + @PointsEarned,
                        RoundsPlayed = COALESCE(RoundsPlayed, 0) + 1,
                        UpdatedAt = SYSUTCDATETIME()
                    WHERE StandingId = @EntryId AND PlayerId = @PlayerId
                      AND COALESCE(IsFinished, 0) = 0;", conn, tx);
                addCupPoints.Parameters.AddWithValue("@PointsEarned", pointsEarned);
                addCupPoints.Parameters.AddWithValue("@EntryId", request.CupEntryId.Value);
                addCupPoints.Parameters.AddWithValue("@PlayerId", playerId);
                addCupPoints.ExecuteNonQuery();
            }

            if (request.Mode == RaceModes.Level && request.LevelId.HasValue)
            {
                bool completed = position <= 3;
                using var saveLevel = new SqlCommand(@"
                    IF EXISTS (SELECT 1 FROM PlayerLevelProgress WHERE PlayerId = @PlayerId AND LevelId = @LevelId)
                    BEGIN
                        UPDATE PlayerLevelProgress
                        SET BestTimeMs = CASE
                                WHEN BestTimeMs IS NULL OR @BestTimeMs < BestTimeMs THEN @BestTimeMs
                                ELSE BestTimeMs
                            END,
                            BestScore = CASE
                                WHEN BestScore IS NULL OR @BestScore > BestScore THEN @BestScore
                                ELSE BestScore
                            END,
                            StarsEarned = CASE
                                WHEN COALESCE(StarsEarned, 0) < @StarsEarned THEN @StarsEarned
                                ELSE COALESCE(StarsEarned, 0)
                            END,
                            IsCompleted = CASE WHEN IsCompleted = 1 OR @Completed = 1 THEN 1 ELSE 0 END
                        WHERE PlayerId = @PlayerId AND LevelId = @LevelId;
                    END
                    ELSE
                    BEGIN
                        INSERT INTO PlayerLevelProgress (PlayerId, LevelId, IsCompleted, BestTimeMs, BestScore, StarsEarned)
                        VALUES (@PlayerId, @LevelId, @Completed, @BestTimeMs, @BestScore, @StarsEarned);
                    END;", conn, tx);

                saveLevel.Parameters.AddWithValue("@PlayerId", playerId);
                saveLevel.Parameters.AddWithValue("@LevelId", request.LevelId.Value);
                saveLevel.Parameters.AddWithValue("@Completed", completed ? 1 : 0);
                saveLevel.Parameters.AddWithValue("@BestTimeMs", elapsedMs);
                saveLevel.Parameters.AddWithValue("@BestScore", scoreEarned);
                saveLevel.Parameters.AddWithValue("@StarsEarned", starsEarned);
                saveLevel.ExecuteNonQuery();
                unlockedNext = completed;
            }

            tx.Commit();
        }
        catch
        {
            tx.Rollback();
            throw;
        }

        var dt = new DataTable();
        dt.Columns.Add("NewCoins", typeof(int));
        dt.Columns.Add("CoinsEarned", typeof(int));
        dt.Columns.Add("PointsEarned", typeof(int));
        dt.Columns.Add("RankTier", typeof(string));
        dt.Columns.Add("UnlockedNextLevel", typeof(bool));

        dt.Rows.Add(newCoins, coinsEarned, pointsEarned, "Bronze", unlockedNext);
        return dt.Rows[0];
    }

    public DataTable GetLeaderboard()
    {
        using var conn = DbHelper.GetConnection();
        conn.Open();
        using var cmd = new SqlCommand(@"
            SELECT TOP 20
                PlayerId,
                COALESCE(Username, Email, N'Player ' + CAST(PlayerId AS NVARCHAR(10))) AS Player,
                COALESCE(Coins, 0) AS Coins
            FROM Players
            ORDER BY COALESCE(Coins, 0) DESC, PlayerId ASC;", conn);
        using var adapter = new SqlDataAdapter(cmd);
        var dt = new DataTable();
        adapter.Fill(dt);
        return dt;
    }
}