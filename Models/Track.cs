namespace NitroRivals.Models;

public enum TrackScenery { City, Coast, Desert }

/// <summary>A race track: a straight distance with corner zones spread along it.</summary>
public class Track
{
    /// <summary>Normally 4 lanes. Bronze cup uses 5 (set by RaceSetup before each race).</summary>
    public static int LaneCount { get; set; } = 4;
    public const double CornerLength = 80;   // metres

    private readonly List<double> _corners = new();

    public Track(string name, double lengthMeters, int cornerCount)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Track name cannot be empty.");
        if (lengthMeters <= 0)
            throw new ArgumentOutOfRangeException(nameof(lengthMeters));
        if (cornerCount < 0)
            throw new ArgumentOutOfRangeException(nameof(cornerCount));

        Name = name.Trim();
        Scenery = Name.Contains("coast", StringComparison.OrdinalIgnoreCase)
            ? TrackScenery.Coast
            : Name.Contains("speedway", StringComparison.OrdinalIgnoreCase) ||
              Name.Contains("desert", StringComparison.OrdinalIgnoreCase)
                ? TrackScenery.Desert
                : TrackScenery.City;
        LengthMeters = lengthMeters;
        CornerCount = cornerCount;

        // Spread corners evenly between start and finish
        for (int i = 1; i <= cornerCount; i++)
            _corners.Add(lengthMeters * i / (cornerCount + 1));
    }

    public string Name { get; }
    public double LengthMeters { get; }
    public int CornerCount { get; }
    public TrackScenery Scenery { get; }
    private double BendLength => Math.Min(CornerLength, LengthMeters / (CornerCount + 1));
    public IReadOnlyList<double> CornerPositions => _corners;

    public bool IsInCorner(double distance)
    {
        foreach (double start in _corners)
            if (distance >= start && distance < start + BendLength)
                return true;
        return false;
    }

    public double CenterOffset(double distance)
    {
        double offset = 0;
        double shift = Scenery == TrackScenery.Desert ? 14 : 9;
        for (int i = 0; i < _corners.Count; i++)
        {
            if (distance < _corners[i]) break;
            double t = Math.Clamp((distance - _corners[i]) / BendLength, 0, 1);
            offset += (i % 2 == 0 ? shift : -shift) * (1 - Math.Cos(Math.PI * t)) * 0.5;
        }
        return offset;
    }
}
