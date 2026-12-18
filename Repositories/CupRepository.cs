using System.Data;
using Microsoft.Data.SqlClient;

namespace NitroRivals.Repositories;

public class CupRepository
{
    public const int RoundCount = 3;
    public const int ChampionPoints = 100;

    public DataTable GetCups(int playerId)
    {
        using var conn = DbHelper.GetConnection();
        conn.Open();

        using var cmd = new SqlCommand(@"
            SELECT
                c.CupId,
                cs.StandingId                                        AS EntryId,
                CASE WHEN cs.IsChampion = 1 THEN @TotalRaces + 1
                     ELSE COALESCE(cs.CompletedRounds, 0) + 1 END    AS CurrentRound,
                c.CupName,
                COALESCE(c.RequiredTierOrder, 1)                     AS TierLevel,
                COALESCE(c.EntryFeeCoins, 0)                         AS EntryFee,
                COALESCE(c.PrizeCoins, 0)                            AS PrizePool,
                LEAST(10, c.RequiredTierOrder * 2 + COALESCE(cs.CompletedRounds, 0)) AS AiDifficulty,
                @TotalRaces                                         AS TotalRaces,
                CASE WHEN cs.IsChampion = 1 THEN N'Champion'
                     WHEN cs.CompletedRounds = @TotalRaces THEN N'Finished'
                     WHEN cs.StandingId IS NULL AND c.IsUnlockedByDefault = 0
                        AND c.RequiredTierOrder > COALESCE(t.TierOrder, 1) THEN N'Locked'
                     WHEN cs.StandingId IS NULL THEN N'Open'
                     ELSE CONCAT(cs.CompletedRounds, N' / ', @TotalRaces, N' finished') END AS Status,
                CASE WHEN cs.CompletedRounds = 0 AND cs.IsChampion = 0 THEN 0
                     ELSE COALESCE(cs.TotalPoints, 0) END             AS TotalPoints,
                CASE WHEN cs.CompletedRounds = 0 AND cs.IsChampion = 0 THEN cs.TotalPoints
                     ELSE 0 END                                     AS LegacyPoints
            FROM ChampionshipCups c
            LEFT JOIN CupStandings cs
                ON cs.CupId = c.CupId AND cs.PlayerId = @PlayerId
            JOIN Players p ON p.PlayerId = @PlayerId
            LEFT JOIN Tiers t ON t.TierId = p.CurrentTierId
            ORDER BY COALESCE(c.RequiredTierOrder, 1), c.CupId;", conn);

        cmd.Parameters.AddWithValue("@PlayerId", playerId);
        cmd.Parameters.AddWithValue("@TotalRaces", RoundCount);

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
            using var player = new SqlCommand(@"
                SELECT COALESCE(t.TierOrder, 1) FROM Players p WITH (UPDLOCK)
                LEFT JOIN Tiers t ON t.TierId = p.CurrentTierId
                WHERE p.PlayerId = @PlayerId;", conn, tx);
            player.Parameters.AddWithValue("@PlayerId", playerId);
            if (player.ExecuteScalar() is not int playerTier)
                throw new InvalidOperationException("Your player profile could not be found.");

            using var checkCmd = new SqlCommand(@"
                SELECT StandingId
                FROM CupStandings WITH (UPDLOCK, HOLDLOCK)
                WHERE CupId = @CupId AND PlayerId = @PlayerId;", conn, tx);
            checkCmd.Parameters.AddWithValue("@CupId", cupId);
            checkCmd.Parameters.AddWithValue("@PlayerId", playerId);
            object? existing = checkCmd.ExecuteScalar();
            if (existing != null && existing != DBNull.Value)
                throw new InvalidOperationException("You have already entered this cup.");

            int fee = 0;
            using (var feeCmd = new SqlCommand(
                @"SELECT EntryFeeCoins FROM ChampionshipCups WHERE CupId = @CupId
                    AND (IsUnlockedByDefault = 1 OR RequiredTierOrder <= @Tier);", conn, tx))
            {
                feeCmd.Parameters.AddWithValue("@CupId", cupId);
                feeCmd.Parameters.AddWithValue("@Tier", playerTier);
                object? feeObj = feeCmd.ExecuteScalar();
                if (feeObj is not int entryFee)
                    throw new InvalidOperationException("This cup is unavailable at your current rank.");
                fee = entryFee;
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
                INSERT INTO CupStandings (PlayerId, CupId, TotalPoints, IsChampion, UpdatedAt)
                VALUES (@PlayerId, @CupId, 0, 0, SYSUTCDATETIME());", conn, tx);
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

        using var cmd = new SqlCommand(@"
            SELECT TOP 1
                cs.StandingId                                        AS EntryId,
                cs.PlayerId,
                cs.CupId,
                c.CupName,
                COALESCE(cs.TotalPoints, 0)                          AS TotalPoints,
                CASE WHEN cs.IsChampion = 1 THEN @TotalRaces + 1
                     ELSE cs.CompletedRounds + 1 END                 AS CurrentRound,
                @TotalRaces                                         AS TotalRaces,
                COALESCE(t.TrackId, 1)                               AS TrackId,
                COALESCE(t.TrackName, N'City Circuit')               AS TrackName,
                CAST(COALESCE(t.TrackLengthMeters, 1500) AS FLOAT)   AS LengthMeters,
                CAST(COALESCE(t.DifficultyRating, 3) AS INT)         AS CornerCount,
                LEAST(10, c.RequiredTierOrder * 2 + cs.CompletedRounds) AS AiDifficulty
            FROM CupStandings cs
            INNER JOIN ChampionshipCups c ON c.CupId = cs.CupId
            OUTER APPLY (
                SELECT TrackId, TrackName, TrackLengthMeters, DifficultyRating
                FROM (SELECT *, ROW_NUMBER() OVER (ORDER BY TrackId) AS TrackIndex,
                    COUNT(*) OVER () AS TrackCount FROM Tracks) ranked
                WHERE TrackIndex = cs.CompletedRounds % TrackCount + 1
            ) t
            WHERE cs.StandingId = @EntryId AND cs.PlayerId = @PlayerId;", conn);

        cmd.Parameters.AddWithValue("@EntryId", entryId);
        cmd.Parameters.AddWithValue("@PlayerId", playerId);
        cmd.Parameters.AddWithValue("@TotalRaces", RoundCount);

        using var adapter = new SqlDataAdapter(cmd);
        var dt = new DataTable();
        adapter.Fill(dt);

        if (dt.Rows.Count == 0)
            throw new InvalidOperationException("Cup entry not found.");

        return dt.Rows[0];
    }
}
