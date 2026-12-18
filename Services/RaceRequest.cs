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
    public int? PersonalBestMs { get; set; }
}

public static class RaceSetup
{
    public static RaceEngine Build(RaceRequest request, out int carId)
    {
        carId = 1;

        string trackName = string.IsNullOrWhiteSpace(request.TrackName) ? "City Circuit" : request.TrackName;
        double lengthMeters = request.LengthMeters > 0 ? request.LengthMeters : 1500.0;
        int corners = Math.Max(0, request.CornerCount);
        int levelNumber = Math.Max(1, request.LevelNumber);
        int difficulty = Math.Clamp(request.AiDifficulty, 1, 10);

        var track = new Track(trackName, lengthMeters, corners);
        var hurdles = request.Mode == RaceModes.Level
            ? HurdleSpawner.CreateCareer(track, levelNumber)
            : HurdleSpawner.Create(track, Math.Max(0, request.HurdleCount),
                Math.Max(levelNumber, difficulty),
                request.Mode == RaceModes.TimeTrial ? new Random(request.TrackId) : null);
        var context = new RaceContext(track, hurdles);
        PopulateCoins(context);

        Vehicle playerCar = LoadEquippedVehicle(ref carId);
        var player = new PlayerDriver("Player", playerCar);

        var drivers = new List<IDriver> { player };

        if (request.Mode != RaceModes.TimeTrial)
        {
            for (int i = 1; i <= 3; i++)
            {
                Vehicle aiCar = VehicleFactory.Create("Muscle", $"Rival {i}", 195, 75, 50);
                drivers.Add(new AiDriver($"Rival {i}", aiCar, difficulty));
            }
        }

        return new RaceEngine(request, context, player, drivers, carId);
    }

    private static void PopulateCoins(RaceContext context)
    {
        context.Coins.Clear();
        const double step = 10.0;
        int id = 1;

        for (double d = 25.0; d < context.Track.LengthMeters - 20.0; d += step)
        {
            int lane = ((id - 1) / 4 + 1) % Track.LaneCount;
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
                DataTable garage = new GarageRepository().GetGarage(Session.Id);
                DataRow? equipped = garage.AsEnumerable().FirstOrDefault(r =>
                    r.Table.Columns.Contains("IsEquipped") &&
                    r["IsEquipped"] != DBNull.Value &&
                    Convert.ToBoolean(r["IsEquipped"]))
                    ?? garage.AsEnumerable().FirstOrDefault();

                if (equipped != null)
                {
                    if (equipped.Table.Columns.Contains("CarId") && equipped["CarId"] != DBNull.Value)
                        carId = Convert.ToInt32(equipped["CarId"]);

                    return VehicleFactory.FromRow(equipped);
                }
            }
        }
        catch
        {
            // Fall back to default vehicle if garage lookup fails
        }

        return VehicleFactory.Create("Sports", "Apex GT", 210, 80, 60);
    }
}
