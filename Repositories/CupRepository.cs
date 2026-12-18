using System.Data;
using Microsoft.Data.SqlClient;

namespace NitroRivals.Repositories;

public class CupRepository
{
    public const int MinRounds = 3;
    public const int MaxRounds = 5;

    public DataTable GetCups(int playerId)
    {
        using var conn = DbHelper.GetConnection();
        conn.Open();

        using var cmd = new SqlCommand(@"
            SELECT
                c.CupId,
                cs.StandingId                                        AS EntryId,
                CASE WHEN cs.IsChampion = 1 THEN c.TotalRounds + 1
                     ELSE COALESCE(cs.CompletedRounds, 0) + 1 END    AS CurrentRound,
                c.CupName,
                COALESCE(c.RequiredTierOrder, 1)                     AS TierLevel,
                COALESCE(c.EntryFeeCoins, 0)                         AS EntryFee,
                COALESCE(c.PrizeCoins, 0)                            AS PrizePool,
                c.AiDifficulty,
                c.TotalRounds                                       AS TotalRaces,
                100 + 35 * (c.TotalRounds - 3)                      AS RequiredPoints,
                CASE WHEN cs.IsChampion = 1 THEN N'Champion'
                     WHEN cs.CompletedRounds = c.TotalRounds THEN N'Finished'
                     WHEN cs.StandingId IS NULL AND c.IsUnlockedByDefault = 0
                        AND c.RequiredTierOrder > COALESCE(t.TierOrder, 1) THEN N'Locked'
                     WHEN cs.StandingId IS NULL THEN N'Open'
                     ELSE CONCAT(cs.CompletedRounds, N' / ', c.TotalRounds, N' finished') END AS Status,
                CASE WHEN cs.CompletedRounds = 0 AND cs.IsChampion = 0 THEN 0
                     ELSE COALESCE(cs.TotalPoints, 0) END             AS TotalPoints,
                CASE WHEN cs.CompletedRounds = 0 AND cs.IsChampion = 0 THEN cs.TotalPoints
                     ELSE 0 END                                     AS LegacyPoints
            FROM ChampionshipCups c
            LEFT JOIN CupStandings cs
                ON cs.CupId = c.CupId AND cs.PlayerId = @PlayerId
            JOIN Players p ON p.PlayerId = @PlayerId
            LEFT JOIN Tiers t ON t.TierId = p.CurrentTierId
            WHERE c.IsActive = 1 OR cs.StandingId IS NOT NULL
            ORDER BY COALESCE(c.RequiredTierOrder, 1), c.CupId;", conn);

        cmd.Parameters.AddWithValue("@PlayerId", playerId);

        using var adapter = new SqlDataAdapter(cmd);
        var dt = new DataTable();
        adapter.Fill(dt);
        return dt;
    }

    public void EnterCup(int playerId, int cupId)
    {
        DbHelper.ExecuteNonQuery("dbo.sp_EnterCup",
            DbHelper.Param("@PlayerId", playerId), DbHelper.Param("@CupId", cupId));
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
                CASE WHEN cs.IsChampion = 1 THEN c.TotalRounds + 1
                     ELSE cs.CompletedRounds + 1 END                 AS CurrentRound,
                c.TotalRounds                                       AS TotalRaces,
                COALESCE(t.TrackId, 1)                               AS TrackId,
                COALESCE(t.TrackName, N'City Circuit')               AS TrackName,
                CAST(COALESCE(t.TrackLengthMeters, 1500) AS FLOAT)   AS LengthMeters,
                CAST(COALESCE(t.DifficultyRating, 3) AS INT)         AS CornerCount,
                c.AiDifficulty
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

        using var adapter = new SqlDataAdapter(cmd);
        var dt = new DataTable();
        adapter.Fill(dt);

        if (dt.Rows.Count == 0)
            throw new InvalidOperationException("Cup entry not found.");

        return dt.Rows[0];
    }
}
