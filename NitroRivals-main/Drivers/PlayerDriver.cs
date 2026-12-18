using NitroRivals.Models;

namespace NitroRivals.Drivers;

/// <summary>The human player. The race form feeds keyboard input into it.</summary>
public class PlayerDriver : DriverBase
{
    public PlayerDriver(string name, Vehicle vehicle) : base(name, vehicle) { }

    /// <summary>Set true while the nitro key (Space) is held.</summary>
    public bool NitroPressed { get; set; }

    /// <summary>Chosen speed: 0 = stop, 1 = car's top speed. Up/Down change it.</summary>
    public double SpeedSetting { get; private set; }

    /// <summary>True while the Down key is held: brake, then reverse once stopped.</summary>
    public bool ReversePressed { get; set; }

    public void ChangeSpeed(double delta) => SpeedSetting = Math.Clamp(SpeedSetting + delta, 0.0, 1.0);

    /// <summary>Highest speed you allow yourself, set with keys 1 to 5.</summary>
    public double SpeedCap { get; private set; } = 1.0;

    public void SetLimit(int key) => SpeedCap = new[] { 0.4, 0.55, 0.7, 0.85, 1.0 }[Math.Clamp(key, 1, 5) - 1];

    protected override double Throttle => Math.Min(SpeedSetting, SpeedCap);

    /// <summary>-1 = left lane, +1 = right lane.</summary>
    public void MoveLane(int delta) => Lane = Lane + delta;

    protected override bool WantsNitro(double dt, RaceContext context) => NitroPressed;
}
