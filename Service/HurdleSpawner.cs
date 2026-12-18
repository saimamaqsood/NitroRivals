
using NitroRivals.Hurdles;
using NitroRivals.Models;

namespace NitroRivals.Services;

/// <summary>
/// Places hurdles along the track.
/// Level 1 has fewer and easier hurdles.
/// Other levels keep their original obstacle generation.
/// </summary>
public static class HurdleSpawner
{
    public static List<Hurdle> Create(
        Track track,
        int hurdleCount,
        int levelNumber,
        Random? rng = null)
    {
        rng ??= new Random();

        var hurdles = new List<Hurdle>();

        // LEVEL 1: Only 3 simple hurdles.
        if (levelNumber == 1)
        {
            int count = 3;

            double start = 250;
            double end = track.LengthMeters - 250;

            if (end <= start)
                return hurdles;

            for (int i = 0; i < count; i++)
            {
                double position =
                    start + (end - start) * (i + 1) / (count + 1);

                int lane = rng.Next(Track.LaneCount);

                switch (i)
                {
                    case 0:
                        hurdles.Add(new TyreHurdle(position, lane));
                        break;

                    case 1:
                        hurdles.Add(new OilPatch(position, lane));
                        break;

                    case 2:
                        hurdles.Add(new BoostPad(position, lane));
                        break;
                }
            }

            return hurdles;
        }

        // LEVEL 2 AND ABOVE: Original obstacle generation.
        int toughCount = (int)((track.LengthMeters - 280) / 45);

        if (toughCount <= 0)
            return hurdles;

        double normalStart = 140;
        double normalEnd = track.LengthMeters - 140;
        double span = normalEnd - normalStart;

        for (int i = 0; i < toughCount; i++)
        {
            double position = normalStart +
                span * Math.Pow(
                    (i + rng.NextDouble() * 0.15) / toughCount,
                    0.9);

            int lane = rng.Next(Track.LaneCount);

            double part = position / track.LengthMeters;

            // bool footballs = part > 0.25 && part < 0.36;

            // if (footballs)
            // {
            //     for (int k = 0; k < 5; k++)
            //     {
            //         hurdles.Add(
            //             new BallHurdle(
            //                 position + k * 8,
            //                 (lane + k) % Track.LaneCount,
            //                 k % 2 == 0));
            //     }
            // }
            // else if (part > 0.46 && part < 0.64)
            // {
            //     if (i % 2 == 0)
            //         hurdles.Add(new FanHurdle(position, lane));
            // }
            // else
            // {
                hurdles.Add(
                    CreateRandom(levelNumber + 2, position, lane, rng));
            // }
        }

        return hurdles;
    }

    private static Hurdle CreateRandom(
        int level,
        double position,
        int lane,
        Random rng)
    {
        int types = 8;

        return rng.Next(types) switch
        {
            0 => new TyreHurdle(position, lane),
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


