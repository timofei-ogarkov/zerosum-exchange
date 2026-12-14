namespace ZeroSum.Api.Tests;

public class MicrosecondClockTests
{
  [Fact]
  public void Truncate_DropsTheSeventhDigit()
  {
    var time = new DateTimeOffset(2026, 12, 15, 10, 30, 0, TimeSpan.Zero).AddTicks(1_234_567);

    var truncated = MicrosecondClock.Truncate(time);

    Assert.Equal("2026-12-15T10:30:00.1234560+00:00", truncated.ToString("O"));
  }

  [Fact]
  public void Truncate_ConvertsToUtc()
  {
    var time = new DateTimeOffset(2026, 12, 15, 12, 30, 0, TimeSpan.FromHours(2));

    Assert.Equal(TimeSpan.Zero, MicrosecondClock.Truncate(time).Offset);
    Assert.Equal(time, MicrosecondClock.Truncate(time));
  }
}
