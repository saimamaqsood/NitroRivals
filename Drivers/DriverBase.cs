using NitroRivals.Hurdles;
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
    private int _lane = 1;
    private double _jumpTimer;
    private double _boostTimer;
    private const double JumpTime = 1.1;

    /// <summary>Used by the race engine to line cars up and keep them apart.</summary>
    public void SetLane(int lane) => Lane = lane;

    public void HoldBehind(double distance, double speed)
    {
        Distance = Math.Max(0, distance);
        Speed = Math.Min(Speed, speed);
    }

    public bool IsJumping => _jumpTimer > 0;
    public bool IsBoosted => _boostTimer > 0;

    // power-ups
    private double _magnetTimer;
    public int ShieldCharges { get; private set; }
    public int ExtraLives { get; private set; }
    public bool MagnetActive => _magnetTimer > 0;
    public double MagnetSeconds => _magnetTimer;

    /// <summary>0 on the ground, 1 at the top of a jump.</summary>
    public double JumpHeight => IsJumping ? Math.Sin(Math.PI * (1 - _jumpTimer / JumpTime)) : 0;

    public void Jump()
    {
        if (!IsJumping && Speed > 5) _jumpTimer = JumpTime;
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

    /// <summary>1.0 = accelerator pressed.</summary>
    protected virtual double Throttle => 1.0;

    protected abstract bool WantsNitro(double dt, RaceContext context);

    protected virtual void UpdateLane(double dt, RaceContext context) { }

    public void Update(double dt, RaceContext context)
    {
        if (IsFinished || dt <= 0) return;
        _elapsed += dt;

        if (HitFlashTimer > 0)
            HitFlashTimer = Math.Max(0, HitFlashTimer - dt);

        UpdateLane(dt, context);
        _jumpTimer = Math.Max(0, _jumpTimer - dt);
        _boostTimer = Math.Max(0, _boostTimer - dt);
        _magnetTimer = Math.Max(0, _magnetTimer - dt);

        // 1. Target speed from the car's stats
        double target = Vehicle.TopSpeed * SpeedFactor;

        // 2. Nitro
        bool nitro = NitroRemaining > 0 && WantsNitro(dt, context);
        IsNitroActive = nitro;
        if (nitro)
        {
            target = Vehicle.ApplyNitro(target);
            NitroRemaining = Math.Max(0, NitroRemaining - dt);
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

        target *= Throttle;
        if (IsBoosted) target *= 1.45;

        // 5. Accelerate or brake towards the target
        Speed = Speed < target
            ? Math.Min(target, Speed + Acceleration * dt)
            : Math.Max(target, Speed - Braking * dt);

        double before = Distance;
        Distance += Speed * dt;

        CheckHurdles(before, context);

        // 6. Finish line
        double length = context.Track.LengthMeters;
        if (Distance >= length)
        {
            double overshoot = Distance - length;
            FinishTime = _elapsed - (Speed > 0 ? overshoot / Speed : 0);
            Distance = length;
            IsFinished = true;
            IsNitroActive = false;
        }
    }

    private void CheckHurdles(double before, RaceContext context)
    {
        foreach (Hurdle h in context.Hurdles)
        {
            bool inTheWay = h switch
            {
                FanHurdle fan => !fan.IsOpen(Lane),
                MovingHurdle moving => Math.Abs(moving.VisualLane - Lane) < 0.65,
                _ => h.Lane == Lane
            };
            if (_hitHurdles.Contains(h) || !inTheWay) continue;

            double startZone = h.Position + 1.5;          // where it is drawn
            double endZone = h.Position + 6.5;
            bool overlaps = Distance >= startZone && before <= endZone;
            if (!overlaps) continue;

            if (IsJumping && h is not FanHurdle) continue;          // jumped over it
            if (h is BoostPad)
            {
                _boostTimer = 2.5;
                Speed += 12;
                _hitHurdles.Add(h);
                continue;
            }

            if (h is PickUp)
            {
                if (h is ShieldPickup) ShieldCharges = Math.Min(2, ShieldCharges + 1);
                else if (h is MagnetPickup) _magnetTimer = 10;
                else ExtraLives = Math.Min(2, ExtraLives + 1);
                _hitHurdles.Add(h);
                continue;
            }

            if (ShieldCharges > 0)                                  // the shield takes the hit
            {
                ShieldCharges--;
                _hitHurdles.Add(h);
                HitFlashTimer = 0.4;
                continue;
            }

            var effect = h.OnHit();                                 // polymorphic call
            _stunMultiplier = Math.Clamp(effect.SpeedMultiplier, 0.18, 0.60);
            _stunTimer = Math.Max(effect.StunSeconds, 2.2);
            Speed = Math.Max(6.0, Speed * _stunMultiplier);
            HurdlesHit++;
            LastHitHurdle = h.Name;
            HitFlashTimer = 1.2;
            _hitHurdles.Add(h);
        }
    }
}