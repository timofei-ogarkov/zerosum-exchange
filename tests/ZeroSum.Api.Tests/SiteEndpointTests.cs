using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using static ZeroSum.Api.Tests.TestClients;

namespace ZeroSum.Api.Tests;

[Collection("Database")]
public class SiteEndpointTests
{
  private readonly PostgresFixture _db;

  public SiteEndpointTests(PostgresFixture db)
  {
    _db = db;
  }

  [Fact]
  public async Task GetTrades_ReturnsNewestFirstWithTheTakerSide()
  {
    using var factory = new ExchangeFactory(_db.NewDatabase());
    var anna = await CreateLoggedInClientAsync(factory, "anna");
    var bob = await CreateLoggedInClientAsync(factory, "bob");
    await PlaceOrderAsync(bob, new { side = "Sell", type = "Limit", price = 100.50m, quantity = 3m });
    await PlaceOrderAsync(anna, new { side = "Buy", type = "Limit", price = 100.50m, quantity = 1m });
    await PlaceOrderAsync(anna, new { side = "Buy", type = "Limit", price = 99.00m, quantity = 1m });
    await PlaceOrderAsync(bob, new { side = "Sell", type = "Market", quantity = 1m });

    var trades = await factory.CreateClient().GetFromJsonAsync<JsonElement>("/trades?limit=10");

    Assert.Equal(2, trades.GetArrayLength());
    Assert.Equal(99.00m, trades[0].GetProperty("price").GetDecimal());
    Assert.Equal("Sell", trades[0].GetProperty("side").GetString());
    Assert.Equal(100.50m, trades[1].GetProperty("price").GetDecimal());
    Assert.Equal("Buy", trades[1].GetProperty("side").GetString());
    Assert.Equal(1m, trades[1].GetProperty("quantity").GetDecimal());
  }

  [Fact]
  public async Task GetTrades_LimitsTheCount()
  {
    using var factory = new ExchangeFactory(_db.NewDatabase());
    var anna = await CreateLoggedInClientAsync(factory, "anna");
    var bob = await CreateLoggedInClientAsync(factory, "bob");
    await PlaceOrderAsync(bob, new { side = "Sell", type = "Limit", price = 100.00m, quantity = 3m });
    for (var i = 0; i < 3; i++)
    {
      await PlaceOrderAsync(anna, new { side = "Buy", type = "Limit", price = 100.00m, quantity = 1m });
    }

    var trades = await factory.CreateClient().GetFromJsonAsync<JsonElement>("/trades?limit=2");

    Assert.Equal(2, trades.GetArrayLength());
  }

  [Fact]
  public async Task GetLedgerCheck_SumsToZeroAfterTradingAndCancelling()
  {
    using var factory = new ExchangeFactory(_db.NewDatabase());
    var anna = await CreateLoggedInClientAsync(factory, "anna");
    var bob = await CreateLoggedInClientAsync(factory, "bob");
    await PlaceOrderAsync(bob, new { side = "Sell", type = "Limit", price = 100.50m, quantity = 5m });
    await PlaceOrderAsync(anna, new { side = "Buy", type = "Limit", price = 101.00m, quantity = 3m });
    var resting = await PlaceOrderAsync(anna, new { side = "Buy", type = "Limit", price = 99.00m, quantity = 2m });
    var cancel = await anna.DeleteAsync($"/orders/{resting}");
    cancel.EnsureSuccessStatusCode();

    var check = await factory.CreateClient().GetFromJsonAsync<JsonElement>("/ledger/check");

    Assert.Equal(0m, check.GetProperty("usd").GetDecimal());
    Assert.Equal(0m, check.GetProperty("gold").GetDecimal());
    Assert.True(check.GetProperty("balanced").GetBoolean());
  }

  [Fact]
  public async Task GetLeaderboard_RanksByValueAtTheLastPrice()
  {
    using var factory = new ExchangeFactory(_db.NewDatabase());
    var anna = await CreateLoggedInClientAsync(factory, "anna");
    var bob = await CreateLoggedInClientAsync(factory, "bob");
    await CreateLoggedInClientAsync(factory, "carl");
    await PlaceOrderAsync(bob, new { side = "Sell", type = "Limit", price = 100.00m, quantity = 2m });
    await PlaceOrderAsync(anna, new { side = "Buy", type = "Limit", price = 100.00m, quantity = 2m });
    await PlaceOrderAsync(anna, new { side = "Sell", type = "Limit", price = 102.00m, quantity = 1m });
    await PlaceOrderAsync(bob, new { side = "Buy", type = "Limit", price = 102.00m, quantity = 1m });

    var board = await factory.CreateClient().GetFromJsonAsync<JsonElement>("/leaderboard");

    Assert.Equal(102.00m, board.GetProperty("price").GetDecimal());
    var entries = board.GetProperty("entries");
    Assert.Equal(3, entries.GetArrayLength());
    Assert.Equal("anna", entries[0].GetProperty("userName").GetString());
    Assert.Equal(1, entries[0].GetProperty("rank").GetInt32());
    Assert.Equal(11024m, entries[0].GetProperty("value").GetDecimal());
    Assert.Equal(4m, entries[0].GetProperty("profit").GetDecimal());
    Assert.Equal("carl", entries[1].GetProperty("userName").GetString());
    Assert.Equal(0m, entries[1].GetProperty("profit").GetDecimal());
    Assert.Equal("bob", entries[2].GetProperty("userName").GetString());
    Assert.Equal(-4m, entries[2].GetProperty("profit").GetDecimal());
  }

  [Fact]
  public async Task GetLeaderboard_LeavesOutDeletedAccounts()
  {
    using var factory = new ExchangeFactory(_db.NewDatabase());
    var anna = await CreateLoggedInClientAsync(factory, "anna");
    await CreateLoggedInClientAsync(factory, "bob");
    var delete = await anna.DeleteAsync("/me");
    delete.EnsureSuccessStatusCode();

    var board = await factory.CreateClient().GetFromJsonAsync<JsonElement>("/leaderboard");

    var entry = Assert.Single(board.GetProperty("entries").EnumerateArray());
    Assert.Equal("bob", entry.GetProperty("userName").GetString());
  }

  [Fact]
  public async Task GetChatDirect_RequiresLogin()
  {
    using var factory = new ExchangeFactory(_db.NewDatabase());

    var response = await factory.CreateClient().GetAsync("/chat/direct");

    Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
  }
}
