using NitroRivals.Hurdles;
using NitroRivals.Models;

namespace NitroRivals.Services;

/// <summary>Places hurdles along a track. Higher levels add more variety and density.</summary>
public static class HurdleSpawner
{
    public static List<Hurdle> Create(Track track, int hurdleCount, int levelNumber, Random? rng = null)
    {
        rng ??= new Random();
        var hurdles = new List<Hurdle>();
        int toughCount = Math.Max(14, (int)Math.Ceiling(hurdleCount * 1.6));
        if (toughCount <= 0) return hurdles;

        double start = 140;
        double end = track.LengthMeters - 140;
        double slot = (end - start) / toughCount;

        for (int i = 0; i < toughCount; i++)
        {
            double position = start + slot * i + rng.NextDouble() * slot * 0.55;
            int lane = rng.Next(Track.LaneCount);
            hurdles.Add(CreateRandom(levelNumber + 2, position, lane, rng));
        }
        return hurdles;
    }

    private static Hurdle CreateRandom(int level, double position, int lane, Random rng)
    {
        int types = level <= 3 ? 2 : 3;

        return rng.Next(types) switch
        {
            0 => (Hurdle)new TyreHurdle(position, lane),
            1 => new OilPatch(position, lane),
            _ => new StoppedCarHurdle(position, lane)
        };
    }
}