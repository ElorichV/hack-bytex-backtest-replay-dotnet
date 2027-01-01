# BacktestReplay.NET

A deterministic .NET 8 replay engine and CLI for testing strategy signals and orders against historical candles. The JSON report shows the simulated book, fills, cash and equity candle by candle; the Markdown report summarizes performance.

## Quick start

Install the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0), then run from the repository root:

```sh
dotnet build -c Release
dotnet test -c Release
dotnet run -c Release --no-build --project src/BacktestReplay.Cli -- \
  run --data data/synthetic_ohlcv.csv --orders data/synthetic_orders.json
```

This regenerates [BACKTEST_REPORT.md](BACKTEST_REPORT.md) and [backtest-report.json](backtest-report.json). The synthetic example shows a partial entry, a favorable limit gap, and a stop that triggers with zero liquidity and fills at the next open.

```sh
dotnet run -c Release --no-build --project src/BacktestReplay.Cli -- \
  run --data data/synthetic_ohlcv.csv --strategy sma-cross --fast 3 --slow 5 --output artifacts/sma
dotnet run -c Release --no-build --project src/BacktestReplay.Cli -- \
  run --data data/synthetic_ohlcv.csv --strategy buy-hold --output artifacts/baseline
```

Use `--help` after the `--` for execution and commission options. The executable is named `backtest` (or run `dotnet backtest.dll`). You may need NuGet access for the initial restore; replay itself never uses the network or credentials.

## Input

| Dataset | CSV columns or JSON object fields |
| --- | --- |
| Candles | `time,open,high,low,close,volume` |
| Orders | `id,time,side,type,quantity,price` |

CSV is comma-delimited with a header, no quoting or embedded commas, and a dot decimal separator. CSV dates can be `YYYY-MM-DD` (UTC) or ISO 8601 timestamps; use ISO 8601 timestamps with offsets in JSON arrays. Candles must be in strictly increasing timestamp order. Each order has a unique ID, a `buy` or `sell` side, and a `market`, `limit` or `stop` type. Market orders leave price blank in CSV or omit it in JSON; other types require a positive price. Order timestamps determine the first eligible candle.

## Limitations

This is a long-only, single-instrument simulation, not an exchange simulator or financial advice. Candle data does not reveal the intrabar price path or actual order-book liquidity. See [ASSUMPTIONS.md](ASSUMPTIONS.md) for fill rules, annualization and the definition of a trade.
