using System.Data;
using Microsoft.Data.SqlClient;

namespace NitroRivals.Repositories;

public class CupRepository
{
    private const int RoundsPerCup = 3;
    private const int MaxPointsPerRound = 50;   // 1st place = 50 points

    public DataTable GetCups(int playerId)
    {
        using var conn = DbHelper.GetConnection();
        conn.Open();

        using var cmd = new SqlCommand(@"
            SELECT
                c.CupId,
                cs.StandingId                                        AS EntryId,
                CAST(COALESCE(cs.RoundsPlayed, 0) + 1 AS INT)        AS CurrentRound,
                c.CupName,
                COALESCE(c.RequiredTierOrder, 1)                     AS TierLevel,
                COALESCE(c.EntryFeeCoins, 0)                         AS EntryFee,
                COALESCE(c.PrizeCoins, 0)                            AS PrizePool,
                CAST(COALESCE(c.RequiredTierOrder, 1) * 2 AS INT)    AS AiDifficulty,
                CAST(@Rounds AS INT)                                 AS TotalRaces,
                COALESCE(cs.TotalPoints, 0)                          AS TotalPoints
            FROM ChampionshipCups c
            LEFT JOIN CupStandings cs
                ON cs.CupId = c.CupId AND cs.PlayerId = @PlayerId
            ORDER BY COALESCE(c.RequiredTierOrder, 1), c.CupId;", conn);

        cmd.Parameters.AddWithValue("@PlayerId", playerId);
        cmd.Parameters.AddWithValue("@Rounds", RoundsPerCup);

        using var adapter = new SqlDataAdapter(cmd);
        var dt = new DataTable();
        adapter.Fill(dt);
        return dt;
    }

    public void EnterCup(int playerId, int cupId)
    {
        using var conn = DbHelper.GetConnection();
        conn.Open();
        using var tx = conn.BeginTransaction();

        try
        {
            using (var checkCmd = new SqlCommand(@"
                SELECT StandingId
                FROM CupStandings
                WHERE CupId = @CupId AND PlayerId = @PlayerId;", conn, tx))
            {
                checkCmd.Parameters.AddWithValue("@CupId", cupId);
                checkCmd.Parameters.AddWithValue("@PlayerId", playerId);
                object? existing = checkCmd.ExecuteScalar();
                if (existing != null && existing != DBNull.Value)
                    throw new InvalidOperationException("You have already entered this cup.");
            }

            // Tier lock: Silver needs a Bronze podium, Gold needs a Silver podium.
            int tier = 1;
            using (var tierCmd = new SqlCommand(
                "SELECT COALESCE(RequiredTierOrder, 1) FROM ChampionshipCups WHERE CupId = @CupId;", conn, tx))
            {
                tierCmd.Parameters.AddWithValue("@CupId", cupId);
                object? tierObj = tierCmd.ExecuteScalar();
                if (tierObj != null && tierObj != DBNull.Value)
                    tier = Convert.ToInt32(tierObj);
            }

            if (tier > 1)
            {
                using var unlockCmd = new SqlCommand(@"
                    SELECT COUNT(*)
                    FROM CupStandings cs
                    INNER JOIN ChampionshipCups c ON c.CupId = cs.CupId
                    WHERE cs.PlayerId = @PlayerId
                      AND COALESCE(c.RequiredTierOrder, 1) = @PrevTier
                      AND cs.IsFinished = 1
                      AND cs.FinalRank <= 3;", conn, tx);
                unlockCmd.Parameters.AddWithValue("@PlayerId", playerId);
                unlockCmd.Parameters.AddWithValue("@PrevTier", tier - 1);
                int podiums = Convert.ToInt32(unlockCmd.ExecuteScalar());
                if (podiums == 0)
                    throw new InvalidOperationException(
                        "Locked! Finish the previous cup in the top 3 to unlock this one.");
            }

            int fee = 0;
            using (var feeCmd = new SqlCommand(
                "SELECT COALESCE(EntryFeeCoins, 0) FROM ChampionshipCups WHERE CupId = @CupId;", conn, tx))
            {
                feeCmd.Parameters.AddWithValue("@CupId", cupId);
                object? feeObj = feeCmd.ExecuteScalar();
                if (feeObj != null && feeObj != DBNull.Value)
                    fee = Convert.ToInt32(feeObj);
            }

            if (fee > 0)
            {
                using var deductCmd = new SqlCommand(@"
                    UPDATE Players
                    SET Coins = Coins - @Fee
                    WHERE PlayerId = @PlayerId AND COALESCE(Coins, 0) >= @Fee;", conn, tx);
                deductCmd.Parameters.AddWithValue("@Fee", fee);
                deductCmd.Parameters.AddWithValue("@PlayerId", playerId);
                int updated = deductCmd.ExecuteNonQuery();
                if (updated == 0)
                    throw new InvalidOperationException("Not enough coins to enter this cup.");
            }

            using var insertCmd = new SqlCommand(@"
                INSERT INTO CupStandings (PlayerId, CupId, TotalPoints, IsChampion, UpdatedAt, RoundsPlayed, IsFinished)
                VALUES (@PlayerId, @CupId, 0, 0, SYSUTCDATETIME(), 0, 0);", conn, tx);
            insertCmd.Parameters.AddWithValue("@PlayerId", playerId);
            insertCmd.Parameters.AddWithValue("@CupId", cupId);
            insertCmd.ExecuteNonQuery();

            tx.Commit();
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }

    public DataRow GetCupEntry(int entryId, int playerId)
    {
        using var conn = DbHelper.GetConnection();
        conn.Open();

        int cupId, tier, roundsPlayed, totalPoints;
        string cupName;

        using (var cmd = new SqlCommand(@"
            SELECT cs.CupId,
                   c.CupName,
                   COALESCE(c.RequiredTierOrder, 1),
                   COALESCE(cs.RoundsPlayed, 0),
                   COALESCE(cs.TotalPoints, 0)
            FROM CupStandings cs
            INNER JOIN ChampionshipCups c ON c.CupId = cs.CupId
            WHERE cs.StandingId = @EntryId AND cs.PlayerId = @PlayerId;", conn))
        {
            cmd.Parameters.AddWithValue("@EntryId", entryId);
            cmd.Parameters.AddWithValue("@PlayerId", playerId);
            using var reader = cmd.ExecuteReader();
            if (!reader.Read())
                throw new InvalidOperationException("Cup entry not found.");

            cupId = Convert.ToInt32(reader[0]);
            cupName = Convert.ToString(reader[1]) ?? "Cup";
            tier = Convert.ToInt32(reader[2]);
            roundsPlayed = Convert.ToInt32(reader[3]);
            totalPoints = Convert.ToInt32(reader[4]);
        }

        int trackCount;
        using (var countCmd = new SqlCommand("SELECT COUNT(*) FROM Tracks;", conn))
            trackCount = Convert.ToInt32(countCmd.ExecuteScalar());
        if (trackCount == 0)
            throw new InvalidOperationException("No tracks found in the database.");

        // Each cup starts on a different track and every round moves to the next one.
        int skip = ((tier - 1) + roundsPlayed) % trackCount;

        var track = new DataTable();
        using (var trackCmd = new SqlCommand(@"
            SELECT TrackId,
                   TrackName,
                   CAST(COALESCE(TrackLengthMeters, 1500) AS FLOAT) AS LengthMeters,
                   CAST(COALESCE(DifficultyRating, 3) AS INT)       AS CornerCount
            FROM Tracks
            ORDER BY TrackId
            OFFSET @Skip ROWS FETCH NEXT 1 ROWS ONLY;", conn))
        {
            trackCmd.Parameters.AddWithValue("@Skip", skip);
            using var adapter = new SqlDataAdapter(trackCmd);
            adapter.Fill(track);
        }
        DataRow t = track.Rows[0];

        var dt = new DataTable();
        dt.Columns.Add("EntryId", typeof(int));
        dt.Columns.Add("PlayerId", typeof(int));
        dt.Columns.Add("CupId", typeof(int));
        dt.Columns.Add("CupName", typeof(string));
        dt.Columns.Add("TierLevel", typeof(int));
        dt.Columns.Add("TotalPoints", typeof(int));
        dt.Columns.Add("CurrentRound", typeof(int));
        dt.Columns.Add("TotalRaces", typeof(int));
        dt.Columns.Add("TrackId", typeof(int));
        dt.Columns.Add("TrackName", typeof(string));
        dt.Columns.Add("LengthMeters", typeof(double));
        dt.Columns.Add("CornerCount", typeof(int));
        dt.Columns.Add("AiDifficulty", typeof(int));

        // Bronze = AI 2, Silver = AI 4, Gold = AI 6 (same numbers the cup list shows).
        dt.Rows.Add(
            entryId, playerId, cupId, cupName, tier, totalPoints,
            roundsPlayed + 1, RoundsPerCup,
            Convert.ToInt32(t["TrackId"]),
            Convert.ToString(t["TrackName"]),
            Convert.ToDouble(t["LengthMeters"]),
            Convert.ToInt32(t["CornerCount"]),
            tier * 2);

        return dt.Rows[0];
    }

    public DataRow FinishCup(int entryId, int playerId)
    {
        using var conn = DbHelper.GetConnection();
        conn.Open();
        using var tx = conn.BeginTransaction();

        try
        {
            int cupId, totalPoints, roundsPlayed, prizePool;
            bool alreadyFinished;
            int storedRank = 0;

            using (var infoCmd = new SqlCommand(@"
                SELECT cs.CupId,
                       COALESCE(cs.TotalPoints, 0),
                       COALESCE(cs.RoundsPlayed, 0),
                       COALESCE(cs.IsFinished, 0),
                       COALESCE(cs.FinalRank, 0),
                       COALESCE(c.PrizeCoins, 0)
                FROM CupStandings cs
                INNER JOIN ChampionshipCups c ON c.CupId = cs.CupId
                WHERE cs.StandingId = @EntryId AND cs.PlayerId = @PlayerId;", conn, tx))
            {
                infoCmd.Parameters.AddWithValue("@EntryId", entryId);
                infoCmd.Parameters.AddWithValue("@PlayerId", playerId);
                using var reader = infoCmd.ExecuteReader();
                if (!reader.Read())
                    throw new InvalidOperationException("Cup entry not found.");

                cupId = Convert.ToInt32(reader[0]);
                totalPoints = Convert.ToInt32(reader[1]);
                roundsPlayed = Convert.ToInt32(reader[2]);
                alreadyFinished = Convert.ToInt32(reader[3]) == 1;
                storedRank = Convert.ToInt32(reader[4]);
                prizePool = Convert.ToInt32(reader[5]);
            }

            int maxPoints = MaxPointsPerRound * RoundsPerCup;

            // Already finished earlier: show the saved result, never pay twice.
            if (alreadyFinished)
            {
                tx.Rollback();
                return BuildResult(cupId, totalPoints, maxPoints, storedRank, PrizeForRank(prizePool, storedRank));
            }

            if (roundsPlayed < RoundsPerCup)
                throw new InvalidOperationException("Finish all rounds before the cup can end.");

            int rank = RankFromPoints(totalPoints, maxPoints);
            int prize = PrizeForRank(prizePool, rank);

            int changed;
            using (var updCmd = new SqlCommand(@"
                UPDATE CupStandings
                SET IsFinished = 1,
                    FinalRank = @Rank,
                    IsChampion = @IsChampion,
                    UpdatedAt = SYSUTCDATETIME()
                WHERE StandingId = @EntryId AND PlayerId = @PlayerId AND COALESCE(IsFinished, 0) = 0;", conn, tx))
            {
                updCmd.Parameters.AddWithValue("@Rank", rank);
                updCmd.Parameters.AddWithValue("@IsChampion", rank == 1 ? 1 : 0);
                updCmd.Parameters.AddWithValue("@EntryId", entryId);
                updCmd.Parameters.AddWithValue("@PlayerId", playerId);
                changed = updCmd.ExecuteNonQuery();
            }

            if (changed > 0 && prize > 0)
            {
                using var coinCmd = new SqlCommand(@"
                    UPDATE Players
                    SET Coins = COALESCE(Coins, 0) + @Prize
                    WHERE PlayerId = @PlayerId;", conn, tx);
                coinCmd.Parameters.AddWithValue("@Prize", prize);
                coinCmd.Parameters.AddWithValue("@PlayerId", playerId);
                coinCmd.ExecuteNonQuery();
            }

            tx.Commit();
            return BuildResult(cupId, totalPoints, maxPoints, rank, changed > 0 ? prize : 0);
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }

    /// <summary>1st = 80%+ of max points, 2nd = 50%+, 3rd = 30%+, otherwise 4th.</summary>
    private static int RankFromPoints(int points, int maxPoints)
    {
        if (points * 100 >= maxPoints * 80) return 1;
        if (points * 100 >= maxPoints * 50) return 2;
        if (points * 100 >= maxPoints * 30) return 3;
        return 4;
    }

    /// <summary>1st gets the full prize pool, 2nd half, 3rd a quarter, 4th nothing.</summary>
    private static int PrizeForRank(int prizePool, int rank) => rank switch
    {
        1 => prizePool,
        2 => prizePool / 2,
        3 => prizePool / 4,
        _ => 0
    };

    private static DataRow BuildResult(int cupId, int totalPoints, int maxPoints, int rank, int prize)
    {
        var dt = new DataTable();
        dt.Columns.Add("CupId", typeof(int));
        dt.Columns.Add("TotalPoints", typeof(int));
        dt.Columns.Add("MaxPoints", typeof(int));
        dt.Columns.Add("FinalRank", typeof(int));
        dt.Columns.Add("PrizeCoins", typeof(int));
        dt.Rows.Add(cupId, totalPoints, maxPoints, rank, prize);
        return dt.Rows[0];
    }
}