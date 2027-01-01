using System.Globalization;
using System.Text.Json;
using BacktestReplay.Core;

const string help = """
    Usage: backtest run --data PATH (--orders PATH | --strategy sma-cross|buy-hold) [options]
      --output DIR           Report directory (default: current directory)
      --initial-cash VALUE   Starting cash (10000)
      --slippage-bps VALUE   Fixed adverse slippage (5)
      --impact-bps VALUE     Impact at 100% candle participation (100)
      --commission-bps VALUE Proportional commission (10)
      --fixed-commission VAL Fixed fee per fill (0)
      --max-volume-fraction VAL Maximum shared fraction of candle volume (0.1)
      --periods-per-year N   Sharpe annualization factor (365)
      --quantity VALUE       Strategy target position (1)
      --fast N, --slow N     SMA windows (3, 5)
    """;

if (args is ["--help" or "-h"] or ["run", "--help" or "-h"])
{
    Console.WriteLine(help);
    return 0;
}

try
{
    if (args is not ["run", ..])
        throw new ArgumentException("Expected the 'run' command.");

    string[] allowed = ["--data", "--orders", "--strategy", "--output", "--initial-cash", "--slippage-bps",
        "--impact-bps", "--commission-bps", "--fixed-commission", "--max-volume-fraction", "--periods-per-year",
        "--quantity", "--fast", "--slow"];
    var options = new Dictionary<string, string>(StringComparer.Ordinal);
    for (int i = 1; i < args.Length; i += 2)
    {
        string key = args[i];
        if (!allowed.Contains(key, StringComparer.Ordinal))
            throw new ArgumentException($"Unknown option '{key}'.");
        if (i + 1 >= args.Length || args[i + 1].StartsWith("--", StringComparison.Ordinal))
            throw new ArgumentException($"Missing value for '{key}'.");
        if (!options.TryAdd(key, args[i + 1]))
            throw new ArgumentException($"Duplicate option '{key}'.");
    }

    var defaults = new ReplaySettings();
    decimal Decimal(string key, decimal fallback) => options.TryGetValue(key, out string? value)
        ? decimal.Parse(value, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture) : fallback;
    int Integer(string key, int fallback) => options.TryGetValue(key, out string? value)
        ? int.Parse(value, NumberStyles.Integer, CultureInfo.InvariantCulture) : fallback;

    var settings = new ReplaySettings(Decimal("--initial-cash", defaults.InitialCash),
        Decimal("--slippage-bps", defaults.SlippageBps), Decimal("--impact-bps", defaults.ImpactBps),
        Decimal("--commission-bps", defaults.CommissionBps), Decimal("--fixed-commission", defaults.FixedCommission),
        Decimal("--max-volume-fraction", defaults.MaxVolumeFraction), Integer("--periods-per-year", defaults.PeriodsPerYear));
    if (!options.TryGetValue("--data", out string? data))
        throw new ArgumentException("Supply --data PATH.");
    options.TryGetValue("--orders", out string? orders);
    options.TryGetValue("--strategy", out string? strategy);
    if ((orders is null) == (strategy is null))
        throw new ArgumentException("Choose exactly one of --orders and --strategy.");
    if (strategy != "sma-cross" && (options.ContainsKey("--fast") || options.ContainsKey("--slow")))
        throw new ArgumentException("--fast and --slow require --strategy sma-cross.");
    if (strategy is null && options.ContainsKey("--quantity"))
        throw new ArgumentException("--quantity requires --strategy.");

    string directory = Path.GetFullPath(options.GetValueOrDefault("--output", "."));
    string json = Path.Combine(directory, "backtest-report.json");
    string markdown = Path.Combine(directory, "BACKTEST_REPORT.md");
    if (Path.GetFullPath(data) == json || (orders is not null && Path.GetFullPath(orders) == json))
        throw new ArgumentException("The report output cannot overwrite an input file.");

    var candles = ReplayFiles.ReadCandles(data);
    ReplayResult result = strategy switch
    {
        "sma-cross" => ReplayEngine.RunStrategy(candles, ReplayStrategy.SmaCross(
            Integer("--fast", 3), Integer("--slow", 5), Decimal("--quantity", 1)), settings),
        "buy-hold" => ReplayEngine.RunStrategy(candles, ReplayStrategy.BuyAndHold(Decimal("--quantity", 1)), settings),
        null when orders is not null => ReplayEngine.Run(candles, ReplayFiles.ReadOrders(orders), settings),
        _ => throw new ArgumentException($"Unknown strategy '{strategy}'.")
    };

    Directory.CreateDirectory(directory);
    File.WriteAllText(json, ReplayFiles.ToJson(result));
    File.WriteAllText(markdown, ReplayFiles.ToMarkdown(result));
    Console.WriteLine(FormattableString.Invariant($"Replayed {result.Frames.Count} candles; {result.Metrics.TotalTrades} closed trades."));
    Console.WriteLine($"Wrote {json} and {markdown}");
    return 0;
}
catch (Exception ex) when (ex is ArgumentException or ArithmeticException or FormatException or IOException
    or UnauthorizedAccessException or JsonException)
{
    Console.Error.WriteLine($"backtest: {ex.Message}");
    return 2;
}
