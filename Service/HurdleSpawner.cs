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
        double margin = Math.Min(140, track.LengthMeters * 0.2);
        double span = track.LengthMeters - 2 * margin;
        int difficulty = Math.Clamp(levelNumber, 1, 10);
        double minSpacing = 85 - 5 * difficulty;
        int count = Math.Clamp(hurdleCount, 0, (int)(span / minSpacing));

        for (int i = 0; i < count; i++)
        {
            double position = margin + span * (i + 0.35 + rng.NextDouble() * 0.3) / count;
            int lane = rng.Next(Track.LaneCount);
            double part = position / track.LengthMeters;
            if (i % 6 == 2)
                hurdles.Add(new BoostPad(position, lane));
            else if (difficulty >= 4 && part is > 0.25 and < 0.38)
                hurdles.Add(new BallHurdle(position, lane, i % 2 == 0));
            else if (difficulty >= 7 && part is > 0.46 and < 0.64)
                hurdles.Add(new FanHurdle(position, lane));
            else
                hurdles.Add(CreateRandom(difficulty, position, lane, rng));
        }
        return hurdles;
    }

    private static Hurdle CreateRandom(int level, double position, int lane, Random rng)
    {
        int types = level <= 3 ? 3 : level <= 6 ? 5 : 7;

        return rng.Next(types) switch
        {
            0 => (Hurdle)new TyreHurdle(position, lane),
            1 => new OilPatch(position, lane),
            2 => new StoppedCarHurdle(position, lane),
            3 => new HammerHurdle(position, lane),
            4 => new SlidingBarrier(position, lane),
            5 => new TruckHurdle(position, lane),
            6 => new LaserGate(position, lane),
            _ => new TyreHurdle(position, lane)
        };
    }
}
