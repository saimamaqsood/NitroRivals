using NitroRivals.Models;

namespace NitroRivals.Hurdles;


/// <summary>A hurdle that slides from side to side across the road.</summary>
public abstract class MovingHurdle : Hurdle
{
    private readonly double _speed;   // lanes per second

    protected MovingHurdle(double position, int lane, double speed) : base(position, lane)
    {
        _speed = speed;
        VisualLane = lane;
    }

    /// <summary>Smooth lane position, used for drawing.</summary>
    public double VisualLane { get; private set; }

    public override void Update(double time)
    {
        int max = Track.LaneCount - 1;
        double t = (time * _speed + Position * 0.01) % (2 * max);
        VisualLane = t <= max ? t : 2 * max - t;
        Lane = (int)Math.Round(VisualLane);
    }
}

public class HammerHurdle : MovingHurdle
{
    public HammerHurdle(double position, int lane) : base(position, lane, 1.3) { }
    public override string Name => "Swinging hammer";
    public override HurdleEffect OnHit() => new(0.20, 1.2);
}

public class SlidingBarrier : MovingHurdle
{
    public SlidingBarrier(double position, int lane) : base(position, lane, 0.8) { }
    public override string Name => "Sliding barrier";
    public override HurdleEffect OnHit() => new(0.40, 0.8);
}
