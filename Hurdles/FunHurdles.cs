using NitroRivals.Models;

namespace NitroRivals.Hurdles;

/// <summary>A bouncing football or basketball that rolls across the road.</summary>
public class BallHurdle : MovingHurdle
{
    public BallHurdle(double position, int lane, bool football) : base(position, lane, 0.9) => IsFootball = football;
    public bool IsFootball { get; }
    public override string Name => IsFootball ? "Football" : "Basketball";
    public override HurdleEffect OnHit() => new(0.45, 0.6);
}

/// <summary>Four spinning blades; drive through when no blade is over your lane.</summary>
public class FanHurdle : Hurdle
{
    public const double HubHeight = 4.5;
    private double _time;

    public FanHurdle(double position, int lane) : base(position, lane) { }
    public override string Name => "Giant cutter";
    public override HurdleEffect OnHit() => new(0.20, 1.3);
    public override void Update(double time) => _time = time;

    /// <summary>Angle of the first blade in degrees; the others are 90 apart.</summary>
    public double BladeAngle => (_time * 40 + Position) % 360;

    public bool IsOpen(int lane)
    {
        double x = (lane - (Track.LaneCount - 1) / 2.0) * 3.2;
        double laneAngle = Math.Atan2(1 - HubHeight, x) * 180 / Math.PI;
        for (int k = 0; k < 4; k++)
        {
            double diff = ((BladeAngle + 90 * k - laneAngle) % 360 + 540) % 360 - 180;
            if (Math.Abs(diff) < 14) return false;
        }
        return true;
    }
}
