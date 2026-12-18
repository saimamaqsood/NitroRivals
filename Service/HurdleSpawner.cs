
using NitroRivals.Hurdles;
using NitroRivals.Models;

namespace NitroRivals.Services;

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

        double start = 140;
        double end = track.LengthMeters - 140;
        double span = end - start;

        // LEVEL 2: DESERT HAZARDS
        if (levelNumber == 2)
        {
            if (span > 0)
            {
                // More hazards and closer spacing for a harder desert level.
                int count = Math.Max(14, hurdleCount * 2);
                double spacing = span / count;

                for (int i = 0; i < count; i++)
                {
                    double position = start + i * spacing
                        + rng.NextDouble() * Math.Min(12, spacing * 0.25);

                    int lane = rng.Next(Track.LaneCount);

                    switch (i % 4)
                    {
                        case 0:
                            hurdles.Add(new BallHurdle(position, lane, true));
                            break;

                        case 1:
                            hurdles.Add(new FallingRockHurdle(position, lane));
                            break;

                        case 2:
                            hurdles.Add(new SandstormHurdle(position, lane));
                            break;

                        case 3:
                            hurdles.Add(new BallHurdle(position, lane, true));
                            break;
                    }
                }

                // Two tunnel sections. The Giant Cutter is deliberately
                // spawned inside each cave, not outside it.
                for (int i = 0; i < 2; i++)
                {
                    double cavePosition = start + span * (0.30 + i * 0.38);
                    int caveLane = 1;

                    hurdles.Add(new CaveHurdle(cavePosition, caveLane));
                    hurdles.Add(new FanHurdle(cavePosition + 32, caveLane));

                    // Add an extra hazard near the tunnel exit.
                    hurdles.Add(new FallingRockHurdle(
                        cavePosition + 76,
                        rng.Next(Track.LaneCount)));
                }
            }
        }
        else
        {
            // ORIGINAL LEVEL 1 SPAWNING LOGIC
            double spacing = Math.Max(45, 125 - levelNumber * 15);

            int toughCount = (int)(
                (track.LengthMeters - 280) / spacing);

            if (toughCount > 0)
            {
                for (int i = 0; i < toughCount; i++)
                {
                    double position = start + span * Math.Pow(
                        (i + rng.NextDouble() * 0.15) / toughCount,
                        0.9);

                    int lane = rng.Next(Track.LaneCount);

                    hurdles.Add(
                        CreateRandom(levelNumber + 2, position, lane, rng));
                }
            }

            // ORIGINAL LEVEL 1 BOOST PADS
            if (levelNumber == 1 && span > 0)
            {
                for (int i = 1; i <= 3; i++)
                {
                    double boostPosition = start + span * i / 4.0;

                    hurdles.Add(new BoostPad(boostPosition, 1));
                }
            }
        }

        // PICKUPS
        for (double pos = 220;
             pos < track.LengthMeters - 200;
             pos += 210)
        {
            int pl = rng.Next(3);

            hurdles.Add(rng.Next(3) switch
            {
                0 => new ShieldPickup(pos, pl),
                1 => new MagnetPickup(pos, pl),
                _ => new HeartPickup(pos, pl)
            });
        }

        return hurdles;
    }

    private static Hurdle CreateRandom(
        int level,
        double position,
        int lane,
        Random rng)
    {
        return rng.Next(8) switch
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

