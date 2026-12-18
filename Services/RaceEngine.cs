
using NitroRivals.Drivers;
using NitroRivals.Models;

namespace NitroRivals.Services;

public class RaceEngine
{
    private readonly List<IDriver> _drivers;

    public RaceRequest Request { get; }
    public RaceContext Context { get; }
    public PlayerDriver Player { get; }
    public int PlayerCarId { get; }
    public IReadOnlyList<IDriver> Drivers => _drivers;
    public double Elapsed { get; private set; }
    public bool IsCrashed { get; private set; }
    public const int MaxLives = 3;
    public int Lives => Math.Max(0, MaxLives - Player.HurdlesHit);
    public bool IsFinished => Player.IsFinished || IsCrashed;
    public int CoinsCollected { get; private set; }

    public RaceEngine(
        RaceRequest request,
        RaceContext context,
        PlayerDriver player,
        List<IDriver> drivers,
        int playerCarId)
    {
        Request = request;
        Context = context;
        Player = player;
        PlayerCarId = playerCarId;

        // Time Trial is solo: exclude AI drivers.
        // Other race modes keep all their drivers.
        if (request.Mode == RaceModes.TimeTrial)
        {
            _drivers = drivers
                .Where(d => d is PlayerDriver)
                .ToList();

            // Ensure the player is included.
            if (!_drivers.Contains(player))
                _drivers.Add(player);
        }
        else
        {
            _drivers = drivers;
        }

        // Start grid: player in lane 2 of 4.
        Player.SetLane(1);

        // Assign rival lanes only in modes that have AI.
        int[] rivalLanes = { 0, 2, 3 };
        var rivals = _drivers.OfType<AiDriver>().ToList();

        for (int i = 0; i < rivals.Count; i++)
        {
            rivals[i].SetLane(rivalLanes[i % rivalLanes.Length]);
        }
    }

    public void Tick(double dt)
    {
        if (IsFinished) return;

        Elapsed += dt;

        foreach (var hurdle in Context.Hurdles)
        {
            hurdle.Update(Elapsed);
        }

        int hitsBefore = Player.HurdlesHit;

        foreach (var driver in _drivers)
        {
            int oldLane = driver.Lane;
            driver.Update(dt, Context);

            // A rival may not swerve into a car beside it.
            if (driver is AiDriver ai &&
                ai.Lane != oldLane &&
                CarNear(ai, ai.Lane) != null)
            {
                ai.SetLane(oldLane);
            }
        }

        // Keep AI racers apart only when AI drivers exist.
        if (_drivers.Any(d => d is AiDriver))
        {
            KeepRivalsApart();
        }

        // Reverse: hold Down once the car has stopped.
        if (Player.ReversePressed &&
            Player.SpeedSetting <= 0 &&
            Player.Speed < 3)
        {
            Player.HoldBehind(Player.Distance - 9 * dt, 0);
        }

        // Penalty for hitting a hurdle:
        // lose speed, 5 coins and one life.
        if (Player.HurdlesHit > hitsBefore)
        {
            Player.HoldBehind(
                Player.Distance,
                Player.Speed * 0.15);

            CoinsCollected = Math.Max(0, CoinsCollected - 5);

            if (Lives == 0)
            {
                IsCrashed = true;
            }
        }

        CheckCarCollisions();
        CheckCoinPickups();
    }

    private IDriver? CarNear(IDriver me, int lane)
    {
        return _drivers.FirstOrDefault(o =>
            !ReferenceEquals(o, me) &&
            o.Lane == lane &&
            Math.Abs(o.Distance - me.Distance) < 9);
    }

    /// <summary>
    /// Rivals never drive into or through another car:
    /// they overtake or slow down.
    /// </summary>
    private void KeepRivalsApart()
    {
        foreach (var ai in _drivers
            .OfType<AiDriver>()
            .OrderByDescending(a => a.Distance))
        {
            var ahead = _drivers.FirstOrDefault(o =>
                !ReferenceEquals(o, ai) &&
                o.Lane == ai.Lane &&
                o.Distance >= ai.Distance &&
                o.Distance - ai.Distance < 9);

            if (ahead == null) continue;

            int lane = ai.Lane;

            foreach (int other in new[] { lane - 1, lane + 1 })
            {
                if (other >= 0 &&
                    other < Track.LaneCount &&
                    CarNear(ai, other) == null)
                {
                    ai.SetLane(other);
                    break;
                }
            }

            if (ai.Lane == lane)
            {
                ai.HoldBehind(ahead.Distance - 9, ahead.Speed);
            }
        }
    }

    private void CheckCarCollisions()
    {
        if (Player.IsJumping) return;

        // In Time Trial, _drivers contains only the player,
        // so there are no rival-car collisions.
        foreach (var other in _drivers)
        {
            if (ReferenceEquals(other, Player)) continue;

            if (other.Lane == Player.Lane &&
                Math.Abs(other.Distance - Player.Distance) < 4.5)
            {
                IsCrashed = true;
                break;
            }
        }
    }

    private void CheckCoinPickups()
    {
        foreach (var coin in Context.Coins)
        {
            if (coin.IsCollected) continue;

            if (coin.Lane == Player.Lane &&
                Math.Abs(coin.Distance - Player.Distance) < 2.2)
            {
                coin.IsCollected = true;
                CoinsCollected += coin.Value;
            }
        }
    }

    public int GetPosition(IDriver target)
    {
        var ordered = _drivers
            .OrderByDescending(d => d.Distance)
            .ThenBy(d => d.FinishTime > 0
                ? d.FinishTime
                : double.MaxValue)
            .ToList();

        int index = ordered.IndexOf(target);

        return index >= 0 ? index + 1 : 1;
    }
}
