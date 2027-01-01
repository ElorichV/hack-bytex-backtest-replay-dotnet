namespace BacktestReplay.Core;

public sealed record ReplayMetrics(decimal FinalEquity, decimal NetPnL, decimal TotalReturn, double SharpeRatio,
    decimal MaxDrawdown, decimal WinRate, int TotalTrades)
{
    public static ReplayMetrics Calculate(decimal initialEquity, IEnumerable<decimal> equity,
        IReadOnlyList<decimal> tradePnls, int periodsPerYear)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(initialEquity);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(periodsPerYear);
        decimal peak = initialEquity, previous = initialEquity, drawdown = 0;
        var returns = new List<double>();
        foreach (decimal value in equity)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            peak = Math.Max(peak, value);
            drawdown = Math.Max(drawdown, (peak - value) / peak);
            if (previous > 0)
                returns.Add((double)((value - previous) / previous));
            previous = value;
        }

        double sharpe = 0;
        if (returns.Count > 1)
        {
            double mean = returns.Average();
            double variance = returns.Sum(r => (r - mean) * (r - mean)) / (returns.Count - 1);
            if (variance > 0)
                sharpe = mean / Math.Sqrt(variance) * Math.Sqrt(periodsPerYear);
        }
        return new(previous, previous - initialEquity, (previous - initialEquity) / initialEquity, sharpe, drawdown,
            tradePnls.Count == 0 ? 0 : (decimal)tradePnls.Count(pnl => pnl > 0) / tradePnls.Count, tradePnls.Count);
    }
}
