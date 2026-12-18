using NitroRivals.Models;

namespace NitroRivals.Hurdles;

/// <summary>Good things on the road. Driving over them gives a bonus instead of a penalty.</summary>
public abstract class PickUp : Hurdle
{
    protected PickUp(double position, int lane) : base(position, lane) { }
    public override HurdleEffect OnHit() => new(1.0, 0);
}

public class ShieldPickup : PickUp
{
    public ShieldPickup(double position, int lane) : base(position, lane) { }
    public override string Name => "Shield";
}

public class MagnetPickup : PickUp
{
    public MagnetPickup(double position, int lane) : base(position, lane) { }
    public override string Name => "Coin magnet";
}

public class HeartPickup : PickUp
{
    public HeartPickup(double position, int lane) : base(position, lane) { }
    public override string Name => "Extra life";
}
