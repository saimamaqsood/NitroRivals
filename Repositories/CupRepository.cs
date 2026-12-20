using System.Data;
using Microsoft.Data.SqlClient;

namespace NitroRivals.Repositories;

public class CupRepository
{
    public const int MinRounds = 3;
    public const int MaxRounds = 5;

    /// <summary>Player's rank in a finished cup. Qualify = how many top places unlock the next cup.</summary>
    public readonly record struct CupRank(bool HasData, int Rank, int Qualify);

    public static int PointsForPosition(int position)
    {
        if (position == 1) return 50;
        if (position == 2) return 30;
        if (position == 3) return 15;
        if (position == 4) return 15;
        if (position == 5) return 10;
        return 5;
    }

    public static int ChampionTarget(int totalRounds)
    {
        return Math.Max(0, 100 + 35 * (totalRounds - MinRounds));
    }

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
                     WHEN cs.StandingId IS NULL AND prev.CupId IS NOT NULL
                        AND COALESCE(prevcs.IsChampion, 0) = 0
                        AND COALESCE(prevcs.CompletedRounds, 0) < prev.TotalRounds THEN N'Locked'
                     WHEN cs.StandingId IS NULL THEN N'Open'
                     ELSE CONCAT(cs.CompletedRounds, N' / ', c.TotalRounds, N' finished') END AS Status,
                CASE WHEN cs.CompletedRounds = 0 AND cs.IsChampion = 0 THEN 0
                     ELSE COALESCE(cs.TotalPoints, 0) END             AS TotalPoints,
                CASE WHEN cs.CompletedRounds = 0 AND cs.IsChampion = 0 THEN cs.TotalPoints
                     ELSE 0 END                                     AS LegacyPoints,
                prevcs.StandingId                                   AS PrevEntryId,
                prev.CupName                                        AS PrevCupName
            FROM ChampionshipCups c
            LEFT JOIN CupStandings cs
                ON cs.CupId = c.CupId AND cs.PlayerId = @PlayerId
            OUTER APPLY (
                SELECT TOP 1 p2.CupId, p2.CupName, p2.TotalRounds
                FROM ChampionshipCups p2
                WHERE p2.IsActive = 1
                  AND COALESCE(p2.RequiredTierOrder, 1) < COALESCE(c.RequiredTierOrder, 1)
                ORDER BY COALESCE(p2.RequiredTierOrder, 1) DESC, p2.CupId DESC
            ) prev
            LEFT JOIN CupStandings prevcs
                ON prevcs.CupId = prev.CupId AND prevcs.PlayerId = @PlayerId
            WHERE c.IsActive = 1 OR cs.StandingId IS NOT NULL
            ORDER BY COALESCE(c.RequiredTierOrder, 1), c.CupId;", conn);

        cmd.Parameters.AddWithValue("@PlayerId", playerId);

        using var adapter = new SqlDataAdapter(cmd);
        var dt = new DataTable();
        adapter.Fill(dt);

        dt.Columns.Add("LockReason", typeof(string));
        dt.Columns.Add("QualifyRank", typeof(int));
        dt.Columns.Add("PlayerRank", typeof(int));

        // A cup is also locked when the player did not finish high enough in the cup above it.
        foreach (DataRow row in dt.Rows)
        {
            string status = Convert.ToString(row["Status"]) ?? "";
            if (status == "Locked")
            {
                row["LockReason"] = "Rounds";
                continue;
            }
            if (status != "Open" || row.IsNull("PrevEntryId")) continue;

            CupRank rank = GetRank(conn, null, Convert.ToInt32(row["PrevEntryId"]));
            if (rank.HasData && rank.Rank > rank.Qualify)
            {
                row["Status"] = "Locked";
                row["LockReason"] = "Rank";
                row["QualifyRank"] = rank.Qualify;
                row["PlayerRank"] = rank.Rank;
            }
        }

        return dt;
    }

    /// <summary>
    /// Ranks the player in one finished cup entry from the saved results of every car.
    /// Qualify = field size - 1 (Bronze 5 cars: top 4, Silver 4 cars: top 3).
    /// Equal points: the car that finished better in the last round ranks higher.
    /// No saved results (old entries) = HasData false, so nothing is blocked.
    /// </summary>
    private static CupRank GetRank(SqlConnection conn, SqlTransaction? tx, int standingId)
    {
        var rows = new List<(int Round, string Name, bool IsPlayer, int Position, int Points)>();
        try
        {
            using var cmd = new SqlCommand(@"
                SELECT RoundNumber, DriverName, IsPlayer, Position, Points
                FROM CupRoundResults WHERE StandingId = @Id;", conn, tx);
            cmd.Parameters.AddWithValue("@Id", standingId);
            using var r = cmd.ExecuteReader();
            while (r.Read())
                rows.Add((r.GetInt32(0), r.GetString(1), r.GetBoolean(2), r.GetInt32(3), r.GetInt32(4)));
        }
        catch (SqlException ex) when (ex.Number == 208)
        {
            // CupRoundResults table not created yet.
            return new CupRank(false, 0, 0);
        }

        if (rows.Count == 0) return new CupRank(false, 0, 0);

        int lastRound = rows.Max(x => x.Round);
        var totals = rows
            .GroupBy(x => x.Name)
            .Select(g => (
                Name: g.Key,
                IsPlayer: g.Any(x => x.IsPlayer),
                Points: g.Sum(x => x.Points),
                LastPos: g.Where(x => x.Round == lastRound)
                          .Select(x => x.Position)
                          .DefaultIfEmpty(int.MaxValue)
                          .Min()))
            .ToList();

        var me = totals.FirstOrDefault(t => t.IsPlayer);
        if (me.Name == null) return new CupRank(false, 0, 0);

        int rank = 1 + totals.Count(t => !t.IsPlayer &&
            (t.Points > me.Points || (t.Points == me.Points && t.LastPos < me.LastPos)));

        return new CupRank(true, rank, totals.Count - 1);
    }

    /// <summary>Saves the finishing position of every car for one cup round.</summary>
    public void SaveRoundResults(int entryId, int round, IEnumerable<(string Name, bool IsPlayer, int Position)> results)
    {
        using var conn = DbHelper.GetConnection();
        conn.Open();
        using var tx = conn.BeginTransaction();

        using (var del = new SqlCommand(
            "DELETE FROM CupRoundResults WHERE StandingId = @E AND RoundNumber = @R;", conn, tx))
        {
            del.Parameters.AddWithValue("@E", entryId);
            del.Parameters.AddWithValue("@R", round);
            del.ExecuteNonQuery();
        }

        foreach (var (name, isPlayer, position) in results)
        {
            using var ins = new SqlCommand(@"
                INSERT INTO CupRoundResults (StandingId, RoundNumber, DriverName, IsPlayer, Position, Points)
                VALUES (@E, @R, @Name, @IsPlayer, @Pos, @Pts);", conn, tx);
            ins.Parameters.AddWithValue("@E", entryId);
            ins.Parameters.AddWithValue("@R", round);
            ins.Parameters.AddWithValue("@Name", name);
            ins.Parameters.AddWithValue("@IsPlayer", isPlayer);
            ins.Parameters.AddWithValue("@Pos", position);
            ins.Parameters.AddWithValue("@Pts", PointsForPosition(position));
            ins.ExecuteNonQuery();
        }

        tx.Commit();
    }

    /// <summary>Takes the entry fee and creates the cup entry in one transaction. Returns the new coin balance.</summary>
    public int EnterCup(int playerId, int cupId)
    {
        using var conn = DbHelper.GetConnection();
        conn.Open();
        using var tx = conn.BeginTransaction();

        int fee;
        int tierOrder;
        using (var cupCmd = new SqlCommand(@"
            SELECT COALESCE(EntryFeeCoins, 0), COALESCE(RequiredTierOrder, 1)
            FROM ChampionshipCups WHERE CupId = @CupId AND IsActive = 1;", conn, tx))
        {
            cupCmd.Parameters.AddWithValue("@CupId", cupId);
            using var r = cupCmd.ExecuteReader();
            if (!r.Read())
                throw new InvalidOperationException("This cup is not available.");
            fee = r.GetInt32(0);
            tierOrder = r.GetInt32(1);
        }

        using (var already = new SqlCommand(
            "SELECT COUNT(*) FROM CupStandings WHERE PlayerId = @PlayerId AND CupId = @CupId;", conn, tx))
        {
            already.Parameters.AddWithValue("@PlayerId", playerId);
            already.Parameters.AddWithValue("@CupId", cupId);
            if ((int)already.ExecuteScalar()! > 0)
                throw new InvalidOperationException("You have already entered this cup.");
        }

        string? prevName = null;
        bool prevDone = true;
        int? prevStandingId = null;
        using (var prevCmd = new SqlCommand(@"
            SELECT TOP 1 p2.CupName,
                CASE WHEN cs.IsChampion = 1 OR cs.CompletedRounds >= p2.TotalRounds THEN 1 ELSE 0 END,
                cs.StandingId
            FROM ChampionshipCups p2
            LEFT JOIN CupStandings cs ON cs.CupId = p2.CupId AND cs.PlayerId = @PlayerId
            WHERE p2.IsActive = 1 AND COALESCE(p2.RequiredTierOrder, 1) < @Tier
            ORDER BY COALESCE(p2.RequiredTierOrder, 1) DESC, p2.CupId DESC;", conn, tx))
        {
            prevCmd.Parameters.AddWithValue("@PlayerId", playerId);
            prevCmd.Parameters.AddWithValue("@Tier", tierOrder);
            using var r = prevCmd.ExecuteReader();
            if (r.Read())
            {
                prevName = r.GetString(0);
                prevDone = r.GetInt32(1) == 1;
                prevStandingId = r.IsDBNull(2) ? null : r.GetInt32(2);
            }
        }

        if (prevName != null && !prevDone)
            throw new InvalidOperationException("Finish all rounds of the " + prevName + " first.");

        // Rank check: the player must finish high enough in the cup above.
        if (prevName != null && prevStandingId is int prevId)
        {
            CupRank rank = GetRank(conn, tx, prevId);
            if (rank.HasData && rank.Rank > rank.Qualify)
                throw new InvalidOperationException(
                    $"You finished {rank.Rank} in the {prevName}. Only the top {rank.Qualify} unlock this cup.");
        }

        // No OUTPUT clause: the Players table has a trigger, so the balance is read separately.
        using (var pay = new SqlCommand(@"
            UPDATE Players SET Coins = Coins - @Fee
            WHERE PlayerId = @PlayerId AND Coins >= @Fee;", conn, tx))
        {
            pay.Parameters.AddWithValue("@PlayerId", playerId);
            pay.Parameters.AddWithValue("@Fee", fee);
            if (pay.ExecuteNonQuery() == 0)
                throw new InvalidOperationException("Not enough coins. The entry fee is " + fee.ToString("N0") + ".");
        }

        int balance;
        using (var read = new SqlCommand(
            "SELECT Coins FROM Players WHERE PlayerId = @PlayerId;", conn, tx))
        {
            read.Parameters.AddWithValue("@PlayerId", playerId);
            balance = Convert.ToInt32(read.ExecuteScalar());
        }

        using (var enter = new SqlCommand(@"
            INSERT INTO CupStandings (PlayerId, CupId, CompletedRounds, TotalPoints, IsChampion, IsFinished, RoundsPlayed)
            VALUES (@PlayerId, @CupId, 0, 0, 0, 0, 0);", conn, tx))
        {
            enter.Parameters.AddWithValue("@PlayerId", playerId);
            enter.Parameters.AddWithValue("@CupId", cupId);
            enter.ExecuteNonQuery();
        }

        tx.Commit();
        return balance;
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