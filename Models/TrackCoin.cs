namespace NitroRivals.Models;

public class TrackCoin
{
    public int Id { get; init; }
    public double Distance { get; init; }
    public int Lane { get; init; }
    public int Value { get; init; } = 1;
    public bool IsCollected { get; set; }
}