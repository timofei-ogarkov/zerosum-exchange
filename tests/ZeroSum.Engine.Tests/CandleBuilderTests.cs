namespace ZeroSum.Engine.Tests;

public class CandleBuilderTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 14, 10, 30, 0, TimeSpan.Zero);

    [Fact]
    public void Add_ThreeTradesInOneMinute_BuildsOneCandle()
    {
        var builder = new CandleBuilder();
        builder.Add(100m, 1m, Start.AddSeconds(5));
        builder.Add(102m, 2m, Start.AddSeconds(20));
        builder.Add(99m, 0.5m, Start.AddSeconds(59));

        var candle = Assert.Single(builder.Candles);
        Assert.Equal(Start, candle.Minute);
        Assert.Equal(100m, candle.Open);
        Assert.Equal(102m, candle.High);
        Assert.Equal(99m, candle.Low);
        Assert.Equal(99m, candle.Close);
        Assert.Equal(3.5m, candle.Volume);
    }

    [Fact]
    public void Add_TradeInNextMinute_StartsNewCandle()
    {
        var builder = new CandleBuilder();
        builder.Add(100m, 1m, Start.AddSeconds(30));
        builder.Add(101m, 2m, Start.AddMinutes(1).AddSeconds(1));

        Assert.Equal(2, builder.Candles.Count);
        Assert.Equal(Start.AddMinutes(1), builder.Candles[1].Minute);
        Assert.Equal(101m, builder.Candles[1].Open);
        Assert.Equal(100m, builder.Candles[0].Close);
    }

    [Fact]
    public void Last_ReturnsNewestCandlesInTimeOrder()
    {
        var builder = new CandleBuilder();
        for (int i = 0; i < 5; i++)
        {
            builder.Add(100m + i, 1m, Start.AddMinutes(i));
        }

        var last = builder.Last(2);

        Assert.Equal(new[] { 103m, 104m }, last.Select(c => c.Open));
    }
}
