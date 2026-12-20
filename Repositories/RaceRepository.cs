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
                CAST(GREATEST(4, dt.TrackLengthMeters / 180 + ol.LevelNumber - 1) AS INT) AS HurdleCount,
                CAST(LEAST(10, GREATEST(1, ol.LevelNumber + 1)) AS INT) AS AiDifficulty,
                COALESCE(ol.RewardCoins, 100) AS RewardCoins,
                ol.TargetScore,
                CAST(plp.BestTimeMs / 1000.0 AS DECIMAL(9,2)) AS BestTimeSec,
                COALESCE(plp.StarsEarned, 0) AS StarsEarned,
                COALESCE(plp.IsCompleted, 0) AS TimesCompleted,
                CAST(CASE
                    WHEN ol.LevelNumber = 1 THEN 1
                    WHEN prev.IsCompleted = 1 THEN 1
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
        return dt;
    }
        public DataRow SaveRaceResult(
        RaceRequest request, int playerId, int playerCarId, int position, double time, int coinsCollected = 0)
    {
        int elapsedMs = Math.Max(1, (int)Math.Round(time * 1000.0));
        int score = 0;
        int target = 0;
        int points = position switch { 1 => 50, 2 => 30, _ => 15 };
        bool isTrial = request.Mode == RaceModes.TimeTrial;
        bool isCup = request.Mode == RaceModes.Cup;
        bool isLevel = request.Mode == RaceModes.Level;
        int rankPoints = isTrial || isCup || isLevel ? 0 : points;
        int cupPoints = isCup ? CupRepository.PointsForPosition(position) : 0;
        int coins = Math.Max(0, coinsCollected);
        int reward = isTrial ? 60 : position switch { 1 => 150, 2 => 100, _ => 60 };
        int levelReward = 0;
        int cupPrize = 0;
        bool cupCompleted = false;
        bool unlockedNext = false;

        using var conn = DbHelper.GetConnection();
        conn.Open();
        using var tx = conn.BeginTransaction();

        using (var player = Command("SELECT PlayerId FROM Players WITH (UPDLOCK) WHERE PlayerId = @PlayerId"))
        {
            if (player.ExecuteScalar() is null)
                throw new InvalidOperationException("Your player profile could not be found.");
        }

        if (isCup)
        {
            int round = request.RoundNumber ?? 0;
            if (request.CupEntryId is not int entryId)
                throw new InvalidOperationException("This cup round could not be identified.");

            int totalRounds;
            using (var roundCmd = Command(@"
                SELECT COALESCE(c.TotalRounds, 3)
                FROM CupStandings cs
                JOIN ChampionshipCups c ON c.CupId = cs.CupId
                WHERE cs.StandingId = @Entry AND cs.PlayerId = @PlayerId;"))
            {
                roundCmd.Parameters.AddWithValue("@Entry", entryId);
                object? value = roundCmd.ExecuteScalar();
                if (value == null || value == DBNull.Value)
                    throw new InvalidOperationException("This cup entry could not be found.");
                totalRounds = Convert.ToInt32(value);
            }
            if (round < 1 || round > totalRounds)
                throw new InvalidOperationException("This cup round could not be identified.");

            using var cup = Command(@"
                DECLARE @CupOut TABLE (IsChampion BIT, PrizeCoins INT);

                UPDATE cs SET CompletedRounds = @Round,
                    TotalPoints = CASE WHEN @Round = 1 THEN @Points ELSE cs.TotalPoints + @Points END,
                    IsChampion = CASE WHEN @Round = @RoundCount
                        AND cs.TotalPoints + @Points >= @ChampionPoints THEN 1 ELSE 0 END,
                    IsFinished = CASE WHEN @Round = @RoundCount THEN 1 ELSE cs.IsFinished END,
                    FinalRank = CASE WHEN @Round = @RoundCount THEN @Position ELSE cs.FinalRank END,
                    RoundsPlayed = @Round,
                    UpdatedAt = SYSUTCDATETIME()
                OUTPUT inserted.IsChampion, c.PrizeCoins INTO @CupOut (IsChampion, PrizeCoins)
                FROM CupStandings cs
                JOIN ChampionshipCups c ON c.CupId = cs.CupId
                WHERE cs.StandingId = @Entry AND cs.PlayerId = @PlayerId
                    AND cs.CompletedRounds = @Round - 1 AND cs.IsChampion = 0;

                SELECT IsChampion, PrizeCoins FROM @CupOut;");
            cup.Parameters.AddWithValue("@Entry", entryId);
            cup.Parameters.AddWithValue("@Round", round);
            cup.Parameters.AddWithValue("@Points", cupPoints);
            cup.Parameters.AddWithValue("@Position", position);
            cup.Parameters.AddWithValue("@RoundCount", totalRounds);
            cup.Parameters.AddWithValue("@ChampionPoints", CupRepository.ChampionTarget(totalRounds));
            using var result = cup.ExecuteReader();
            if (!result.Read())
                throw new InvalidOperationException("This cup round has already been recorded or is out of order.");
            cupCompleted = round == totalRounds;
            cupPrize = result.GetBoolean(0) ? result.GetInt32(1) : 0;
        }

        if (isLevel && request.LevelId is int levelId)
        {
            byte stars = (byte)Math.Clamp(4 - position, 0, 3);

            using var level = Command(@"
                DECLARE @TargetScore INT, @Reward INT, @LevelNumber INT, @WasCompleted BIT = 0;
                SELECT @TargetScore = TargetScore, @Reward = RewardCoins, @LevelNumber = LevelNumber
                FROM LadderLevels WHERE LevelId = @Level;
                IF @TargetScore IS NULL THROW 50030, 'Level no longer exists.', 1;

                DECLARE @Score INT = CAST(@TargetScore * CASE @Position
                    WHEN 1 THEN 1.0 WHEN 2 THEN 0.8 WHEN 3 THEN 0.55 ELSE 0.25 END AS INT) + @Collected * 5;
                DECLARE @Passed BIT = CASE WHEN @Score >= @TargetScore THEN 1 ELSE 0 END;
                SELECT @WasCompleted = IsCompleted FROM PlayerLevelProgress
                WHERE PlayerId = @PlayerId AND LevelId = @Level;

                UPDATE PlayerLevelProgress
                SET BestTimeMs = CASE WHEN BestTimeMs IS NULL OR @Time < BestTimeMs THEN @Time ELSE BestTimeMs END,
                    BestScore = GREATEST(BestScore, @Score),
                    StarsEarned = GREATEST(StarsEarned, @Stars),
                    IsCompleted = CASE WHEN @Passed = 1 THEN 1 ELSE IsCompleted END
                WHERE PlayerId = @PlayerId AND LevelId = @Level;

                IF @@ROWCOUNT = 0
                    INSERT INTO PlayerLevelProgress (PlayerId, LevelId, IsCompleted, BestTimeMs, BestScore, StarsEarned)
                    VALUES (@PlayerId, @Level, @Passed, @Time, @Score, @Stars);

                SELECT CASE WHEN @Passed = 1 AND @WasCompleted = 0 THEN @Reward ELSE 0 END,
                       CAST(CASE WHEN @Passed = 1 AND @WasCompleted = 0
                           AND EXISTS (SELECT 1 FROM LadderLevels WHERE LevelNumber > @LevelNumber)
                           THEN 1 ELSE 0 END AS BIT), @Score, @TargetScore;");
            level.Parameters.AddWithValue("@Level", levelId);
            level.Parameters.AddWithValue("@Position", position);
            level.Parameters.AddWithValue("@Collected", coins);
            level.Parameters.AddWithValue("@Time", elapsedMs);
            level.Parameters.AddWithValue("@Stars", stars);
            using var result = level.ExecuteReader();
            if (result.Read())
            {
                levelReward = result.GetInt32(0);
                unlockedNext = result.GetBoolean(1);
                score = result.GetInt32(2);
                target = result.GetInt32(3);
            }
        }

        int earned = reward + coins + levelReward + cupPrize;
        string rankTier;
        int balance;
        using (var totals = Command(@"
            DECLARE @SavedTotals TABLE (NewCoins INT, TierName NVARCHAR(100));

            UPDATE p SET Coins = p.Coins + @Coins, NitroPoints = p.NitroPoints + @Points,
                CurrentTierId = COALESCE(t.TierId, p.CurrentTierId)
            OUTPUT inserted.Coins, COALESCE(t.TierName, N'Rookie') INTO @SavedTotals (NewCoins, TierName)
            FROM Players p
            OUTER APPLY (SELECT TOP 1 TierId, TierName FROM Tiers
                WHERE MinPoints <= p.NitroPoints + @Points ORDER BY MinPoints DESC, TierOrder DESC) t
            WHERE p.PlayerId = @PlayerId;

            SELECT NewCoins, TierName FROM @SavedTotals;"))
        {
            totals.Parameters.AddWithValue("@Coins", earned);
            totals.Parameters.AddWithValue("@Points", rankPoints);
            using var result = totals.ExecuteReader();
            result.Read();
            balance = result.GetInt32(0);
            rankTier = result.GetString(1);
        }

        int? previousBest = null;
        if (isTrial)
        {
            using var best = Command(@"SELECT MIN(TimeMs) FROM RaceResults
                WHERE PlayerId = @PlayerId AND TrackId = @Track AND Mode = N'TimeTrial';");
            best.Parameters.AddWithValue("@Track", request.TrackId);
            previousBest = best.ExecuteScalar() as int?;
        }

        // FIX: save LevelId, CupEntryId and CupRound so the row passes CK_RaceResults_EventDetails.
        using (var history = Command(@"
            INSERT INTO RaceResults (PlayerId, TrackId, VehicleId, Mode, Position, TimeMs, CoinsEarned, LevelId, CupEntryId, CupRound)
            VALUES (@PlayerId, @Track, @Vehicle, @Mode, @Position, @Time, @Coins, @LevelId, @CupEntryId, @CupRound);"))
        {
            history.Parameters.AddWithValue("@Track", request.TrackId);
            history.Parameters.AddWithValue("@Vehicle", playerCarId);
            history.Parameters.AddWithValue("@Mode", request.Mode);
            history.Parameters.AddWithValue("@Position", position);
            history.Parameters.AddWithValue("@Time", elapsedMs);
            history.Parameters.AddWithValue("@Coins", earned);
            history.Parameters.AddWithValue("@LevelId", isLevel ? (object?)request.LevelId ?? DBNull.Value : DBNull.Value);
            history.Parameters.AddWithValue("@CupEntryId", isCup ? (object?)request.CupEntryId ?? DBNull.Value : DBNull.Value);
            history.Parameters.AddWithValue("@CupRound", isCup ? (object?)request.RoundNumber ?? DBNull.Value : DBNull.Value);
            history.ExecuteNonQuery();
        }

        tx.Commit();

        var dt = new DataTable();
        dt.Columns.Add("NewCoins", typeof(int));
        dt.Columns.Add("CoinsEarned", typeof(int));
        dt.Columns.Add("FinishReward", typeof(int));
        dt.Columns.Add("LevelReward", typeof(int));
        dt.Columns.Add("CupPrize", typeof(int));
        dt.Columns.Add("CupCompleted", typeof(bool));
        dt.Columns.Add("PointsEarned", typeof(int));
        dt.Columns.Add("RankTier", typeof(string));
        dt.Columns.Add("UnlockedNextLevel", typeof(bool));
        dt.Columns.Add("Score", typeof(int));
        dt.Columns.Add("TargetScore", typeof(int));
        dt.Columns.Add("BestTimeMs", typeof(int));
        dt.Columns.Add("PersonalRecord", typeof(bool));
        dt.Rows.Add(balance, earned, reward, levelReward, cupPrize, cupCompleted, isCup ? cupPoints : rankPoints,
            rankTier, unlockedNext, score, target,
            isTrial ? Math.Min(previousBest ?? elapsedMs, elapsedMs) : DBNull.Value,
            isTrial && (!previousBest.HasValue || elapsedMs < previousBest.Value));
        return dt.Rows[0];

        SqlCommand Command(string sql)
        {
            var command = new SqlCommand(sql, conn, tx);
            command.Parameters.AddWithValue("@PlayerId", playerId);
            return command;
        }
    }

    public DataTable GetLeaderboard()
    {
        return DbHelper.ExecuteTable(@"
            SELECT TOP 20
                ROW_NUMBER() OVER (ORDER BY p.NitroPoints DESC, p.PlayerId) AS Position,
                CASE WHEN CHARINDEX('@', p.Username) > 0 OR LEN(TRIM(p.Username)) = 0
                     THEN CONCAT(N'Racer ', ROW_NUMBER() OVER (ORDER BY p.NitroPoints DESC, p.PlayerId))
                     ELSE p.Username END AS RacerName,
                COALESCE(t.TierName, N'Rookie') AS RankTier,
                p.NitroPoints AS RankPoints
            FROM Players p
            OUTER APPLY (SELECT TOP 1 TierName FROM Tiers
                WHERE MinPoints <= p.NitroPoints ORDER BY MinPoints DESC, TierOrder DESC) t
            WHERE p.IsVerified = 1
            ORDER BY p.NitroPoints DESC, p.PlayerId;");
    }
}