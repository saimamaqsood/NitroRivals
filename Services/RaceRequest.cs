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

    /// <summary>Number of AI rivals. 3 normally; cups: Bronze 4, Silver 3, Gold 2.</summary>
    public int Rivals { get; set; } = 3;
}

public static class RaceSetup
{
    public static RaceEngine Build(RaceRequest request, out int carId)
    {
        carId = 1;

        string trackName = string.IsNullOrWhiteSpace(request.TrackName) ? "City Circuit" : request.TrackName;
        double lengthMeters = request.LengthMeters > 0 ? request.LengthMeters : 1500.0;
        int corners = Math.Max(0, request.CornerCount);
        int hurdleCount = Math.Max(0, request.HurdleCount);
        int levelNumber = Math.Max(1, request.LevelNumber);
        int difficulty = Math.Clamp(request.AiDifficulty, 1, 10);
        int hurdleDifficulty = Math.Max(levelNumber, difficulty);

        // One lane per car: Bronze 5 cars = 5 lanes, Silver 4 = 4 lanes, Gold 3 = 3 lanes.
        // Every other mode keeps 3 rivals and 4 lanes.
        int rivals = request.Mode == RaceModes.Cup ? Math.Clamp(request.Rivals, 2, 4) : 3;
        Track.LaneCount = rivals + 1;

        // Cup-only overrides: longer tracks, trickier corners, and guaranteed hurdles.
        if (request.Mode == RaceModes.Cup)
        {
            (lengthMeters, corners, hurdleCount, hurdleDifficulty) = rivals switch
            {
                4 => (Math.Max(lengthMeters, 2000.0), Math.Max(corners, 5), Math.Max(hurdleCount, 8), Math.Max(hurdleDifficulty, 3)),   // Bronze
                3 => (Math.Max(lengthMeters, 3200.0), Math.Max(corners, 8), Math.Max(hurdleCount, 15), Math.Max(hurdleDifficulty, 6)),  // Silver
                _ => (Math.Max(lengthMeters, 4500.0), Math.Max(corners, 12), Math.Max(hurdleCount, 24), Math.Max(hurdleDifficulty, 9))  // Gold
            };
        }

        var track = new Track(trackName, lengthMeters, corners);
        var hurdles = request.Mode == RaceModes.Level
            ? HurdleSpawner.CreateCareer(track, levelNumber)
            : request.Mode == RaceModes.Cup
                ? HurdleSpawner.CreateCup(track, hurdleCount, hurdleDifficulty, rivals)
                : HurdleSpawner.Create(track, hurdleCount,
                    hurdleDifficulty,
                    request.Mode == RaceModes.TimeTrial ? new Random(request.TrackId) : null);
        var context = new RaceContext(track, hurdles);
        PopulateCoins(context);

        Vehicle playerCar = LoadEquippedVehicle(ref carId);
        var player = new PlayerDriver("Player", playerCar);

        var drivers = new List<IDriver> { player };

        if (request.Mode != RaceModes.TimeTrial)
        {
            for (int i = 1; i <= rivals; i++)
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
