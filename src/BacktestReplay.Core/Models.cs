using System.Text.Json.Serialization;

namespace BacktestReplay.Core;

public enum Side { Buy, Sell }
public enum OrderType { Market, Limit, Stop }

public sealed record Candle([property: JsonRequired] DateTimeOffset Time, [property: JsonRequired] decimal Open,
    [property: JsonRequired] decimal High, [property: JsonRequired] decimal Low,
    [property: JsonRequired] decimal Close, [property: JsonRequired] decimal Volume);
public sealed record Order([property: JsonRequired] string Id, [property: JsonRequired] DateTimeOffset Time,
    [property: JsonRequired] Side Side, [property: JsonRequired] OrderType Type,
    [property: JsonRequired] decimal Quantity, decimal? Price = null);
public sealed record ReplaySettings(
    decimal InitialCash = 10_000m,
    decimal SlippageBps = 5m,
    decimal ImpactBps = 100m,
    decimal CommissionBps = 10m,
    decimal FixedCommission = 0m,
    decimal MaxVolumeFraction = 0.1m,
    int PeriodsPerYear = 365);
public sealed record Fill(string OrderId, Side Side, decimal Quantity, decimal ReferencePrice, decimal Price, decimal Commission);
public sealed record PendingOrder(string Id, Side Side, OrderType Type, decimal? Price, decimal Remaining, bool StopTriggered);
public sealed record ReplayFrame(Candle Candle, decimal Cash, decimal Position, decimal Equity,
    IReadOnlyList<Fill> Fills, IReadOnlyList<PendingOrder> PendingOrders);
public sealed record ReplayResult(ReplaySettings Settings, IReadOnlyList<ReplayFrame> Frames,
    IReadOnlyList<decimal> ClosedTradePnls, ReplayMetrics Metrics);
