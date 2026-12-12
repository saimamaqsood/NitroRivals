using NitroRivals.Drivers;
using NitroRivals.Models;

namespace NitroRivals.Services;

public class RaceEngine
{
    private readonly List<IDriver> _drivers;

    public RaceRequest Request { get; }
    public RaceContext Context { get; }
    public PlayerDriver Player { get; }
    public int PlayerCarId { get; }
    public IReadOnlyList<IDriver> Drivers => _drivers;
    public double Elapsed { get; private set; }
    public bool IsCrashed { get; private set; }
    public bool IsFinished => Player.IsFinished || IsCrashed;
    public int CoinsCollected { get; private set; }

    public RaceEngine(
        RaceRequest request,
        RaceContext context,
        PlayerDriver player,
        List<IDriver> drivers,
        int playerCarId)
    {
        Request = request;
        Context = context;
        Player = player;
        _drivers = drivers;
        PlayerCarId = playerCarId;
    }

    public void Tick(double dt)
    {
        if (IsFinished) return;

        Elapsed += dt;
        foreach (var driver in _drivers)
        {
            driver.Update(dt, Context);
        }

        CheckCarCollisions();
        CheckCoinPickups();
    }

    private void CheckCarCollisions()
    {
        if (Elapsed < 3.5 || Player.Distance < 55.0) return;

        foreach (var other in _drivers)
        {
            if (ReferenceEquals(other, Player)) continue;
            if (other.Lane == Player.Lane && Math.Abs(other.Distance - Player.Distance) < 1.2)
            {
                IsCrashed = true;
                break;
            }
        }
    }

    private void CheckCoinPickups()
    {
        foreach (var coin in Context.Coins)
        {
            if (coin.IsCollected) continue;
            if (coin.Lane == Player.Lane && Math.Abs(coin.Distance - Player.Distance) < 2.2)
            {
                coin.IsCollected = true;
                CoinsCollected += coin.Value;
            }
        }
    }

    public int GetPosition(IDriver target)
    {
        var ordered = _drivers
            .OrderByDescending(d => d.Distance)
            .ThenBy(d => d.FinishTime > 0 ? d.FinishTime : double.MaxValue)
            .ToList();

        int index = ordered.IndexOf(target);
        return index >= 0 ? index + 1 : 1;
    }
}