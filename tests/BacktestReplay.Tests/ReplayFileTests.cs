using System.Globalization;
using System.Text.Json;
using BacktestReplay.Core;

namespace BacktestReplay.Tests;

public sealed class ReplayFileTests : IDisposable
{
    private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("backtest-tests-");

    [Fact]
    public void CsvAndJsonReplayMatchAndReportsAreCultureInvariant()
    {
        string candlesCsv = Write("candles.csv", """
            time,open,high,low,close,volume
            2027-01-01T00:00:00Z,100,105,99,103,100
            """);
        string candlesJson = Write("candles.json", """
            [{"time":"2027-01-01T00:00:00Z","open":100,"high":105,"low":99,"close":103,"volume":100}]
            """);
        string ordersCsv = Write("orders.csv", """
            id,time,side,type,quantity,price
            entry,2027-01-01,buy,market,1,
            """);
        string ordersJson = Write("orders.json", """
            [{"id":"entry","time":"2027-01-01T00:00:00Z","side":"buy","type":"market","quantity":1}]
            """);

        ReplayResult CsvReplay() => ReplayEngine.Run(ReplayFiles.ReadCandles(candlesCsv), ReplayFiles.ReadOrders(ordersCsv));
        ReplayResult first = CsvReplay();
        string json = ReplayFiles.ToJson(first), markdown = ReplayFiles.ToMarkdown(first);
        CultureInfo before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            ReplayResult second = ReplayEngine.Run(ReplayFiles.ReadCandles(candlesJson), ReplayFiles.ReadOrders(ordersJson));
            Assert.Equal(json, ReplayFiles.ToJson(second));
            Assert.Equal(json, ReplayFiles.ToJson(CsvReplay()));
            Assert.Equal(markdown, ReplayFiles.ToMarkdown(second));
            Assert.Contains("| Total Trades | 0 |", markdown);
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Fact]
    public void LoadsEmptyInputs()
    {
        Assert.Empty(ReplayFiles.ReadCandles(Write("empty.csv", "time,open,high,low,close,volume\n")));
        Assert.Empty(ReplayFiles.ReadOrders(Write("empty.json", "[]")));
    }

    [Fact]
    public void MalformedInputsAreRejected()
    {
        string path = Write("broken.csv", "time,open,high,low,close,volume\ninvalid,1,1,1,1,1");
        Assert.Contains("broken.csv:2:", Assert.Throws<FormatException>(() => ReplayFiles.ReadCandles(path)).Message);
        string missing = Write("missing.json", """[{"id":"a","type":"market","quantity":1}]""");
        Assert.Throws<JsonException>(() => ReplayFiles.ReadOrders(missing));
        string nullRecord = Write("null.json", "[null]");
        Assert.Throws<FormatException>(() => ReplayFiles.ReadCandles(nullRecord));
    }

    private string Write(string name, string content)
    {
        string path = Path.Combine(directory.FullName, name);
        File.WriteAllText(path, content);
        return path;
    }

    public void Dispose() => directory.Delete(recursive: true);
}
