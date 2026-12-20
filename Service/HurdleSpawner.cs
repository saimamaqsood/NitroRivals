using NitroRivals.Hurdles;
using NitroRivals.Models;

namespace NitroRivals.Services;

/// <summary>Places hurdles along a track. Higher levels add more variety and density.</summary>
public static class HurdleSpawner
{
    public static int CareerHurdleCount(int levelNumber) => 6 + 2 * (Math.Clamp(levelNumber, 1, 10) - 1);

    public static List<Hurdle> CreateCareer(Track track, int levelNumber, Random? rng = null)
    {
        rng ??= new Random();
        int level = Math.Clamp(levelNumber, 1, 10);
        int count = CareerHurdleCount(level);
        double margin = Math.Min(140, track.LengthMeters * 0.2);
        double interval = (track.LengthMeters - 2 * margin) / count;
        var hurdles = new List<Hurdle>(count + count / 6);
        int lastLane = -1;

        for (int i = 0; i < count; i++)
        {
            double position = margin + interval * (i + 0.35 + rng.NextDouble() * 0.3);
            int lane = rng.Next(lastLane < 0 ? Track.LaneCount : Track.LaneCount - 1);
            if (lastLane >= 0 && lane >= lastLane) lane++;
            hurdles.Add(CreateObstacle(track, level, position, lane, i, rng));
            if ((i + 1) % 6 == 0 && i < count - 1 && interval >= 24)
                hurdles.Add(new BoostPad(margin + interval * (i + 1), (lane + 1) % Track.LaneCount));
            lastLane = lane;
        }
        return hurdles;
    }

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
            if (i % 6 == 2)
                hurdles.Add(new BoostPad(position, lane));
            else
                hurdles.Add(CreateObstacle(track, difficulty, position, lane, i, rng));
        }
        return hurdles;
    }

    /// <summary>
    /// Cup-specific spawner: fewer boost pads, guaranteed obstacles, and trickier
    /// lane/combo patterns for Bronze (rivals=4), Silver (rivals=3), and Gold (rivals=2).
    /// </summary>
    public static List<Hurdle> CreateCup(Track track, int hurdleCount, int difficultyLevel, int rivals, Random? rng = null)
    {
        rng ??= new Random();
        var hurdles = new List<Hurdle>();
        double margin = Math.Min(160, track.LengthMeters * 0.12);
        double span = Math.Max(100, track.LengthMeters - 2 * margin);
        int difficulty = Math.Clamp(difficultyLevel, 1, 10);
        int count = Math.Max(1, hurdleCount);

        int boostInterval = rivals switch
        {
            4 => 8,   // Bronze: occasional boost pad
            3 => 12,  // Silver: rare boost pad
            _ => 999  // Gold: no free boost pads
        };

        int lastLane = -1;

        for (int i = 0; i < count; i++)
        {
            double position = margin + span * (i + 0.25 + rng.NextDouble() * 0.5) / count;
            int lane = rng.Next(Track.LaneCount);
            if (Track.LaneCount > 1 && lane == lastLane)
                lane = (lane + 1) % Track.LaneCount;

            if (i > 0 && i % boostInterval == 0)
            {
                hurdles.Add(new BoostPad(position, lane));
            }
            else
            {
                hurdles.Add(CreateObstacle(track, difficulty, position, lane, i, rng));

                // Silver & Gold cups add tricky adjacent-lane follow-ups
                bool addFollowUp = (rivals == 3 && i % 4 == 2) || (rivals <= 2 && i % 2 == 1);
                if (addFollowUp && Track.LaneCount >= 2 && position + 28 < track.LengthMeters - margin * 0.5)
                {
                    int sideLane = (lane + 1) % Track.LaneCount;
                    hurdles.Add(CreateObstacle(track, difficulty, position + 28, sideLane, i + count, rng));
                }
            }

            lastLane = lane;
        }

        return hurdles;
    }

    private static Hurdle CreateObstacle(Track track, int level, double position, int lane, int index, Random rng)
    {
        double part = position / track.LengthMeters;
        if (level >= 4 && part is > 0.25 and < 0.38)
            return new BallHurdle(position, lane, index % 2 == 0);
        if (level >= 7 && part is > 0.46 and < 0.64)
            return new FanHurdle(position, lane);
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
