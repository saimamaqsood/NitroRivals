using NitroRivals.Drivers;
using NitroRivals.Models;

namespace NitroRivals.Services;

public class RaceEngine
{
    private const double FinishSpacing = 10;
    private readonly List<IDriver> _drivers;
    private readonly Dictionary<IDriver, (int Lane, double Distance)> _stoppedRivals = new();
    private int _rivalDamage;
    private double _contactCooldown;
    private bool _rivalsSettled;

    public RaceRequest Request { get; }
    public RaceContext Context { get; }
    public PlayerDriver Player { get; }
    public int PlayerCarId { get; }
    public IReadOnlyList<IDriver> Drivers => _drivers;
    public double Elapsed { get; private set; }
    public bool IsCrashed { get; private set; }
    public const int MaxLives = 3;
    public int Lives => Math.Max(0, MaxLives - Player.HurdlesHit - _rivalDamage);
    public string? CrashReason { get; private set; }
    public double ContactFlash => _contactCooldown;
    public bool IsFinished => Player.IsFinished || IsCrashed;
    public int CoinsCollected { get; private set; }

    public (int Lane, double Distance) GetDisplayPosition(IDriver driver) =>
        _stoppedRivals.TryGetValue(driver, out var stop) ? stop : (driver.Lane, driver.Distance);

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
        if (request.Mode == RaceModes.TimeTrial)
        {
            _drivers = drivers
                .Where(d => d is PlayerDriver)
                .ToList();

            if (!_drivers.Contains(player))
                _drivers.Add(player);
        }
        else
        {
            _drivers = drivers;
        }

        // Start grid: player in lane 2.
        Player.SetLane(1);

        // Rivals take every other lane (3 rivals on 4 lanes, 4 rivals on 5 lanes).
        int[] rivalLanes = Enumerable.Range(0, Track.LaneCount)
            .Where(l => l != 1)
            .ToArray();
        var rivals = _drivers.OfType<AiDriver>().ToList();

        for (int i = 0; i < rivals.Count; i++)
        {
            rivals[i].SetLane(rivalLanes[i % rivalLanes.Length]);
        }
    }

    public void Tick(double dt)
    {
        if (IsFinished || dt <= 0) return;

        Elapsed += dt;
        _contactCooldown = Math.Max(0, _contactCooldown - dt);
        double playerBefore = Player.Distance;

        foreach (var hurdle in Context.Hurdles)
        {
            hurdle.Update(Elapsed);
        }

        int hitsBefore = Player.HurdlesHit;

        foreach (var driver in _drivers)
        {
            UpdateDriver(driver, dt);
        }

        if (_drivers.Any(d => d is AiDriver))
        {
            KeepRivalsApart();
        }

        if (Player.HurdlesHit > hitsBefore)
        {
            CoinsCollected = Math.Max(0, CoinsCollected - 5 * (Player.HurdlesHit - hitsBefore));
            if (Lives == 0)
            {
                IsCrashed = true;
                CrashReason = $"Last life lost to {Player.LastHitHurdle}.";
            }
        }

        if (!IsFinished) CheckCarCollisions();
        if (!IsCrashed) CheckCoinPickups(playerBefore);
<<<<<<< HEAD
        UpdateRivalStops();
    }

    private void UpdateRivalStops()
    {
        var arriving = _drivers.OfType<AiDriver>()
            .Where(d => IsFinished || (d.IsFinished && !_stoppedRivals.ContainsKey(d)));
        if (!arriving.Any()) return;

        var occupied = new HashSet<int>();
        if (IsFinished)
        {
            // Reserve the player's lane on the final frame, even if an AI raced in it earlier.
            occupied.Add(Player.Lane);
        }
        else
        {
            foreach (var stop in _stoppedRivals.Values)
                occupied.Add(stop.Lane);
        }

        // Keep race distances at the finish line for scoring. Parking positions are for rendering.
        foreach (var rival in arriving
            .OrderBy(d => d.IsFinished ? d.FinishTime : double.PositiveInfinity)
            .ThenByDescending(d => d.Distance))
        {
            int preferred = GetDisplayPosition(rival).Lane;
            int lane = Enumerable.Range(0, Track.LaneCount)
                .Where(l => !occupied.Contains(l))
                .OrderBy(l => Math.Abs(l - preferred))
                .FirstOrDefault(preferred);
            occupied.Add(lane);
            double distance = rival.IsFinished ? Context.Track.LengthMeters + FinishSpacing : rival.Distance;
            _stoppedRivals[rival] = (lane, distance);
=======

        // The player just crossed the line: let the rivals finish too,
        // so every one of them gets a real finish time and position.
        if (Player.IsFinished && !_rivalsSettled)
        {
            SettleRivals();
        }
    }

    private void UpdateDriver(IDriver driver, double dt)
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

    private void SettleRivals()
    {
        _rivalsSettled = true;

        const double step = 0.05;
        const int maxSteps = 4000;   // 200 seconds safety limit
        double t = Elapsed;

        for (int i = 0; i < maxSteps; i++)
        {
            var running = _drivers
                .OfType<AiDriver>()
                .Where(a => !a.IsFinished)
                .ToList();

            if (running.Count == 0) break;

            t += step;

            foreach (var hurdle in Context.Hurdles)
            {
                hurdle.Update(t);
            }

            foreach (var ai in running)
            {
                UpdateDriver(ai, step);
            }

            KeepRivalsApart();
>>>>>>> origin/main
        }
    }

    private IDriver? CarNear(IDriver me, int lane)
    {
        return _drivers.FirstOrDefault(o =>
            !ReferenceEquals(o, me) &&
            !o.IsFinished && o.Lane == lane &&
            Math.Abs(o.Distance - me.Distance) < 9);
    }

    /// <summary>
    /// Rivals never drive into or through another car:
    /// they overtake or slow down.
    /// </summary>
    private void KeepRivalsApart()
    {
        foreach (var ai in _drivers
            .OfType<AiDriver>().Where(a => !a.IsFinished)
            .OrderByDescending(a => a.Distance))
        {
            var ahead = _drivers.FirstOrDefault(o =>
                !ReferenceEquals(o, ai) &&
                !o.IsFinished && o.Lane == ai.Lane &&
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
        if (Player.IsJumping || _contactCooldown > 0) return;

        foreach (var other in _drivers)
        {
            if (ReferenceEquals(other, Player) || other.IsFinished) continue;

            if (other.Lane == Player.Lane &&
                Math.Abs(other.Distance - Player.Distance) < 4.5)
            {
                double relativeSpeed = Math.Abs(other.Speed - Player.Speed);
                Player.Bump(relativeSpeed);
                _contactCooldown = 1.25;
                if (relativeSpeed >= 22 && ++_rivalDamage >= MaxLives - Player.HurdlesHit)
                {
                    IsCrashed = true;
                    CrashReason = "Last life lost in a high-speed collision with a rival.";
                }
                break;
            }
        }
    }

    private void CheckCoinPickups(double before)
    {
        foreach (var coin in Context.Coins)
        {
            if (coin.IsCollected) continue;

            if (coin.Lane == Player.Lane &&
                coin.Distance >= before - 2.2 &&
                coin.Distance <= Player.Distance + 2.2)
            {
                coin.IsCollected = true;
                CoinsCollected += coin.Value;
            }
        }
    }

    public int GetPosition(IDriver target)
    {
        var ordered = _drivers
            .OrderBy(d => d.FinishTime > 0 ? 0 : 1)
            .ThenBy(d => d.FinishTime > 0 ? d.FinishTime : double.MaxValue)
            .ThenByDescending(d => d.Distance)
            .ToList();

        int index = ordered.IndexOf(target);

        return index >= 0 ? index + 1 : 1;
    }
}