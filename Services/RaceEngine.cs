using NitroRivals.Drivers;
using NitroRivals.Models;

namespace NitroRivals.Services;

public class RaceEngine
{
    private const double FinishSpacing = 10;
    private const double CarSpacing = 9;
    private readonly List<IDriver> _drivers;
    private readonly Dictionary<IDriver, (int Lane, double Distance)> _stoppedRivals = new();
    private int _rivalDamage;
    private double _contactCooldown;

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

        // Advance the leaders first so following cars can use their new positions.
        foreach (var driver in _drivers.OrderByDescending(d => d.Distance))
        {
            UpdateDriver(driver, dt);
        }

        if (Player.HurdlesHit > hitsBefore)
        {
            CoinsCollected = Math.Max(0, CoinsCollected - 5 * (Player.HurdlesHit - hitsBefore));
            if (Lives == 0 && !IsCrashed)
            {
                IsCrashed = true;
                CrashReason = $"Last life lost to {Player.LastHitHurdle}.";
            }
        }

        if (!IsCrashed) CheckCoinPickups(playerBefore);
        UpdateRivalStops();
    }

    public void MovePlayerLane(int delta)
    {
        int lane = Player.Lane + delta;
        if (!IsFinished && LaneIsClear(Player, lane, Player.Distance))
            Player.MoveLane(delta);
    }

    private void UpdateDriver(IDriver driver, double dt)
    {
        if (driver is DriverBase car && !car.IsFinished)
        {
            car.Update(dt, Context,
                lane => LaneIsClear(car, lane, car.Distance),
                speed => LimitSpeedForTraffic(car, speed, dt));
        }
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
        }
    }

    private bool LaneIsClear(IDriver car, int lane, double endDistance)
    {
        if (lane < 0 || lane >= Track.LaneCount || lane == car.Lane)
            return false;

        // Check every lane crossed, including the destination.
        int direction = Math.Sign(lane - car.Lane);
        for (int crossed = car.Lane + direction; crossed != lane + direction; crossed += direction)
        {
            if (_drivers.Any(other => !other.IsFinished && other.Lane == crossed &&
                other.Distance > car.Distance - CarSpacing && other.Distance < endDistance + CarSpacing))
                return false;
        }
        return true;
    }

    private double LimitSpeedForTraffic(DriverBase car, double speed, double dt)
    {
        double endDistance = car.Distance + speed * dt;
        IDriver? leader = null;
        foreach (var other in _drivers)
        {
            if (!ReferenceEquals(car, other) && !other.IsFinished && other.Lane == car.Lane &&
                other.Distance >= car.Distance && other.Distance < endDistance + CarSpacing &&
                (leader is null || other.Distance < leader.Distance))
                leader = other;
        }
        if (leader is null) return speed;

        if (car is AiDriver)
        {
            for (int offset = -1; offset <= 1; offset += 2)
            {
                int lane = car.Lane + offset;
                if (!LaneIsClear(car, lane, endDistance)) continue;
                car.SetLane(lane);
                return speed;
            }
        }
        else if (ReferenceEquals(car, Player) && _contactCooldown <= 0)
        {
            double relativeSpeed = Math.Max(0, speed - leader.Speed);
            if (relativeSpeed >= 2)
            {
                Player.Bump(relativeSpeed);
                _contactCooldown = 1.25;
                if (relativeSpeed >= 22 && ++_rivalDamage >= MaxLives - Player.HurdlesHit)
                {
                    IsCrashed = true;
                    CrashReason = "Last life lost in a high-speed collision with a rival.";
                }
            }
        }

        // Separate cars on every tick, even while the impact effect is on cooldown.
        return Math.Max(0, (leader.Distance - CarSpacing - car.Distance) / dt);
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
