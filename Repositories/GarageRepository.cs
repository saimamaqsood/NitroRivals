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
                v.VehicleClass,
                COALESCE(v.UnlockPriceCoins, 0)                  AS Price,
                COALESCE(CAST(v.TopSpeed AS FLOAT), 120.0)       AS BaseSpeed,
                COALESCE(CAST(v.Handling AS FLOAT), 70.0)        AS BaseHandling,
                COALESCE(CAST(v.NitroCapacity AS FLOAT), 50.0)   AS BaseNitro,
                pv.EngineLevel,
                pv.TireLevel,
                pv.NitroLevel,
                CAST(COALESCE(pv.IsEquipped, 0) AS BIT)          AS IsEquipped,
                (pv.EngineLevel + 1) * 100                      AS EngineCost,
                (pv.TireLevel + 1) * 100                        AS TireCost,
                (pv.NitroLevel + 1) * 100                       AS NitroCost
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
                v.VehicleClass,
                COALESCE(CAST(v.TopSpeed AS FLOAT), 120.0)       AS BaseSpeed,
                COALESCE(CAST(v.Handling AS FLOAT), 70.0)        AS BaseHandling,
                COALESCE(CAST(v.NitroCapacity AS FLOAT), 50.0)   AS BaseNitro,
                COALESCE(v.UnlockPriceCoins, 0)                  AS Price,
                CAST(CASE WHEN EXISTS (
                    SELECT 1 FROM PlayerVehicles pv
                    WHERE pv.VehicleId = v.VehicleId AND pv.PlayerId = @PlayerId
                ) THEN 1 ELSE 0 END AS BIT)                      AS Owned
            FROM Vehicles v
            ORDER BY Owned, Price, CarId;", conn);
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

    public int BuyCar(int playerId, int carId)
    {
        object? result = DbHelper.ExecuteScalar("dbo.sp_BuyCar",
            DbHelper.Param("@PlayerId", playerId), DbHelper.Param("@CarId", carId));
        return result is int purchasedId
            ? purchasedId
            : throw new InvalidOperationException("The purchase could not be confirmed.");
    }

    public void EquipCar(int playerId, int playerCarId)
    {
        using var conn = DbHelper.GetConnection();
        conn.Open();
        using var equipCmd = new SqlCommand(@"
            SET XACT_ABORT ON;
            BEGIN TRANSACTION;
            DECLARE @Player INT = (SELECT PlayerId FROM Players WITH (UPDLOCK) WHERE PlayerId = @PlayerId);
            IF NOT EXISTS (SELECT 1 FROM PlayerVehicles WHERE PlayerId = @PlayerId AND PlayerVehicleId = @Id)
                THROW 50031, 'This car is no longer in your garage.', 1;
            UPDATE PlayerVehicles
            SET IsEquipped = CASE WHEN PlayerVehicleId = @Id THEN 1 ELSE 0 END
            WHERE PlayerId = @PlayerId;
            COMMIT TRANSACTION;", conn);
        equipCmd.Parameters.AddWithValue("@Id", playerCarId);
        equipCmd.Parameters.AddWithValue("@PlayerId", playerId);
        equipCmd.ExecuteNonQuery();
    }

    public void UpgradeCar(int playerId, int playerCarId, string part)
    {
        DbHelper.ExecuteNonQuery("dbo.sp_UpgradeCar",
            DbHelper.Param("@PlayerId", playerId),
            DbHelper.Param("@PlayerCarId", playerCarId),
            DbHelper.Param("@Part", SqlDbType.NVarChar, part, 8));
    }

    public void SellCar(int playerId, int playerCarId)
    {
        using var conn = DbHelper.GetConnection();
        conn.Open();
        using var cmd = new SqlCommand(@"
            SET XACT_ABORT ON;
            BEGIN TRANSACTION;
            DECLARE @Player INT = (SELECT PlayerId FROM Players WITH (UPDLOCK) WHERE PlayerId = @PlayerId);
            IF (SELECT COUNT(*) FROM PlayerVehicles WHERE PlayerId = @PlayerId) <= 1
                THROW 50034, 'You cannot sell your last car.', 1;
            DECLARE @Refund INT, @WasEquipped BIT;
            SELECT @Refund = v.UnlockPriceCoins / 2, @WasEquipped = pv.IsEquipped
            FROM PlayerVehicles pv JOIN Vehicles v ON v.VehicleId = pv.VehicleId
            WHERE pv.PlayerVehicleId = @Id AND pv.PlayerId = @PlayerId;
            IF @Refund IS NULL THROW 50031, 'This car is no longer in your garage.', 1;
            DELETE FROM PlayerVehicles WHERE PlayerVehicleId = @Id AND PlayerId = @PlayerId;
            UPDATE Players SET Coins = Coins + @Refund WHERE PlayerId = @PlayerId;
            IF @WasEquipped = 1
                UPDATE PlayerVehicles SET IsEquipped = 1
                WHERE PlayerVehicleId = (SELECT MIN(PlayerVehicleId) FROM PlayerVehicles WHERE PlayerId = @PlayerId);
            COMMIT TRANSACTION;", conn);
        cmd.Parameters.AddWithValue("@Id", playerCarId);
        cmd.Parameters.AddWithValue("@PlayerId", playerId);
        cmd.ExecuteNonQuery();
    }
}
