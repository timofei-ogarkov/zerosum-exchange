using System.Net.Http.Json;
using System.Text.Json;
using static ZeroSum.Api.Tests.TestClients;

namespace ZeroSum.Api.Tests;

[Collection("Database")]
public class RecoveryTests
{
  private readonly PostgresFixture _db;

  public RecoveryTests(PostgresFixture db)
  {
    _db = db;
  }

  [Fact]
  public async Task Restart_RebuildsBookAndBalances()
  {
    var connectionString = _db.NewDatabase();
    Snapshot before;
    long lastOrderId;
    using (var first = new ExchangeFactory(connectionString))
    {
      var anna = await CreateLoggedInClientAsync(first, "anna");
      var bob = await CreateLoggedInClientAsync(first, "bob");
      await PlaceOrderAsync(bob, new { side = "Sell", type = "Limit", price = 101.00m, quantity = 3m });
      await PlaceOrderAsync(bob, new { side = "Sell", type = "Limit", price = 102.00m, quantity = 2m });
      await PlaceOrderAsync(anna, new { side = "Buy", type = "Limit", price = 99.50m, quantity = 5m });
      long cancelled = await PlaceOrderAsync(anna, new { side = "Buy", type = "Limit", price = 98.00m, quantity = 1m });
      await anna.DeleteAsync($"/orders/{cancelled}");
      lastOrderId = await PlaceOrderAsync(bob, new { side = "Sell", type = "Limit", price = 99.50m, quantity = 1.5m });
      before = await TakeSnapshotAsync(anna, bob);
    }

    using var second = new ExchangeFactory(connectionString);
    var annaAgain = await LogInClientAsync(second, "anna");
    var bobAgain = await LogInClientAsync(second, "bob");
    var after = await TakeSnapshotAsync(annaAgain, bobAgain);

    Assert.Equal(before, after);
    long nextOrderId = await PlaceOrderAsync(annaAgain, new { side = "Buy", type = "Limit", price = 97.00m, quantity = 1m });
    Assert.Equal(lastOrderId + 1, nextOrderId);
  }

  [Fact]
  public async Task GetCandles_AfterTrades_SurviveRestart()
  {
    var connectionString = _db.NewDatabase();
    string before;
    using (var first = new ExchangeFactory(connectionString))
    {
      var anna = await CreateLoggedInClientAsync(first, "anna");
      var bob = await CreateLoggedInClientAsync(first, "bob");
      await PlaceOrderAsync(bob, new { side = "Sell", type = "Limit", price = 100.00m, quantity = 1m });
      await PlaceOrderAsync(bob, new { side = "Sell", type = "Limit", price = 102.00m, quantity = 2m });
      await PlaceOrderAsync(anna, new { side = "Buy", type = "Limit", price = 102.00m, quantity = 3m });
      var candles = await anna.GetFromJsonAsync<JsonElement>("/candles?minutes=60");
      var candle = Assert.Single(candles.EnumerateArray());
      Assert.Equal(100.00m, candle.GetProperty("open").GetDecimal());
      Assert.Equal(102.00m, candle.GetProperty("high").GetDecimal());
      Assert.Equal(102.00m, candle.GetProperty("close").GetDecimal());
      Assert.Equal(3m, candle.GetProperty("volume").GetDecimal());
      before = Normalize(candles);
    }

    using var second = new ExchangeFactory(connectionString);
    var after = await second.CreateClient().GetFromJsonAsync<JsonElement>("/candles");

    Assert.Equal(before, Normalize(after));
  }

  private record Snapshot(string Book, string Anna, string Bob, string AnnaOrders, string BobOrders);

  private static async Task<Snapshot> TakeSnapshotAsync(HttpClient anna, HttpClient bob)
  {
    return new Snapshot(
      Normalize(await anna.GetFromJsonAsync<JsonElement>("/book")),
      Normalize(await GetMeAsync(anna)),
      Normalize(await GetMeAsync(bob)),
      Normalize(await anna.GetFromJsonAsync<JsonElement>("/orders/mine")),
      Normalize(await bob.GetFromJsonAsync<JsonElement>("/orders/mine")));
  }

  private static string Normalize(JsonElement element)
  {
    return element.ValueKind switch
    {
      JsonValueKind.Object => "{" + string.Join(",", element.EnumerateObject().Select(p => p.Name + ":" + Normalize(p.Value))) + "}",
      JsonValueKind.Array => "[" + string.Join(",", element.EnumerateArray().Select(Normalize)) + "]",
      JsonValueKind.Number => (element.GetDecimal() / 1.000000000000000000000000000000000m).ToString(System.Globalization.CultureInfo.InvariantCulture),
      JsonValueKind.String when DateTimeOffset.TryParse(element.GetString(), out var time) => time.ToUnixTimeMilliseconds().ToString(),
      _ => element.GetRawText()
    };
  }
}
