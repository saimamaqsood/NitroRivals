using NitroRivals.Forms;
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
        int toughCount = (int)((track.LengthMeters - 280) / 45);   // one after another, about every 45 m
        if (toughCount <= 0) return hurdles;

        double start = 140;
        double end = track.LengthMeters - 140;
        double span = end - start;

        for (int i = 0; i < toughCount; i++)
        {
            // hurdles get closer together towards the finish
            double position = start + span * Math.Pow((i + rng.NextDouble() * 0.15) / toughCount, 0.9);
            int lane = rng.Next(Track.LaneCount);
            double part = position / track.LengthMeters;
            bool footballs = part > 0.25 && part < 0.36;   // only one football zone

            if (footballs && Scene3D.IsCup)
            {
                // Cup only: a group of 3 balls, one lane stays free so the car can pass
                int free = rng.Next(Track.LaneCount);
                int placed = 0;
                for (int l = 0; l < Track.LaneCount && placed < 3; l++)
                {
                    if (l == free) continue;
                    hurdles.Add(new BallHurdle(position + placed * 2, l, placed % 2 == 0));
                    placed++;
                }
            }
            else if (footballs)     // other modes stay exactly as before
            {
                for (int k = 0; k < 5; k++)
                    hurdles.Add(new BallHurdle(position + k * 8, (lane + k) % Track.LaneCount, k % 2 == 0));
            }
            else if (part > 0.46 && part < 0.64)    // a few giant cutters in the tunnel
            {
                if (i % 2 == 0) hurdles.Add(new FanHurdle(position, lane));
            }
            else
                hurdles.Add(CreateRandom(levelNumber + 2, position, lane, rng));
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