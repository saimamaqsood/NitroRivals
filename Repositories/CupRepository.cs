using System.Data;
using Microsoft.Data.SqlClient;

namespace NitroRivals.Repositories;

public class CupRepository
{
    public DataTable GetCups(int playerId)
    {
        using var conn = DbHelper.GetConnection();
        conn.Open();

        using var cmd = new SqlCommand(@"
            SELECT
                c.CupId,
                cs.StandingId                                        AS EntryId,
                CAST(1 AS INT)                                       AS CurrentRound,
                c.CupName,
                COALESCE(c.RequiredTierOrder, 1)                     AS TierLevel,
                COALESCE(c.EntryFeeCoins, 0)                         AS EntryFee,
                COALESCE(c.PrizeCoins, 0)                            AS PrizePool,
                CAST(COALESCE(c.RequiredTierOrder, 1) * 2 AS INT)    AS AiDifficulty,
                CAST(3 AS INT)                                       AS TotalRaces,
                COALESCE(cs.TotalPoints, 0)                          AS TotalPoints
            FROM ChampionshipCups c
            LEFT JOIN CupStandings cs
                ON cs.CupId = c.CupId AND cs.PlayerId = @PlayerId
            ORDER BY COALESCE(c.RequiredTierOrder, 1), c.CupId;", conn);

        cmd.Parameters.AddWithValue("@PlayerId", playerId);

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
            using var checkCmd = new SqlCommand(@"
                SELECT StandingId
                FROM CupStandings
                WHERE CupId = @CupId AND PlayerId = @PlayerId;", conn, tx);
            checkCmd.Parameters.AddWithValue("@CupId", cupId);
            checkCmd.Parameters.AddWithValue("@PlayerId", playerId);
            object? existing = checkCmd.ExecuteScalar();
            if (existing != null && existing != DBNull.Value)
                throw new InvalidOperationException("You have already entered this cup.");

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
                CAST(1 AS INT)                                       AS CurrentRound,
                CAST(3 AS INT)                                       AS TotalRaces,
                COALESCE(t.TrackId, 1)                               AS TrackId,
                COALESCE(t.TrackName, N'City Circuit')               AS TrackName,
                CAST(COALESCE(t.TrackLengthMeters, 1500) AS FLOAT)   AS LengthMeters,
                CAST(COALESCE(t.DifficultyRating, 3) AS INT)         AS CornerCount,
                CAST(COALESCE(t.DifficultyRating, 3) AS INT)         AS AiDifficulty
            FROM CupStandings cs
            INNER JOIN ChampionshipCups c ON c.CupId = cs.CupId
            OUTER APPLY (
                SELECT TOP 1 TrackId, TrackName, TrackLengthMeters, DifficultyRating
                FROM Tracks
                ORDER BY TrackId
            ) t
            WHERE cs.StandingId = @EntryId AND cs.PlayerId = @PlayerId;", conn);

        cmd.Parameters.AddWithValue("@EntryId", entryId);
        cmd.Parameters.AddWithValue("@PlayerId", playerId);

        using var adapter = new SqlDataAdapter(cmd);
        var dt = new DataTable();
        adapter.Fill(dt);

        if (dt.Rows.Count == 0)
            throw new InvalidOperationException("Cup entry not found.");

        return dt.Rows[0];
    }

    public DataRow FinishCup(int entryId, int playerId)
    {
        using var conn = DbHelper.GetConnection();
        conn.Open();
        using var tx = conn.BeginTransaction();

        try
        {
            int cupId = 0;
            int totalPoints = 0;
            int prizeCoins = 0;

            using (var infoCmd = new SqlCommand(@"
                SELECT cs.CupId, COALESCE(cs.TotalPoints, 0), COALESCE(c.PrizeCoins, 0)
                FROM CupStandings cs
                INNER JOIN ChampionshipCups c ON c.CupId = cs.CupId
                WHERE cs.StandingId = @EntryId AND cs.PlayerId = @PlayerId;", conn, tx))
            {
                infoCmd.Parameters.AddWithValue("@EntryId", entryId);
                infoCmd.Parameters.AddWithValue("@PlayerId", playerId);
                using var reader = infoCmd.ExecuteReader();
                if (!reader.Read())
                    throw new InvalidOperationException("Cup entry not found.");

                cupId = reader.GetInt32(0);
                totalPoints = reader.GetInt32(1);
                prizeCoins = reader.GetInt32(2);
            }

            bool isChampion = totalPoints >= 15;
            if (prizeCoins > 0)
            {
                using var coinCmd = new SqlCommand(@"
                    UPDATE Players
                    SET Coins = COALESCE(Coins, 0) + @Prize
                    WHERE PlayerId = @PlayerId;", conn, tx);
                coinCmd.Parameters.AddWithValue("@Prize", prizeCoins);
                coinCmd.Parameters.AddWithValue("@PlayerId", playerId);
                coinCmd.ExecuteNonQuery();
            }

            using (var updCmd = new SqlCommand(@"
                UPDATE CupStandings
                SET IsChampion = @IsChampion, UpdatedAt = SYSUTCDATETIME()
                WHERE StandingId = @EntryId AND PlayerId = @PlayerId;", conn, tx))
            {
                updCmd.Parameters.AddWithValue("@IsChampion", isChampion ? 1 : 0);
                updCmd.Parameters.AddWithValue("@EntryId", entryId);
                updCmd.Parameters.AddWithValue("@PlayerId", playerId);
                updCmd.ExecuteNonQuery();
            }

            tx.Commit();

            var dt = new DataTable();
            dt.Columns.Add("CupId", typeof(int));
            dt.Columns.Add("TotalPoints", typeof(int));
            dt.Columns.Add("MaxPoints", typeof(int));
            dt.Columns.Add("FinalRank", typeof(int));
            dt.Columns.Add("PrizeCoins", typeof(int));
            dt.Rows.Add(cupId, totalPoints, 30, isChampion ? 1 : 2, prizeCoins);
            return dt.Rows[0];
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }
}