namespace ZeroSum.Api;

public static class MicrosecondClock
{
    public static DateTimeOffset UtcNow()
    {
        return Truncate(DateTimeOffset.UtcNow);
    }

    public static DateTimeOffset Truncate(DateTimeOffset time)
    {
        return new DateTimeOffset(time.UtcTicks - time.UtcTicks % (TimeSpan.TicksPerMillisecond / 1000), TimeSpan.Zero);
    }
}
