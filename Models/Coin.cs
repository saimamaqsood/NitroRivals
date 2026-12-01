namespace NitroRivals.Models;

public class Coin
{
    public int Lane { get; set; }
    public double Distance { get; set; }
    public int Value { get; set; } = 10;
    public bool IsCollected { get; set; }
}
