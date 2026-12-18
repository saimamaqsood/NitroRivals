using System.Data;
using NitroRivals.Drivers;
using NitroRivals.Hurdles;
using NitroRivals.Models;
using NitroRivals.Repositories;

namespace NitroRivals.Services;

public static class RaceModes
{
    public const string Quick = "QuickRace";
    public const string QuickRace = "QuickRace";
    public const string TimeTrial = "TimeTrial";
    public const string Level = "Level";
    public const string Cup = "Cup";
}

public class RaceRequest
{
    public string Mode { get; set; } = RaceModes.QuickRace;
    public string Title { get; set; } = "Nitro Rivals Race";
    public int TrackId { get; set; }
    public string TrackName { get; set; } = "City Circuit";
    public double LengthMeters { get; set; } = 1500.0;
    public int CornerCount { get; set; } = 6;
    public int HurdleCount { get; set; } = 5;
    public int AiDifficulty { get; set; } = 3;
    public int LevelNumber { get; set; } = 1;
    public int? LevelId { get; set; }
    public int? CupEntryId { get; set; }
    public int? RoundNumber { get; set; }
}

public static class RaceSetup
{
    public static RaceEngine Build(
        RaceRequest request, out int carId)
    {
        carId = 1;

        string trackName = string.IsNullOrWhiteSpace(request.TrackName)
            ? "City Circuit" : request.TrackName;

        double lengthMeters = request.LengthMeters > 0
            ? request.LengthMeters : 1500.0;

        int corners = Math.Max(0, request.CornerCount);

        int hurdleCount = request.HurdleCount > 0
            ? request.HurdleCount
            : Math.Max(4, (int)(lengthMeters / 250.0));

        int levelNumber = Math.Max(1, request.LevelNumber);

        var track = new Track(trackName, lengthMeters, corners);

        var hurdles = HurdleSpawner.Create(
            track, hurdleCount, levelNumber);

        var context = new RaceContext(track, hurdles);

        PopulateCoins(context);

        // LEVEL 2: Player always gets a desert Jeep.
        // Other levels continue using the equipped Garage vehicle.
        Vehicle playerCar = levelNumber == 2
            ? VehicleFactory.Create(
                "Jeep", "Desert 4x4", 155, 88, 65)
            : LoadEquippedVehicle(ref carId);

        var player = new PlayerDriver("Player", playerCar);

        var drivers = new List<IDriver> { player };

        if (request.Mode != RaceModes.TimeTrial)
        {
            int difficulty = Math.Clamp(request.AiDifficulty, 1, 10);

            if (levelNumber <= 2)
                difficulty = Math.Min(difficulty, 2);

            for (int i = 1; i <= 3; i++)
            {
                Vehicle aiCar;

                if (levelNumber == 2)
                {
                    // Same Jeep model; Scene3D will give each rival
                    // a different body colour.
                    double aiSpeed = 142 + i * 3;

                    aiCar = VehicleFactory.Create(
                        "Jeep",
                        $"Desert Jeep {i}",
                        aiSpeed,
                        82,
                        60);
                }
                else
                {
                    double aiSpeed = Math.Min(
                        195,
                        playerCar.BaseSpeed *
                        (0.82 + 0.03 * i + 0.04 * (levelNumber - 1)));

                    aiCar = VehicleFactory.Create(
                        "Muscle",
                        $"Rival {i}",
                        aiSpeed,
                        75,
                        50);
                }

                drivers.Add(
                    new AiDriver(
                        levelNumber == 2 ? $"Desert Rival {i}" : $"Rival {i}",
                        aiCar,
                        difficulty));
            }
        }

        return new RaceEngine(
            request, context, player, drivers, carId);
    }

    private static void PopulateCoins(RaceContext context)
    {
        context.Coins.Clear();

        double step = 10.0;
        int id = 1;

        for (double d = 25.0;
             d < context.Track.LengthMeters - 20.0;
             d += step)
        {
            int lane = (id + (int)(d / step)) % Track.LaneCount;

            context.Coins.Add(new TrackCoin
            {
                Id = id++,
                Distance = d,
                Lane = lane,
                Value = 1,
                IsCollected = false
            });
        }
    }

    private static Vehicle LoadEquippedVehicle(ref int carId)
    {
        try
        {
            if (Session.Id > 0)
            {
                DataTable garage =
                    new GarageRepository().GetGarage(Session.Id);

                DataRow? equipped =
                    garage.AsEnumerable().FirstOrDefault(r =>
                        r.Table.Columns.Contains("IsEquipped") &&
                        r["IsEquipped"] != DBNull.Value &&
                        Convert.ToBoolean(r["IsEquipped"]))
                    ?? garage.AsEnumerable().FirstOrDefault();

                if (equipped != null)
                {
                    if (equipped.Table.Columns.Contains("CarId") &&
                        equipped["CarId"] != DBNull.Value)
                    {
                        carId = Convert.ToInt32(equipped["CarId"]);
                    }

                    return VehicleFactory.FromRow(equipped);
                }
            }
        }
        catch
        {
            // Use default vehicle if Garage lookup fails.
        }

        return VehicleFactory.Create(
            "Sports", "Apex GT", 200, 80, 60);
    }
}