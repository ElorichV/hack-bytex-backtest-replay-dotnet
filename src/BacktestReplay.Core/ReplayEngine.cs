namespace BacktestReplay.Core;

public static class ReplayEngine
{
    public static ReplayResult Run(IReadOnlyList<Candle> candles, IEnumerable<Order> orders, ReplaySettings? settings = null)
        => RunCore(candles, orders, null, settings);

    public static ReplayResult RunStrategy(IReadOnlyList<Candle> candles, ReplayStrategy strategy, ReplaySettings? settings = null)
        => RunCore(candles, [], strategy, settings);

    private static ReplayResult RunCore(IReadOnlyList<Candle> candles, IEnumerable<Order> orders,
        ReplayStrategy? strategy, ReplaySettings? settings)
    {
        settings ??= new();
        if (settings.InitialCash <= 0 || settings.MaxVolumeFraction is <= 0 or > 1 ||
            settings.PeriodsPerYear <= 0 || settings.SlippageBps < 0 || settings.ImpactBps < 0 ||
            settings.SlippageBps + settings.ImpactBps >= 10_000 ||
            settings.CommissionBps is < 0 or >= 10_000 || settings.FixedCommission < 0)
            throw new ArgumentOutOfRangeException(nameof(settings), "Invalid replay settings.");

        for (int i = 0; i < candles.Count; i++)
        {
            Candle c = candles[i];
            if (c.Low <= 0 || c.Low > Math.Min(c.Open, c.Close) || c.High < Math.Max(c.Open, c.Close) ||
                c.Volume < 0 || (i > 0 && c.Time <= candles[i - 1].Time))
                throw new ArgumentException("Candles must have valid OHLCV and strictly increasing times.", nameof(candles));
        }

        Order[] queue = orders.OrderBy(order => order.Time).ToArray();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (Order order in queue)
        {
            if (string.IsNullOrWhiteSpace(order.Id) || !ids.Add(order.Id) || order.Quantity <= 0 ||
                !Enum.IsDefined(order.Side) || !Enum.IsDefined(order.Type) ||
                (order.Type == OrderType.Market ? order.Price is not null : order.Price is null or <= 0))
                throw new ArgumentException("Orders must have unique IDs, positive quantities and valid order prices.", nameof(orders));
        }

        var active = new List<WorkingOrder>();
        var frames = new List<ReplayFrame>();
        var closed = new List<decimal>();
        decimal cash = settings.InitialCash, position = 0, tradeCashFlow = 0;
        int next = 0;
        decimal[]? targets = strategy?.Targets(candles);
        for (int i = 0; i < candles.Count; i++)
        {
            Candle candle = candles[i];
            if (targets is not null && i > 0)
            {
                active.Clear();
                decimal delta = targets[i - 1] - position;
                if (delta != 0)
                    active.Add(new(new(FormattableString.Invariant($"signal-{i}"), candle.Time,
                        delta > 0 ? Side.Buy : Side.Sell, OrderType.Market, Math.Abs(delta))));
            }

            while (next < queue.Length && queue[next].Time <= candle.Time)
                active.Add(new(queue[next++]));

            var fills = new List<Fill>();
            decimal available = candle.Volume * settings.MaxVolumeFraction;
            foreach (WorkingOrder entry in active)
            {
                decimal? reference = ReferencePrice(candle, entry);
                if (reference is null || available == 0)
                    continue;

                Order order = entry.Order;
                bool buy = order.Side == Side.Buy;
                decimal quantity = Math.Min(entry.Remaining, available);
                if (!buy)
                    quantity = Math.Min(quantity, position);

                decimal price = ExecutionPrice(entry, reference.Value, quantity, candle.Volume, settings);
                if (buy)
                {
                    decimal priceWithFee = price * (1 + settings.CommissionBps / 10_000m);
                    quantity = Math.Min(quantity, Math.Max(0, cash - settings.FixedCommission) / priceWithFee);
                    price = ExecutionPrice(entry, reference.Value, quantity, candle.Volume, settings);
                }
                if (quantity <= 0)
                    continue;

                decimal gross = price * quantity;
                decimal fee = settings.FixedCommission + gross * settings.CommissionBps / 10_000m;
                decimal flow = (buy ? -gross : gross) - fee;
                if (cash + flow < 0)
                    continue;

                cash += flow;
                tradeCashFlow += flow;
                position += buy ? quantity : -quantity;
                available -= quantity;
                entry.Remaining -= quantity;
                fills.Add(new(order.Id, order.Side, quantity, reference.Value, price, fee));
                if (position == 0)
                {
                    closed.Add(tradeCashFlow);
                    tradeCashFlow = 0;
                }
            }

            active.RemoveAll(entry => entry.Remaining == 0);
            frames.Add(new(candle, cash, position, cash + position * candle.Close, fills.AsReadOnly(),
                Array.AsReadOnly(active.Select(entry => new PendingOrder(entry.Order.Id, entry.Order.Side,
                    entry.Order.Type, entry.Order.Price, entry.Remaining, entry.StopTriggered)).ToArray())));
        }

        return new(settings, frames.AsReadOnly(), closed.AsReadOnly(),
            ReplayMetrics.Calculate(settings.InitialCash, frames.Select(f => f.Equity), closed, settings.PeriodsPerYear));
    }

    private static decimal? ReferencePrice(Candle candle, WorkingOrder entry)
    {
        Order order = entry.Order;
        if (order.Type == OrderType.Market || entry.StopTriggered)
            return candle.Open;

        decimal level = order.Price!.Value;
        bool buy = order.Side == Side.Buy;
        if (order.Type == OrderType.Limit)
        {
            if (buy && candle.Low <= level)
                return Math.Min(candle.Open, level);
            if (!buy && candle.High >= level)
                return Math.Max(candle.Open, level);
        }
        else if (buy ? candle.High >= level : candle.Low <= level)
        {
            entry.StopTriggered = true;
            return buy ? Math.Max(candle.Open, level) : Math.Min(candle.Open, level);
        }
        return null;
    }

    private static decimal ExecutionPrice(WorkingOrder entry, decimal reference, decimal quantity, decimal volume, ReplaySettings settings)
    {
        bool buy = entry.Order.Side == Side.Buy;
        decimal bps = settings.SlippageBps + settings.ImpactBps * (quantity / volume);
        decimal price = reference * (1 + (buy ? bps : -bps) / 10_000m);
        if (entry.Order.Type != OrderType.Limit)
            return price;
        return buy ? Math.Min(price, entry.Order.Price!.Value) : Math.Max(price, entry.Order.Price!.Value);
    }

    private sealed class WorkingOrder(Order order)
    {
        public Order Order { get; } = order;
        public decimal Remaining { get; set; } = order.Quantity;
        public bool StopTriggered { get; set; }
    }
}
