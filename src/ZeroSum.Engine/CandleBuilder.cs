namespace ZeroSum.Engine;

public record Candle(DateTimeOffset Minute, decimal Open, decimal High, decimal Low, decimal Close, decimal Volume);

public class CandleBuilder
{
    public const int MaxCandles = 10_000;
    private readonly List<Candle> _candles = new();

    public IReadOnlyList<Candle> Candles => _candles;

    public void Add(decimal price, decimal quantity, DateTimeOffset time)
    {
        var utc = time.ToUniversalTime();
        var minute = new DateTimeOffset(utc.Ticks - utc.Ticks % TimeSpan.TicksPerMinute, TimeSpan.Zero);
        if (_candles.Count > 0 && minute <= _candles[^1].Minute)
        {
            var last = _candles[^1];
            _candles[^1] = last with
            {
                High = Math.Max(last.High, price),
                Low = Math.Min(last.Low, price),
                Close = price,
                Volume = last.Volume + quantity
            };
            return;
        }
        _candles.Add(new Candle(minute, price, price, price, price, quantity));
        if (_candles.Count > MaxCandles)
        {
            _candles.RemoveAt(0);
        }
    }

    public IReadOnlyList<Candle> Last(int count)
    {
        return _candles.Skip(Math.Max(0, _candles.Count - count)).ToList();
    }
}
