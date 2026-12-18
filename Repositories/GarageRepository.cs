using System.Data;
using Microsoft.Data.SqlClient;

namespace NitroRivals.Repositories;

public class GarageRepository
{
    public DataTable GetGarage(int playerId)
    {
        using var conn = DbHelper.GetConnection();
        conn.Open();
        using var cmd = new SqlCommand(@"
            SELECT
                pv.PlayerVehicleId                               AS PlayerCarId,
                pv.PlayerId,
                v.VehicleId                                      AS CarId,
                v.VehicleName                                    AS ModelName,
                CAST('Sports' AS NVARCHAR(50))                   AS VehicleClass,
                COALESCE(v.UnlockPriceCoins, 0)                  AS Price,
                COALESCE(CAST(v.TopSpeed AS FLOAT), 120.0)       AS BaseSpeed,
                COALESCE(CAST(v.Handling AS FLOAT), 70.0)        AS BaseHandling,
                COALESCE(CAST(v.NitroCapacity AS FLOAT), 50.0)   AS BaseNitro,
                COALESCE(pv.UpgradeLevel, 0)                     AS EngineLevel,
                COALESCE(pv.UpgradeLevel, 0)                     AS TireLevel,
                COALESCE(pv.UpgradeLevel, 0)                     AS NitroLevel,
                CAST(COALESCE(pv.IsEquipped, 0) AS BIT)          AS IsEquipped,
                (COALESCE(pv.UpgradeLevel, 0) + 1) * 100         AS EngineCost,
                (COALESCE(pv.UpgradeLevel, 0) + 1) * 100         AS TireCost,
                (COALESCE(pv.UpgradeLevel, 0) + 1) * 100         AS NitroCost
            FROM PlayerVehicles pv
            INNER JOIN Vehicles v ON pv.VehicleId = v.VehicleId
            WHERE pv.PlayerId = @PlayerId", conn);
        cmd.Parameters.AddWithValue("@PlayerId", playerId);
        using var adapter = new SqlDataAdapter(cmd);
        var dt = new DataTable();
        adapter.Fill(dt);
        return dt;
    }

    public DataTable GetShopCars(int playerId)
    {
        using var conn = DbHelper.GetConnection();
        conn.Open();
        using var cmd = new SqlCommand(@"
            SELECT
                v.VehicleId                                      AS CarId,
                v.VehicleName                                    AS ModelName,
                CAST('Sports' AS NVARCHAR(50))                   AS VehicleClass,
                COALESCE(CAST(v.TopSpeed AS FLOAT), 120.0)       AS BaseSpeed,
                COALESCE(CAST(v.Handling AS FLOAT), 70.0)        AS BaseHandling,
                COALESCE(CAST(v.NitroCapacity AS FLOAT), 50.0)   AS BaseNitro,
                COALESCE(v.UnlockPriceCoins, 0)                  AS Price,
                CAST(CASE WHEN EXISTS (
                    SELECT 1 FROM PlayerVehicles pv
                    WHERE pv.VehicleId = v.VehicleId AND pv.PlayerId = @PlayerId
                ) THEN 1 ELSE 0 END AS BIT)                      AS Owned
            FROM Vehicles v", conn);
        cmd.Parameters.AddWithValue("@PlayerId", playerId);
        using var adapter = new SqlDataAdapter(cmd);
        var dt = new DataTable();
        adapter.Fill(dt);
        return dt;
    }

    public int GetCoins(int playerId)
    {
        using var conn = DbHelper.GetConnection();
        conn.Open();
        using var cmd = new SqlCommand("SELECT COALESCE(Coins, 0) FROM Players WHERE PlayerId = @PlayerId", conn);
        cmd.Parameters.AddWithValue("@PlayerId", playerId);
        object? result = cmd.ExecuteScalar();
        return result == null || result == DBNull.Value ? 0 : Convert.ToInt32(result);
    }

    public void BuyCar(int playerId, int carId)
    {
        using var conn = DbHelper.GetConnection();
        conn.Open();
        using var tx = conn.BeginTransaction();

        try
        {
            using var checkOwnedCmd = new SqlCommand(@"
                SELECT COUNT(1)
                FROM PlayerVehicles
                WHERE PlayerId = @PlayerId AND VehicleId = @CarId", conn, tx);
            checkOwnedCmd.Parameters.AddWithValue("@PlayerId", playerId);
            checkOwnedCmd.Parameters.AddWithValue("@CarId", carId);
            int alreadyOwned = Convert.ToInt32(checkOwnedCmd.ExecuteScalar());
            if (alreadyOwned > 0)
                throw new InvalidOperationException("You already own this car.");

            using var priceCmd = new SqlCommand(@"
                SELECT COALESCE(UnlockPriceCoins, 0)
                FROM Vehicles
                WHERE VehicleId = @CarId", conn, tx);
            priceCmd.Parameters.AddWithValue("@CarId", carId);
            object? priceObj = priceCmd.ExecuteScalar();
            if (priceObj == null || priceObj == DBNull.Value)
                throw new InvalidOperationException("Selected car was not found.");
            int price = Convert.ToInt32(priceObj);

            using var coinsCmd = new SqlCommand(@"
                SELECT COALESCE(Coins, 0)
                FROM Players
                WHERE PlayerId = @PlayerId", conn, tx);
            coinsCmd.Parameters.AddWithValue("@PlayerId", playerId);
            object? coinsObj = coinsCmd.ExecuteScalar();
            int currentCoins = coinsObj == null || coinsObj == DBNull.Value ? 0 : Convert.ToInt32(coinsObj);

            if (currentCoins < price)
                throw new InvalidOperationException($"Not enough coins. You need {price} coins, but have {currentCoins}.");

            using var deductCmd = new SqlCommand(@"
                UPDATE Players
                SET Coins = COALESCE(Coins, 0) - @Price
                WHERE PlayerId = @PlayerId AND COALESCE(Coins, 0) >= @Price", conn, tx);
            deductCmd.Parameters.AddWithValue("@Price", price);
            deductCmd.Parameters.AddWithValue("@PlayerId", playerId);
            int updated = deductCmd.ExecuteNonQuery();
            if (updated == 0)
                throw new InvalidOperationException("Could not deduct coins. Please try again.");

            using var insertCmd = new SqlCommand(@"
                INSERT INTO PlayerVehicles (PlayerId, VehicleId, UpgradeLevel, IsEquipped)
                VALUES (@PlayerId, @CarId, 0, 0)", conn, tx);
            insertCmd.Parameters.AddWithValue("@PlayerId", playerId);
            insertCmd.Parameters.AddWithValue("@CarId", carId);
            insertCmd.ExecuteNonQuery();

            tx.Commit();
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }

    public void EquipCar(int playerId, int playerCarId)
    {
        using var conn = DbHelper.GetConnection();
        conn.Open();
        using var resetCmd = new SqlCommand("UPDATE PlayerVehicles SET IsEquipped = 0 WHERE PlayerId = @PlayerId", conn);
        resetCmd.Parameters.AddWithValue("@PlayerId", playerId);
        resetCmd.ExecuteNonQuery();

        using var equipCmd = new SqlCommand(@"
            UPDATE PlayerVehicles
            SET IsEquipped = 1
            WHERE PlayerVehicleId = @Id AND PlayerId = @PlayerId", conn);
        equipCmd.Parameters.AddWithValue("@Id", playerCarId);
        equipCmd.Parameters.AddWithValue("@PlayerId", playerId);
        equipCmd.ExecuteNonQuery();
    }

    public void UpgradeCar(int playerId, int playerCarId, string part)
    {
        using var conn = DbHelper.GetConnection();
        conn.Open();
        using var cmd = new SqlCommand(@"
            UPDATE PlayerVehicles
            SET UpgradeLevel = COALESCE(UpgradeLevel, 0) + 1
            WHERE PlayerVehicleId = @Id AND PlayerId = @PlayerId", conn);
        cmd.Parameters.AddWithValue("@Id", playerCarId);
        cmd.Parameters.AddWithValue("@PlayerId", playerId);
        cmd.ExecuteNonQuery();
    }

    public void SellCar(int playerId, int playerCarId)
    {
        using var conn = DbHelper.GetConnection();
        conn.Open();
        using var cmd = new SqlCommand(@"
            DELETE FROM PlayerVehicles
            WHERE PlayerVehicleId = @Id AND PlayerId = @PlayerId", conn);
        cmd.Parameters.AddWithValue("@Id", playerCarId);
        cmd.Parameters.AddWithValue("@PlayerId", playerId);
        cmd.ExecuteNonQuery();
    }
}