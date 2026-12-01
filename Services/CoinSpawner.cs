using NitroRivals.Models;

namespace NitroRivals.Services;

public class CoinSpawner
{
    public List<Coin> GenerateCoins(double trackLength, int laneCount = 3)
    {
        var coins = new List<Coin>();
        var rng = new Random(42);

        for (double dist = 70.0; dist < trackLength - 60.0; dist += 55.0)
        {
            int lane = rng.Next(0, laneCount);
            int countInRow = rng.Next(3, 6);

            for (int i = 0; i < countInRow; i++)
            {
                coins.Add(new Coin
                {
                    Lane = lane,
                    Distance = dist + (i * 4.5),
                    Value = 10,
                    IsCollected = false
                });
            }
        }

        return coins;
    }
}
