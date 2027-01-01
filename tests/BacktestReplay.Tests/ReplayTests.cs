using BacktestReplay.Core;

namespace BacktestReplay.Tests;

public sealed class ReplayTests
{
    private static readonly DateTimeOffset Start = new(2027, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly ReplaySettings Frictionless = new(SlippageBps: 0, ImpactBps: 0, CommissionBps: 0);
    private static Candle Bar(int day, decimal price, decimal volume = 100) =>
        new(Start.AddDays(day), price, price, price, price, volume);

    [Theory]
    [InlineData(OrderType.Stop, 95, 80)]
    [InlineData(OrderType.Limit, 105, 120)]
    public void GapThroughSellLevelFillsAtOpen(OrderType type, int level, int open)
    {
        ReplayResult result = ReplayEngine.Run([Bar(0, 100), Bar(1, open)],
            [new("entry", Start, Side.Buy, OrderType.Market, 1),
             new("exit", Start.AddDays(1), Side.Sell, type, 1, level)], Frictionless);
        Assert.Equal(open, Assert.Single(result.Frames[1].Fills).Price);
        Assert.Equal(open - 100, Assert.Single(result.ClosedTradePnls));
    }

    [Fact]
    public void BuyLimitRespectsLimitAfterSlippage()
    {
        Candle candle = Bar(0, 99) with { Low = 98, High = 101 };
        ReplayResult result = ReplayEngine.Run([candle], [new("order", Start, Side.Buy, OrderType.Limit, 1, 100)],
            Frictionless with { SlippageBps = 200 });
        Fill fill = Assert.Single(result.Frames[0].Fills);
        Assert.Equal(99, fill.ReferencePrice);
        Assert.Equal(100, fill.Price);
    }

    [Fact]
    public void SharedLiquidityCarriesRemainderAndUsesFillSizeForImpactAndFees()
    {
        ReplayResult result = ReplayEngine.Run([Bar(0, 100, 10), Bar(1, 100, 20)],
            [new("first", Start, Side.Buy, OrderType.Market, 2), new("second", Start, Side.Buy, OrderType.Market, 1)],
            Frictionless with { SlippageBps = 10, ImpactBps = 100, CommissionBps = 50, FixedCommission = 2 });

        Fill first = Assert.Single(result.Frames[0].Fills);
        Assert.Equal("first", first.OrderId);
        Assert.Equal(1, first.Quantity);
        Assert.Equal(100.2m, first.Price);
        Assert.Equal(2.501m, first.Commission);
        Assert.Collection(result.Frames[0].PendingOrders, o => Assert.Equal(1, o.Remaining), o => Assert.Equal(1, o.Remaining));
        Assert.Equal(new[] { "first", "second" }, result.Frames[1].Fills.Select(f => f.OrderId));
        Assert.All(result.Frames[1].Fills, f => Assert.Equal(100.15m, f.Price));
        Assert.Empty(result.Frames[1].PendingOrders);
    }

    [Fact]
    public void StopTriggeredWithoutLiquidityFillsAtNextOpenEvenAfterPriceRecovers()
    {
        ReplayResult result = ReplayEngine.Run([Bar(0, 100), Bar(1, 90, 0), Bar(2, 110)],
            [new("entry", Start, Side.Buy, OrderType.Market, 1),
             new("stop", Start.AddDays(1), Side.Sell, OrderType.Stop, 1, 95)], Frictionless);
        Assert.True(Assert.Single(result.Frames[1].PendingOrders).StopTriggered);
        Assert.Empty(result.Frames[1].Fills);
        Assert.Equal(110, Assert.Single(result.Frames[2].Fills).Price);
    }

    [Fact]
    public void CannotSellShortOrSpendMoreThanCash()
    {
        ReplayResult result = ReplayEngine.Run([Bar(0, 100)],
            [new("sell", Start, Side.Sell, OrderType.Market, 1), new("buy", Start, Side.Buy, OrderType.Market, 5)],
            Frictionless with { InitialCash = 52, FixedCommission = 2 });
        ReplayFrame frame = Assert.Single(result.Frames);
        Assert.Equal(0, frame.Cash);
        Assert.Equal(0.5m, frame.Position);
        Assert.Equal("buy", Assert.Single(frame.Fills).OrderId);
    }

    [Fact]
    public void HandCalculatedMetricsIncludeInitialEquity()
    {
        // Returns = +25%, -20%; sample deviation = .45 / sqrt(2).
        ReplayMetrics metrics = ReplayMetrics.Calculate(100, [125, 100], [12, -5, 0], 4);
        Assert.Equal(0.025 / (0.45 / Math.Sqrt(2)) * 2, metrics.SharpeRatio, 12);
        Assert.Equal(0.2m, metrics.MaxDrawdown);
        Assert.Equal(1m / 3m, metrics.WinRate);
        Assert.Equal(3, metrics.TotalTrades);
        Assert.Equal(0, metrics.NetPnL);
        Assert.Equal(0, metrics.TotalReturn);
    }

    [Fact]
    public void EmptyReplayHasNoPerformanceOrFills()
    {
        ReplayResult result = ReplayEngine.Run([], [], Frictionless);
        Assert.Empty(result.Frames);
        Assert.Equal(new ReplayMetrics(10_000, 0, 0, 0, 0, 0, 0), result.Metrics);
        Assert.Equal(0, ReplayMetrics.Calculate(100, [100, 100], [], 1).SharpeRatio);
    }

    [Fact]
    public void RejectsUnsortedCandlesInvalidOrdersAndSettings()
    {
        Assert.Throws<ArgumentException>(() => ReplayEngine.Run([Bar(1, 100), Bar(0, 100)], []));
        Assert.Throws<ArgumentException>(() => ReplayEngine.Run([Bar(0, 100)],
            [new("missing-stop", Start, Side.Buy, OrderType.Stop, 1)]));
        Assert.Throws<ArgumentOutOfRangeException>(() => ReplayEngine.Run([], [], Frictionless with { MaxVolumeFraction = 0 }));
    }

    [Fact]
    public void StrategyUsesPreviousCloseAndDoesNotLiquidateAtEnd()
    {
        Candle[] candles = [Bar(0, 10), Bar(1, 20), Bar(2, 30), Bar(3, 5), Bar(4, 8)];
        ReplayResult sma = ReplayEngine.RunStrategy(candles, ReplayStrategy.SmaCross(1, 2), Frictionless);
        Assert.Empty(sma.Frames[1].Fills);
        Assert.Equal(30, Assert.Single(sma.Frames[2].Fills).Price);
        Assert.Equal(-22, Assert.Single(sma.ClosedTradePnls));

        ReplayResult baseline = ReplayEngine.RunStrategy(candles, ReplayStrategy.BuyAndHold(), Frictionless);
        Assert.Empty(baseline.Frames[0].Fills);
        Assert.Equal(20, Assert.Single(baseline.Frames[1].Fills).Price);
        Assert.Equal(1, baseline.Frames[^1].Position);
        Assert.Equal(-12, baseline.Metrics.NetPnL);
        Assert.Empty(baseline.ClosedTradePnls);
        Assert.Throws<ArgumentException>(() => ReplayStrategy.SmaCross(2, 2));
    }
}
