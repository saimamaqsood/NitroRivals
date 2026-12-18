using System.Data;
using NitroRivals.Models;

namespace NitroRivals.Services;

/// <summary>Builds the right Vehicle subclass from a Cars table row.</summary>
public static class VehicleFactory
{
    public static Vehicle Create(string vehicleClass, string modelName,
        double baseSpeed, double baseHandling, double baseNitro,
        int engineLevel = 0, int tireLevel = 0, int nitroLevel = 0)
    {
        double safeSpeed = double.IsFinite(baseSpeed) ? Math.Clamp(baseSpeed, 1.0, 200.0) : 120.0;
        double safeHandling = double.IsFinite(baseHandling) ? Math.Clamp(baseHandling, 1.0, 200.0) : 75.0;
        double safeNitro = double.IsFinite(baseNitro) ? Math.Clamp(baseNitro, 1.0, 200.0) : 50.0;

        string safeClass = string.IsNullOrWhiteSpace(vehicleClass) ? "Sports" : vehicleClass.Trim();
        string safeName = string.IsNullOrWhiteSpace(modelName) ? "Car" : modelName.Trim();

        Vehicle vehicle = safeClass switch
        {
            "Sports" => new SportsCar(safeName, safeSpeed, safeHandling, safeNitro),
            "Muscle" => new MuscleCar(safeName, safeSpeed, safeHandling, safeNitro),
            "Truck"  => new Truck(safeName, safeSpeed, safeHandling, safeNitro),
            _        => new SportsCar(safeName, safeSpeed, safeHandling, safeNitro)
        };

        vehicle.EngineLevel = Math.Clamp(engineLevel, 0, Vehicle.MaxUpgradeLevel);
        vehicle.TireLevel = Math.Clamp(tireLevel, 0, Vehicle.MaxUpgradeLevel);
        vehicle.NitroLevel = Math.Clamp(nitroLevel, 0, Vehicle.MaxUpgradeLevel);
        return vehicle;
    }

    public static Vehicle FromRow(DataRow row)
    {
        string vehicleClass = GetString(row, "VehicleClass", "Sports");
        string modelName = GetString(row, "ModelName", "Car");

        double baseSpeed = GetDouble(row, "BaseSpeed", 120.0);
        double baseHandling = GetDouble(row, "BaseHandling", 75.0);
        double baseNitro = GetDouble(row, "BaseNitro", 50.0);

        int engineLevel = GetInt(row, "EngineLevel", 0);
        int tireLevel = GetInt(row, "TireLevel", 0);
        int nitroLevel = GetInt(row, "NitroLevel", 0);

        return Create(vehicleClass, modelName, baseSpeed, baseHandling, baseNitro,
            engineLevel, tireLevel, nitroLevel);
    }

    private static string GetString(DataRow row, string colName, string fallback)
    {
        if (!row.Table.Columns.Contains(colName) || row[colName] == null || row[colName] == DBNull.Value)
            return fallback;
        string? val = row[colName].ToString();
        return string.IsNullOrWhiteSpace(val) ? fallback : val.Trim();
    }

    private static double GetDouble(DataRow row, string colName, double fallback)
    {
        if (!row.Table.Columns.Contains(colName) || row[colName] == null || row[colName] == DBNull.Value)
            return fallback;
        try
        {
            double val = Convert.ToDouble(row[colName]);
            return double.IsFinite(val) ? val : fallback;
        }
        catch
        {
            return fallback;
        }
    }

    private static int GetInt(DataRow row, string colName, int fallback)
    {
        if (!row.Table.Columns.Contains(colName) || row[colName] == null || row[colName] == DBNull.Value)
            return fallback;
        try
        {
            return Convert.ToInt32(row[colName]);
        }
        catch
        {
            return fallback;
        }
    }
}