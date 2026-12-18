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
        // level 1 has few hurdles (about every 110 m); every level adds more, down to every 45 m
        double spacing = Math.Max(45, 125 - levelNumber * 15);
        int toughCount = (int)((track.LengthMeters - 280) / spacing);
        if (toughCount <= 0) return hurdles;

        double start = 140;
        double end = track.LengthMeters - 140;
        double span = end - start;

        for (int i = 0; i < toughCount; i++)
        {
            // hurdles get closer together towards the finish
            double position = start + span * Math.Pow((i + rng.NextDouble() * 0.15) / toughCount, 0.9);
            int lane = rng.Next(Track.LaneCount);
            hurdles.Add(CreateRandom(levelNumber + 2, position, lane, rng));   // no footballs or cutters
        }
        for (double pos = 220; pos < track.LengthMeters - 200; pos += 210)   // power-ups
        {
            int pl = rng.Next(Track.LaneCount);
            hurdles.Add(rng.Next(3) switch
            {
                0 => new ShieldPickup(pos, pl),
                1 => new MagnetPickup(pos, pl),
                _ => (Hurdle)new HeartPickup(pos, pl)
            });
        }
        return hurdles;
    }

    private static Hurdle CreateRandom(int level, double position, int lane, Random rng)
    {
        int types = 8;   // har level par moving hurdles bhi

        return rng.Next(types) switch
        {
            0 => (Hurdle)new TyreHurdle(position, lane),
            1 => new OilPatch(position, lane),
            2 => new StoppedCarHurdle(position, lane),
            3 => new HammerHurdle(position, lane),
            4 => new SlidingBarrier(position, lane),
            5 => new TruckHurdle(position, lane),
            6 => new LaserGate(position, lane),
            7 => new BoostPad(position, lane),
            _ => new TyreHurdle(position, lane)
        };
    }
}