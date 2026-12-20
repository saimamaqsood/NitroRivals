using NitroRivals.Models;

namespace NitroRivals.Drivers;

/// <summary>
/// Shared physics for every driver. Subclasses only decide *what they want*
/// (use nitro? change lane?) - the movement rules live here (Inheritance).
/// </summary>
public abstract class DriverBase : IDriver
{
    private const double Acceleration = 18.0;   // m/s^2
    private const double Braking = 45.0;        // m/s^2

    private readonly HashSet<Hurdle> _hitHurdles = new();
    private double _elapsed;
    private double _stunTimer;
    private double _stunMultiplier = 1.0;
    private double _padBoostTimer;
    private int _lane = 1;

    public void SetLane(int lane)
    {
        Lane = lane;
    }

    protected DriverBase(string name, Vehicle vehicle)
    {
        Name = name ?? throw new ArgumentNullException(nameof(name));
        Vehicle = vehicle ?? throw new ArgumentNullException(nameof(vehicle));
        NitroRemaining = vehicle.NitroSeconds;
    }

    public string Name { get; }
    public Vehicle Vehicle { get; }
    public double Distance { get; private set; }
    public double Speed { get; private set; }
    public bool IsNitroActive { get; private set; }
    public double NitroRemaining { get; private set; }
    public int HurdlesHit { get; private set; }
    public string? LastHitHurdle { get; private set; }
    public double HitFlashTimer { get; private set; }
    public double PadBoostTimer => _padBoostTimer;
    public bool IsFinished { get; private set; }
    public double FinishTime { get; private set; }

    public int Lane
    {
        get => _lane;
        protected set => _lane = Math.Clamp(value, 0, Track.LaneCount - 1);
    }

    /// <summary>1.0 = full vehicle speed. AI drivers go below this on low difficulty.</summary>
    protected virtual double SpeedFactor => 1.0;

    /// <summary>1.0 = perfect cornering.</summary>
    protected virtual double CornerSkill => 1.0;
    protected virtual double AccelerationFactor => 1.0;
    protected virtual bool IsBraking => false;

    protected abstract bool WantsNitro(double dt, RaceContext context);

    protected virtual void UpdateLane(double dt, RaceContext context, Func<int, bool> canChangeLane) { }

    public void Update(double dt, RaceContext context) => Update(dt, context, static _ => true, null);

    internal void Update(
        double dt, RaceContext context, Func<int, bool> canChangeLane, Func<double, double>? limitSpeed)
    {
        if (IsFinished || dt <= 0) return;
        _elapsed += dt;

        if (HitFlashTimer > 0)
            HitFlashTimer = Math.Max(0, HitFlashTimer - dt);

        UpdateLane(dt, context, canChangeLane);

        // 1. Target speed from the car's stats
        double target = Vehicle.TopSpeed * SpeedFactor;

        // 2. Nitro
        bool nitro = !IsBraking && NitroRemaining > 0 && WantsNitro(dt, context);
        IsNitroActive = nitro;
        if (nitro)
        {
            target = Vehicle.ApplyNitro(target);
            NitroRemaining = Math.Max(0, NitroRemaining - dt);
        }

        if (_padBoostTimer > 0)
        {
            target = Math.Max(target, Vehicle.TopSpeed * 1.18);
            _padBoostTimer = Math.Max(0, _padBoostTimer - dt);
        }

        // 3. Corners slow the car down
        if (context.Track.IsInCorner(Distance))
            target = Math.Min(target, Vehicle.CalculateCornerSpeed(target) * CornerSkill);

        // 4. Recent hurdle hit slows the car
        if (_stunTimer > 0)
        {
            target *= _stunMultiplier;
            _stunTimer = Math.Max(0, _stunTimer - dt);
        }

        // 5. Accelerate or brake towards the target
        if (IsBraking) target = 0;
        Speed = Speed < target
            ? Math.Min(target, Speed + Acceleration * AccelerationFactor * dt)
            : Math.Max(target, Speed - Braking * dt);

        if (limitSpeed is not null)
        {
            double trafficSpeed = limitSpeed(Speed);
            Speed = Math.Min(Speed, trafficSpeed);
        }

        double before = Distance;
        double travelSpeed = Speed;
        Distance += travelSpeed * dt;

        CheckHurdles(before, context);

        // 6. Finish line
        double length = context.Track.LengthMeters;
        if (Distance >= length)
        {
            double overshoot = Distance - length;
            FinishTime = _elapsed - (travelSpeed > 0 ? overshoot / travelSpeed : 0);
            Distance = length;
            IsFinished = true;
            IsNitroActive = false;
        }
    }

    private void CheckHurdles(double before, RaceContext context)
    {
        foreach (Hurdle h in context.Hurdles)
        {
            if (_hitHurdles.Contains(h) || h.Lane != Lane) continue;

            double startZone = h.Position - 1.5;
            double endZone = h.Position + Hurdle.Length + 1.5;
            bool overlaps = Distance >= startZone && before <= endZone;
            if (!overlaps) continue;

            var effect = h.OnHit();
            _hitHurdles.Add(h);
            if (effect.BoostSeconds > 0)
            {
                _padBoostTimer = Math.Max(_padBoostTimer, effect.BoostSeconds);
                if (!IsBraking)
                    Speed = Math.Max(Speed, Math.Min(Speed + 12, Vehicle.TopSpeed * 1.18));
                continue;
            }

            _stunMultiplier = Math.Clamp(effect.SpeedMultiplier, 0.18, 0.60);
            _stunTimer = Math.Max(effect.StunSeconds, 2.2);
            Speed *= _stunMultiplier;
            HurdlesHit++;
            LastHitHurdle = h.Name;
            HitFlashTimer = 1.2;
        }
    }

    public void Bump(double relativeSpeed)
    {
        Speed *= relativeSpeed >= 22 ? 0.5 : 0.8;
        _stunMultiplier = _stunTimer > 0 ? Math.Min(_stunMultiplier, 0.8) : 0.8;
        _stunTimer = Math.Max(_stunTimer, 0.6);
    }
}
