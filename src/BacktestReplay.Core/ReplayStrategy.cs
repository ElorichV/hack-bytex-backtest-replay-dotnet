namespace BacktestReplay.Core;

public sealed class ReplayStrategy
{
    private readonly decimal quantity;
    private readonly int fast, slow;

    private ReplayStrategy(decimal quantity, int fast, int slow)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);
        this.quantity = quantity;
        this.fast = fast;
        this.slow = slow;
    }

    public static ReplayStrategy BuyAndHold(decimal quantity = 1) => new(quantity, 0, 0);

    public static ReplayStrategy SmaCross(int fast = 3, int slow = 5, decimal quantity = 1)
    {
        if (fast <= 0 || slow <= fast)
            throw new ArgumentException("SMA windows must satisfy 0 < fast < slow.");
        return new(quantity, fast, slow);
    }

    internal decimal[] Targets(IReadOnlyList<Candle> candles)
    {
        var targets = new decimal[candles.Count];
        decimal fastSum = 0, slowSum = 0;
        for (int i = 0; i < candles.Count; i++)
        {
            if (slow == 0)
            {
                targets[i] = quantity;
                continue;
            }

            fastSum += candles[i].Close;
            slowSum += candles[i].Close;
            if (i >= fast)
                fastSum -= candles[i - fast].Close;
            if (i >= slow)
                slowSum -= candles[i - slow].Close;
            if (i >= slow - 1)
                targets[i] = fastSum / fast > slowSum / slow ? quantity : 0;
        }
        return targets;
    }
}
