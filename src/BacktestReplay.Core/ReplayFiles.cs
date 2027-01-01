using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BacktestReplay.Core;

public static class ReplayFiles
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) }
    };
    private static readonly string[] TimestampFormats = ["yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK", "yyyy-MM-dd"];
    private static readonly string[] CandleHeader = ["time", "open", "high", "low", "close", "volume"];
    private static readonly string[] OrderHeader = ["id", "time", "side", "type", "quantity", "price"];

    public static IReadOnlyList<Candle> ReadCandles(string path) => Read(path, CandleHeader, row =>
        new Candle(Time(row[0]), Number(row[1]), Number(row[2]), Number(row[3]), Number(row[4]), Number(row[5])));

    public static IReadOnlyList<Order> ReadOrders(string path) => Read(path, OrderHeader, row =>
        new Order(row[0], Time(row[1]), EnumValue<Side>(row[2]), EnumValue<OrderType>(row[3]),
            Number(row[4]), row[5] == "" ? null : Number(row[5])));

    public static string ToJson(ReplayResult result) => JsonSerializer.Serialize(result, JsonOptions) + "\n";

    public static string ToMarkdown(ReplayResult result)
    {
        ReplayMetrics m = result.Metrics;
        int fills = result.Frames.Sum(frame => frame.Fills.Count);
        return FormattableString.Invariant($"""
            # Backtest Replay Report

            | Metric | Result |
            | --- | ---: |
            | Initial Equity | {result.Settings.InitialCash:F2} |
            | Final Equity | {m.FinalEquity:F2} |
            | Net PnL | {m.NetPnL:F2} |
            | Total Return | {m.TotalReturn:P2} |
            | Sharpe Ratio | {m.SharpeRatio:F4} |
            | Max Drawdown | {m.MaxDrawdown:P2} |
            | Win Rate | {m.WinRate:P2} |
            | Total Trades | {m.TotalTrades} |
            | Fills | {fills} |
            | Candles | {result.Frames.Count} |

            Trades are closed position cycles. Open positions are marked to the final close.
            See the JSON report for fills, pending orders and equity by candle.
            """) + "\n";
    }

    private static T[] Read<T>(string path, string[] header, Func<string[], T> parse) where T : class
    {
        switch (Path.GetExtension(path).ToLowerInvariant())
        {
            case ".json":
                T[]? records = JsonSerializer.Deserialize<T[]>(File.ReadAllText(path), JsonOptions);
                return records is not null && records.All(record => record is not null) ? records
                    : throw new FormatException($"{path}: expected a JSON array with no null entries.");
            case ".csv":
                break;
            default:
                throw new FormatException($"{path}: expected a .csv or .json file.");
        }

        using var lines = File.ReadLines(path).GetEnumerator();
        if (!lines.MoveNext() || !Fields(lines.Current).SequenceEqual(header, StringComparer.OrdinalIgnoreCase))
            throw new FormatException($"{path}: expected CSV header {string.Join(',', header)}.");

        var rows = new List<T>();
        for (int line = 2; lines.MoveNext(); line++)
        {
            if (string.IsNullOrWhiteSpace(lines.Current))
                continue;
            string[] fields = Fields(lines.Current);
            if (fields.Length != header.Length)
                throw new FormatException($"{path}:{line}: expected {header.Length} columns.");
            try
            {
                rows.Add(parse(fields));
            }
            catch (FormatException ex)
            {
                throw new FormatException($"{path}:{line}: {ex.Message}", ex);
            }
        }
        return rows.ToArray();
    }

    private static string[] Fields(string line) => line.Split(',', StringSplitOptions.TrimEntries);
    private static DateTimeOffset Time(string value) => DateTimeOffset.ParseExact(value, TimestampFormats,
        CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);
    private static decimal Number(string value) => decimal.Parse(value,
        NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
    private static T EnumValue<T>(string value) where T : struct, Enum =>
        Enum.GetNames<T>().Contains(value, StringComparer.OrdinalIgnoreCase) ? Enum.Parse<T>(value, true)
            : throw new FormatException($"Invalid {typeof(T).Name}: '{value}'.");
}
