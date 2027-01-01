# DoraHacks BUIDL: BacktestReplay.NET

**Tagline:** Replay the same candles and orders, get the same fills, and see exactly why each trade happened.

**Description:** BacktestReplay.NET is a C#/.NET 8 library and local CLI for reproducible, single-instrument backtests. It supports CSV/JSON candles and orders, SMA crossover and buy-and-hold baselines, gap-aware execution, partial fills, configurable slippage and commissions, and a candle-by-candle JSON trace with a Markdown performance summary.

**Repository:** https://github.com/ElorichV/hack-bytex-backtest-replay-dotnet

**Demo:** Run the example in [README.md](README.md) and compare the output to [BACKTEST_REPORT.md](BACKTEST_REPORT.md). Walk through the two entry fills, the limit gap, and the zero-volume stop in the [JSON trace](backtest-report.json).

**Validation:** `dotnet build -c Release` and `dotnet test -c Release`.

**Before submitting:** Verify the official event on DoraHacks, publish the repository, record the walkthrough, and attach the video and repository links to the BUIDL. This project is a simulation and not financial advice.
