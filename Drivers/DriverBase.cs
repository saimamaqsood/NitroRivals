
using NitroRivals.Hurdles;
using NitroRivals.Models;

namespace NitroRivals.Drivers;

/// <summary>
/// Shared physics for every driver. Subclasses only decide *what they want*
/// (use nitro? change lane?) - the movement rules live here (Inheritance).
/// </summary>
public abstract class DriverBase : IDriver
{
    private const double Acceleration = 18.0;
    private const double Braking = 45.0;

    private readonly HashSet<Hurdle> _hitHurdles = new();
    private double _elapsed;
    private double _stunTimer;
    private double _stunMultiplier = 1.0;
    private int _lane = 1;
    private double _jumpTimer;
    private double _boostTimer;
    private const double JumpTime = 1.1;

    public void SetLane(int lane) => Lane = lane;

    public void HoldBehind(double distance, double speed)
    {
        Distance = Math.Max(0, distance);
        Speed = Math.Min(Speed, speed);
    }

    public bool IsJumping => _jumpTimer > 0;
    public bool IsBoosted => _boostTimer > 0;

    private double _magnetTimer;
    public int ShieldCharges { get; private set; }
    public int ExtraLives { get; private set; }
    public bool MagnetActive => _magnetTimer > 0;
    public double MagnetSeconds => _magnetTimer;

    public double JumpHeight => IsJumping
        ? Math.Sin(Math.PI * (1 - _jumpTimer / JumpTime))
        : 0;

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

    protected virtual double SpeedFactor => 1.0;
    protected virtual double CornerSkill => 1.0;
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

        double target = Vehicle.TopSpeed * SpeedFactor;

        bool nitro = NitroRemaining > 0 && WantsNitro(dt, context);
        IsNitroActive = nitro;
        if (nitro)
        {
            target = Vehicle.ApplyNitro(target);
            NitroRemaining = Math.Max(0, NitroRemaining - dt);
        }

        if (context.Track.IsInCorner(Distance))
            target = Math.Min(target, Vehicle.CalculateCornerSpeed(target) * CornerSkill);

        if (_stunTimer > 0)
        {
            target *= _stunMultiplier;
            _stunTimer = Math.Max(0, _stunTimer - dt);
        }

        target *= Throttle;
        if (IsBoosted) target *= 1.45;

        Speed = Speed < target
            ? Math.Min(target, Speed + Acceleration * dt)
            : Math.Max(target, Speed - Braking * dt);

        double before = Distance;
        Distance += Speed * dt;

        CheckHurdles(before, context);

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
            // Cave is a Level 2 tunnel marker, not a collision obstacle.
            if (h is CaveHurdle)
                continue;

            bool inTheWay = h switch
            {
                FanHurdle fan => !fan.IsOpen(Lane),
                MovingHurdle moving => Math.Abs(moving.VisualLane - Lane) < 0.65,
                _ => h.Lane == Lane
            };

            if (_hitHurdles.Contains(h) || !inTheWay) continue;

            double startZone = h.Position + 1.5;
            double endZone = h.Position + 6.5;
            bool overlaps = Distance >= startZone && before <= endZone;
            if (!overlaps) continue;

            if (IsJumping && h is not FanHurdle) continue;

            if (h is BoostPad)
            {
                _boostTimer = 2.5;
                Speed += 12;
                _hitHurdles.Add(h);
                continue;
            }

            if (h is PickUp)
            {
                if (h is ShieldPickup)
                    ShieldCharges = Math.Min(2, ShieldCharges + 1);
                else if (h is MagnetPickup)
                    _magnetTimer = 10;
                else
                    ExtraLives = Math.Min(2, ExtraLives + 1);

                _hitHurdles.Add(h);
                continue;
            }

            if (ShieldCharges > 0)
            {
                ShieldCharges--;
                _hitHurdles.Add(h);
                HitFlashTimer = 0.4;
                continue;
            }

            var effect = h.OnHit();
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
