using NitroRivals.Models;

namespace NitroRivals.Hurdles;

public class TruckHurdle : Hurdle
{
    public TruckHurdle(double position, int lane) : base(position, lane) { }
    public override string Name => "Giant truck";
    public override HurdleEffect OnHit() => new(0.20, 1.4);
}

public class LaserGate : Hurdle
{
    public LaserGate(double position, int lane) : base(position, lane) { }
    public override string Name => "Laser gate";
    public override HurdleEffect OnHit() => new(0.35, 1.0);
}

/// <summary>Not an obstacle: driving over it gives a speed boost.</summary>
public class BoostPad : Hurdle
{
    public BoostPad(double position, int lane) : base(position, lane) { }
    public override string Name => "Boost pad";
    public override HurdleEffect OnHit() => new(1.0, 0, 1.4);
}
