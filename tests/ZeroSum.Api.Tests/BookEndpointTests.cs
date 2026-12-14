using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Npgsql;
using static ZeroSum.Api.Tests.TestClients;

namespace ZeroSum.Api.Tests;

[Collection("Database")]
public class BookEndpointTests
{
  private readonly PostgresFixture _db;

  public BookEndpointTests(PostgresFixture db)
  {
    _db = db;
  }

  [Fact]
  public async Task GetBook_EmptyBook_ReturnsEmptySides()
  {
    using var factory = new ExchangeFactory(_db.NewDatabase());
    var client = factory.CreateClient();

    var response = await client.GetAsync("/book");
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var book = await response.Content.ReadFromJsonAsync<JsonElement>();

    Assert.Empty(book.GetProperty("bids").EnumerateArray());
    Assert.Empty(book.GetProperty("asks").EnumerateArray());
  }

  [Fact]
  public async Task PostOrder_LimitSell_ShowsUpAsBestAsk()
  {
    using var factory = new ExchangeFactory(_db.NewDatabase());
    var client = await CreateLoggedInClientAsync(factory, "anna");

    var response = await client.PostAsJsonAsync("/orders", new { side = "Sell", type = "Limit", price = 100.50m, quantity = 5m });

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    Assert.Equal(100.50m, await BestAskAsync(client));
  }

  [Fact]
  public async Task PostOrder_PriceOffTick_ReturnsBadRequest()
  {
    using var factory = new ExchangeFactory(_db.NewDatabase());
    var client = await CreateLoggedInClientAsync(factory, "anna");

    var response = await client.PostAsJsonAsync("/orders", new { side = "Buy", type = "Limit", price = 100.005m, quantity = 5m });
    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
  }

  [Fact]
  public async Task PostOrder_NotLoggedIn_ReturnsUnauthorized()
  {
    using var factory = new ExchangeFactory(_db.NewDatabase());
    var client = factory.CreateClient();

    var response = await client.PostAsJsonAsync("/orders", new { side = "Sell", type = "Limit", price = 100.50m, quantity = 5m });

    Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
  }

  [Fact]
  public async Task DeleteOrder_ExistingOrder_ReturnsOkAndRemovesFromBook()
  {
    using var factory = new ExchangeFactory(_db.NewDatabase());
    var client = await CreateLoggedInClientAsync(factory, "anna");

    long orderId = await PlaceOrderAsync(client, new { side = "Sell", type = "Limit", price = 101.50m, quantity = 10m });

    var deleteResponse = await client.DeleteAsync($"/orders/{orderId}");

    Assert.Equal(HttpStatusCode.OK, deleteResponse.StatusCode);
    Assert.Null(await BestAskAsync(client));
  }

  [Fact]
  public async Task DeleteOrder_UnknownId_ReturnsNotFound()
  {
    using var factory = new ExchangeFactory(_db.NewDatabase());
    var client = await CreateLoggedInClientAsync(factory, "anna");

    var response = await client.DeleteAsync("/orders/999");

    Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
  }

  [Fact]
  public async Task PostOrder_ThousandParallelOrders_AllGetUniqueIds()
  {
    using var factory = new ExchangeFactory(_db.NewDatabase());
    var registrations = new List<Task<HttpClient>>();
    for (int i = 0; i < 1000; i++)
    {
      registrations.Add(CreateLoggedInClientAsync(factory, $"trader{i}"));
    }
    var clients = await Task.WhenAll(registrations);

    var tasks = new List<Task<HttpResponseMessage>>();
    foreach (var client in clients)
    {
      var response = client.PostAsJsonAsync("/orders", new { side = "Sell", type = "Limit", price = 100.00m, quantity = 10m });
      tasks.Add(response);
    }
    var responses = await Task.WhenAll(tasks);

    var orderIds = new HashSet<long>();
    foreach (var response in responses)
    {
      Assert.Equal(HttpStatusCode.OK, response.StatusCode);
      var body = await response.Content.ReadFromJsonAsync<JsonElement>();
      long orderId = body.GetProperty("orderId").GetInt64();
      orderIds.Add(orderId);
    }
    Assert.Equal(1000, orderIds.Count);
  }

  [Fact]
  public async Task GetMe_NotLoggedIn_ReturnsUnauthorized()
  {
    using var factory = new ExchangeFactory(_db.NewDatabase());
    var client = factory.CreateClient();

    var response = await client.GetAsync("/me");

    Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
  }

  [Fact]
  public async Task GetMe_AfterRegister_ShowsStartingBalance()
  {
    using var factory = new ExchangeFactory(_db.NewDatabase());
    var client = await CreateLoggedInClientAsync(factory, "anna");

    var me = await GetMeAsync(client);

    Assert.Equal("anna", me.GetProperty("userName").GetString());
    Assert.Equal(10000m, me.GetProperty("usdAvailable").GetDecimal());
    Assert.Equal(0m, me.GetProperty("usdReserved").GetDecimal());
    Assert.Equal(10m, me.GetProperty("goldAvailable").GetDecimal());
    Assert.Equal(0m, me.GetProperty("goldReserved").GetDecimal());
  }

  [Fact]
  public async Task PostOrder_BuyMoreThanBalance_ReturnsBadRequest()
  {
    using var factory = new ExchangeFactory(_db.NewDatabase());
    var client = await CreateLoggedInClientAsync(factory, "anna");

    var response = await client.PostAsJsonAsync("/orders", new { side = "Buy", type = "Limit", price = 200.00m, quantity = 100m });

    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
  }

  [Fact]
  public async Task PostOrder_LimitSell_ReservesGold()
  {
    using var factory = new ExchangeFactory(_db.NewDatabase());
    var client = await CreateLoggedInClientAsync(factory, "anna");

    await PlaceOrderAsync(client, new { side = "Sell", type = "Limit", price = 100.50m, quantity = 5m });

    var me = await GetMeAsync(client);
    Assert.Equal(5m, me.GetProperty("goldAvailable").GetDecimal());
    Assert.Equal(5m, me.GetProperty("goldReserved").GetDecimal());
  }

  [Fact]
  public async Task PostOrder_PriceOffTick_KeepsBalanceUntouched()
  {
    using var factory = new ExchangeFactory(_db.NewDatabase());
    var client = await CreateLoggedInClientAsync(factory, "anna");

    var response = await client.PostAsJsonAsync("/orders", new { side = "Buy", type = "Limit", price = 100.005m, quantity = 5m });

    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    var me = await GetMeAsync(client);
    Assert.Equal(0m, me.GetProperty("usdReserved").GetDecimal());
    Assert.Equal(10000m, me.GetProperty("usdAvailable").GetDecimal());
  }

  [Fact]
  public async Task PostOrder_CrossingOrders_MovesUsdAndGold()
  {
    using var factory = new ExchangeFactory(_db.NewDatabase());
    var anna = await CreateLoggedInClientAsync(factory, "anna");
    var bob = await CreateLoggedInClientAsync(factory, "bob");

    await PlaceOrderAsync(bob, new { side = "Sell", type = "Limit", price = 100.50m, quantity = 3m });
    await PlaceOrderAsync(anna, new { side = "Buy", type = "Limit", price = 100.50m, quantity = 3m });

    var annaMe = await GetMeAsync(anna);
    Assert.Equal(9698.50m, annaMe.GetProperty("usdAvailable").GetDecimal());
    Assert.Equal(0m, annaMe.GetProperty("usdReserved").GetDecimal());
    Assert.Equal(13m, annaMe.GetProperty("goldAvailable").GetDecimal());
    var bobMe = await GetMeAsync(bob);
    Assert.Equal(10301.50m, bobMe.GetProperty("usdAvailable").GetDecimal());
    Assert.Equal(7m, bobMe.GetProperty("goldAvailable").GetDecimal());
    Assert.Equal(0m, bobMe.GetProperty("goldReserved").GetDecimal());
  }

  [Fact]
  public async Task PostOrder_BuyAboveBestAsk_ReturnsPriceDifference()
  {
    using var factory = new ExchangeFactory(_db.NewDatabase());
    var anna = await CreateLoggedInClientAsync(factory, "anna");
    var bob = await CreateLoggedInClientAsync(factory, "bob");

    await PlaceOrderAsync(bob, new { side = "Sell", type = "Limit", price = 100.00m, quantity = 3m });
    await PlaceOrderAsync(anna, new { side = "Buy", type = "Limit", price = 101.00m, quantity = 3m });

    var me = await GetMeAsync(anna);
    Assert.Equal(9700m, me.GetProperty("usdAvailable").GetDecimal());
    Assert.Equal(0m, me.GetProperty("usdReserved").GetDecimal());
  }

  [Fact]
  public async Task PostOrder_MarketSellWithNoBuyers_ReturnsGold()
  {
    using var factory = new ExchangeFactory(_db.NewDatabase());
    var client = await CreateLoggedInClientAsync(factory, "anna");

    var response = await client.PostAsJsonAsync("/orders", new { side = "Sell", type = "Market", quantity = 2m });

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var me = await GetMeAsync(client);
    Assert.Equal(10m, me.GetProperty("goldAvailable").GetDecimal());
    Assert.Equal(0m, me.GetProperty("goldReserved").GetDecimal());
  }

  [Fact]
  public async Task DeleteOrder_ReleasesReserve()
  {
    using var factory = new ExchangeFactory(_db.NewDatabase());
    var client = await CreateLoggedInClientAsync(factory, "anna");

    long orderId = await PlaceOrderAsync(client, new { side = "Buy", type = "Limit", price = 99.00m, quantity = 2m });
    await client.DeleteAsync($"/orders/{orderId}");

    var me = await GetMeAsync(client);
    Assert.Equal(10000m, me.GetProperty("usdAvailable").GetDecimal());
    Assert.Equal(0m, me.GetProperty("usdReserved").GetDecimal());
  }

  [Fact]
  public async Task DeleteOrder_PartlyFilled_ReleasesOnlyRemainder()
  {
    using var factory = new ExchangeFactory(_db.NewDatabase());
    var anna = await CreateLoggedInClientAsync(factory, "anna");
    var bob = await CreateLoggedInClientAsync(factory, "bob");

    long orderId = await PlaceOrderAsync(anna, new { side = "Buy", type = "Limit", price = 100.00m, quantity = 5m });
    await PlaceOrderAsync(bob, new { side = "Sell", type = "Limit", price = 100.00m, quantity = 2m });
    await anna.DeleteAsync($"/orders/{orderId}");

    var me = await GetMeAsync(anna);
    Assert.Equal(0m, me.GetProperty("usdReserved").GetDecimal());
    Assert.Equal(9800m, me.GetProperty("usdAvailable").GetDecimal());
  }

  [Fact]
  public async Task DeleteOrder_SomeoneElses_ReturnsForbidden()
  {
    using var factory = new ExchangeFactory(_db.NewDatabase());
    var anna = await CreateLoggedInClientAsync(factory, "anna");
    var bob = await CreateLoggedInClientAsync(factory, "bob");

    long orderId = await PlaceOrderAsync(anna, new { side = "Sell", type = "Limit", price = 101.00m, quantity = 2m });
    var response = await bob.DeleteAsync($"/orders/{orderId}");

    Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    Assert.Equal(101.00m, await BestAskAsync(anna));
  }

  [Fact]
  public async Task GetMyOrders_AfterOneCancel_ReturnsOne()
  {
    using var factory = new ExchangeFactory(_db.NewDatabase());
    var anna = await CreateLoggedInClientAsync(factory, "anna");
    var bob = await CreateLoggedInClientAsync(factory, "bob");

    long first = await PlaceOrderAsync(anna, new { side = "Buy", type = "Limit", price = 99.00m, quantity = 2m });
    long second = await PlaceOrderAsync(anna, new { side = "Sell", type = "Limit", price = 101.00m, quantity = 3m });
    await PlaceOrderAsync(bob, new { side = "Sell", type = "Limit", price = 102.00m, quantity = 1m });
    await anna.DeleteAsync($"/orders/{first}");

    var mine = await anna.GetFromJsonAsync<JsonElement>("/orders/mine");

    var order = Assert.Single(mine.EnumerateArray());
    Assert.Equal(second, order.GetProperty("orderId").GetInt64());
    Assert.Equal("Sell", order.GetProperty("side").GetString());
    Assert.Equal(101.00m, order.GetProperty("price").GetDecimal());
    Assert.Equal(3m, order.GetProperty("remaining").GetDecimal());
  }

  [Fact]
  public async Task AfterTrade_DatabaseEntriesSumToZero()
  {
    using var factory = new ExchangeFactory(_db.NewDatabase());
    var anna = await CreateLoggedInClientAsync(factory, "anna");
    var bob = await CreateLoggedInClientAsync(factory, "bob");

    await PlaceOrderAsync(bob, new { side = "Sell", type = "Limit", price = 100.50m, quantity = 3m });
    await PlaceOrderAsync(anna, new { side = "Buy", type = "Limit", price = 101.00m, quantity = 5m });

    var sums = await SumEntriesByAssetAsync(factory.ConnectionString);
    Assert.Equal(2, sums.Count);
    Assert.All(sums.Values, sum => Assert.Equal(0m, sum));
  }

  [Fact]
  public async Task PostOrder_Crossing_SavesOrdersTradesAndEntries()
  {
    using var factory = new ExchangeFactory(_db.NewDatabase());
    var anna = await CreateLoggedInClientAsync(factory, "anna");
    var bob = await CreateLoggedInClientAsync(factory, "bob");

    long sellId = await PlaceOrderAsync(bob, new { side = "Sell", type = "Limit", price = 100.50m, quantity = 3m });
    long buyId = await PlaceOrderAsync(anna, new { side = "Buy", type = "Limit", price = 100.50m, quantity = 3m });

    await using var connection = new NpgsqlConnection(factory.ConnectionString);
    await connection.OpenAsync();
    await using var orders = new NpgsqlCommand("SELECT id, status, filled FROM orders ORDER BY id", connection);
    var rows = new List<(long Id, string Status, decimal Filled)>();
    await using (var reader = await orders.ExecuteReaderAsync())
    {
      while (await reader.ReadAsync())
      {
        rows.Add((reader.GetInt64(0), reader.GetString(1), reader.GetDecimal(2)));
      }
    }
    Assert.Equal(new[] { (sellId, "Filled", 3m), (buyId, "Filled", 3m) }, rows);
    await using var trades = new NpgsqlCommand("SELECT COUNT(*) FROM trades WHERE buyer_id = 'anna' AND seller_id = 'bob' AND price = 100.50 AND quantity = 3", connection);
    Assert.Equal(1L, await trades.ExecuteScalarAsync());
    var sums = await SumEntriesByAssetAsync(factory.ConnectionString);
    Assert.All(sums.Values, sum => Assert.Equal(0m, sum));
  }

  [Fact]
  public async Task PostOrder_QuantityFinerThanStep_ReturnsBadRequest()
  {
    using var factory = new ExchangeFactory(_db.NewDatabase());
    var client = await CreateLoggedInClientAsync(factory, "anna");

    var response = await client.PostAsJsonAsync("/orders", new { side = "Sell", type = "Limit", price = 100.50m, quantity = 0.00001m });

    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
  }

  private static async Task<Dictionary<string, decimal>> SumEntriesByAssetAsync(string connectionString)
  {
    await using var connection = new NpgsqlConnection(connectionString);
    await connection.OpenAsync();
    await using var command = new NpgsqlCommand("SELECT asset, SUM(amount) FROM ledger_entries GROUP BY asset", connection);
    await using var reader = await command.ExecuteReaderAsync();
    var sums = new Dictionary<string, decimal>();
    while (await reader.ReadAsync())
    {
      sums[reader.GetString(0)] = reader.GetDecimal(1);
    }
    return sums;
  }

  [Fact]
  public async Task GetBook_TwoPrices_ReturnsTwoAskLevels()
  {
    using var factory = new ExchangeFactory(_db.NewDatabase());
    var anna = await CreateLoggedInClientAsync(factory, "anna");
    var bob = await CreateLoggedInClientAsync(factory, "bob");

    await PlaceOrderAsync(anna, new { side = "Sell", type = "Limit", price = 101.00m, quantity = 2m });
    await PlaceOrderAsync(bob, new { side = "Sell", type = "Limit", price = 101.00m, quantity = 3m });
    await PlaceOrderAsync(bob, new { side = "Sell", type = "Limit", price = 102.00m, quantity = 1m });
    await PlaceOrderAsync(anna, new { side = "Buy", type = "Limit", price = 99.00m, quantity = 4m });

    var book = await anna.GetFromJsonAsync<JsonElement>("/book");
    var asks = book.GetProperty("asks").EnumerateArray().Select(l => (l.GetProperty("price").GetDecimal(), l.GetProperty("quantity").GetDecimal())).ToList();
    var bids = book.GetProperty("bids").EnumerateArray().Select(l => (l.GetProperty("price").GetDecimal(), l.GetProperty("quantity").GetDecimal())).ToList();

    Assert.Equal(new[] { (101.00m, 5m), (102.00m, 1m) }, asks);
    Assert.Equal(new[] { (99.00m, 4m) }, bids);
  }

  [Fact]
  public async Task PostOrder_BuyWalksTwoLevels_SettlesBothTrades()
  {
    using var factory = new ExchangeFactory(_db.NewDatabase());
    var anna = await CreateLoggedInClientAsync(factory, "anna");
    var bob = await CreateLoggedInClientAsync(factory, "bob");

    await PlaceOrderAsync(bob, new { side = "Sell", type = "Limit", price = 100.00m, quantity = 1m });
    await PlaceOrderAsync(bob, new { side = "Sell", type = "Limit", price = 102.00m, quantity = 2m });
    var response = await anna.PostAsJsonAsync("/orders", new { side = "Buy", type = "Limit", price = 102.00m, quantity = 3m });

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var annaMe = await GetMeAsync(anna);
    Assert.Equal(9696.00m, annaMe.GetProperty("usdAvailable").GetDecimal());
    Assert.Equal(0m, annaMe.GetProperty("usdReserved").GetDecimal());
    Assert.Equal(13m, annaMe.GetProperty("goldAvailable").GetDecimal());
    var bobMe = await GetMeAsync(bob);
    Assert.Equal(10304.00m, bobMe.GetProperty("usdAvailable").GetDecimal());
    Assert.Empty((await anna.GetFromJsonAsync<JsonElement>("/orders/mine")).EnumerateArray());
  }

  private static async Task<decimal?> BestAskAsync(HttpClient client)
  {
    var book = await client.GetFromJsonAsync<JsonElement>("/book");
    var asks = book.GetProperty("asks");
    return asks.GetArrayLength() == 0 ? null : asks[0].GetProperty("price").GetDecimal();
  }
}
