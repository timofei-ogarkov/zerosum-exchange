using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using ZeroSum.Engine;

namespace ZeroSum.Api.Tests;

public class BookEndpointTests
{
  [Fact]
  public async Task GetBook_EmptyBook_ReturnsNullBestPrices()
  {
    var factory = new WebApplicationFactory<Program>();
    var client = factory.CreateClient();

    var response = await client.GetAsync("/book");
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var body = await response.Content.ReadAsStringAsync();

    Assert.Contains("\"bestBid\":null", body);
    Assert.Contains("\"bestAsk\":null", body);
  }

  [Fact]
  public async Task PostOrder_LimitSell_ShowsUpAsBestAsk()
  {
    var factory = new WebApplicationFactory<Program>();
    var client = factory.CreateClient();

    var response = await client.PostAsJsonAsync("/orders", new { traderId = "anna", side = "Sell", type = "Limit", price = 100.50m, quantity = 5m });

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var body = await client.GetStringAsync("/book");
    Assert.Contains("\"bestAsk\":100.50", body);
  }
  [Fact]
  public async Task PostOrder_PriceOffTick_ReturnsBadRequest()
  {
    var factory = new WebApplicationFactory<Program>();
    var client = factory.CreateClient();

    var response = await client.PostAsJsonAsync("/orders", new { traderId = "anna", side = "Buy", type = "Limit", price = 100.005m, quantity = 5m });
    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
  }
  [Fact]
  public async Task DeleteOrder_ExistingOrder_ReturnsOkAndRemovesFromBook()
  {
    var factory = new WebApplicationFactory<Program>();
    var client = factory.CreateClient();

    var response = await client.PostAsJsonAsync("/orders", new { traderId = "anna", side = "Sell", type = "Limit", price = 101.50m, quantity = 10m });

    var body = await response.Content.ReadFromJsonAsync<JsonElement>();
    long orderId = body.GetProperty("orderId").GetInt64();

    var deleteResponse = await client.DeleteAsync($"/orders/{orderId}");

    Assert.Equal(HttpStatusCode.OK, deleteResponse.StatusCode);
    var bookBody = await client.GetStringAsync("/book");
    Assert.Contains("\"bestAsk\":null", bookBody);
  }

  [Fact]
  public async Task DeleteOrder_UnknownId_ReturnsNotFound()
  {
    var factory = new WebApplicationFactory<Program>();
    var client = factory.CreateClient();

    var response = await client.DeleteAsync("/orders/999");

    Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
  }

  [Fact]
  public async Task PostOrder_ThousandParallelOrders_AllGetUniqueIds()
  {
    var factory = new WebApplicationFactory<Program>();
    var client = factory.CreateClient();

    var tasks = new List<Task<HttpResponseMessage>>();
    for(int i = 0; i < 1000; i++)
    {
      var response = client.PostAsJsonAsync("/orders", new { traderId = $"trader{i}", side = "Sell", type = "Limit", price = 100.00m, quantity = 10m });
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
  public async Task GetAccount_UnknownTrader_ReturnsNotFound()
  {
    var factory = new WebApplicationFactory<Program>();
    var client = factory.CreateClient();

    var response = await client.GetAsync("/accounts/nobody");

    Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
  }

  [Fact]
  public async Task PostOrder_FirstOrder_OpensAccountWithStartingBalance()
  {
    var factory = new WebApplicationFactory<Program>();
    var client = factory.CreateClient();

    await client.PostAsJsonAsync("/orders", new { traderId = "anna", side = "Sell", type = "Limit", price = 100.50m, quantity = 5m });
    var response = await client.GetAsync("/accounts/anna");

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var body = await response.Content.ReadFromJsonAsync<JsonElement>();
    Assert.Equal(10000m, body.GetProperty("usdAvailable").GetDecimal());
  }

  [Fact]
  public async Task PostOrder_BuyMoreThanBalance_ReturnsBadRequest()
  {
    var factory = new WebApplicationFactory<Program>();
    var client = factory.CreateClient();

    var response = await client.PostAsJsonAsync("/orders", new { traderId = "anna", side = "Buy", type = "Limit", price = 200.00m, quantity = 100m });

    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
  }

  [Fact]
  public async Task PostOrder_LimitSell_ReservesGold()
  {
    var factory = new WebApplicationFactory<Program>();
    var client = factory.CreateClient();

    await client.PostAsJsonAsync("/orders", new { traderId = "anna", side = "Sell", type = "Limit", price = 100.50m, quantity = 5m });

    var account = await GetAccountAsync(client, "anna");
    Assert.Equal(5m, account.GetProperty("goldAvailable").GetDecimal());
    Assert.Equal(5m, account.GetProperty("goldReserved").GetDecimal());
  }

  [Fact]
  public async Task PostOrder_PriceOffTick_KeepsBalanceUntouched()
  {
    var factory = new WebApplicationFactory<Program>();
    var client = factory.CreateClient();

    var response = await client.PostAsJsonAsync("/orders", new { traderId = "anna", side = "Buy", type = "Limit", price = 100.005m, quantity = 5m });

    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    var account = await GetAccountAsync(client, "anna");
    Assert.Equal(0m, account.GetProperty("usdReserved").GetDecimal());
    Assert.Equal(10000m, account.GetProperty("usdAvailable").GetDecimal());
  }

  [Fact]
  public async Task PostOrder_CrossingOrders_MovesUsdAndGold()
  {
    var factory = new WebApplicationFactory<Program>();
    var client = factory.CreateClient();

    await client.PostAsJsonAsync("/orders", new { traderId = "bob", side = "Sell", type = "Limit", price = 100.50m, quantity = 3m });
    await client.PostAsJsonAsync("/orders", new { traderId = "anna", side = "Buy", type = "Limit", price = 100.50m, quantity = 3m });

    var anna = await GetAccountAsync(client, "anna");
    Assert.Equal(9698.50m, anna.GetProperty("usdAvailable").GetDecimal());
    Assert.Equal(0m, anna.GetProperty("usdReserved").GetDecimal());
    Assert.Equal(13m, anna.GetProperty("goldAvailable").GetDecimal());
    var bob = await GetAccountAsync(client, "bob");
    Assert.Equal(10301.50m, bob.GetProperty("usdAvailable").GetDecimal());
    Assert.Equal(7m, bob.GetProperty("goldAvailable").GetDecimal());
    Assert.Equal(0m, bob.GetProperty("goldReserved").GetDecimal());
  }

  [Fact]
  public async Task PostOrder_BuyAboveBestAsk_ReturnsPriceDifference()
  {
    var factory = new WebApplicationFactory<Program>();
    var client = factory.CreateClient();

    await client.PostAsJsonAsync("/orders", new { traderId = "bob", side = "Sell", type = "Limit", price = 100.00m, quantity = 3m });
    await client.PostAsJsonAsync("/orders", new { traderId = "anna", side = "Buy", type = "Limit", price = 101.00m, quantity = 3m });

    var anna = await GetAccountAsync(client, "anna");
    Assert.Equal(9700m, anna.GetProperty("usdAvailable").GetDecimal());
    Assert.Equal(0m, anna.GetProperty("usdReserved").GetDecimal());
  }

  [Fact]
  public async Task PostOrder_MarketSellWithNoBuyers_ReturnsGold()
  {
    var factory = new WebApplicationFactory<Program>();
    var client = factory.CreateClient();

    var response = await client.PostAsJsonAsync("/orders", new { traderId = "anna", side = "Sell", type = "Market", quantity = 2m });

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var anna = await GetAccountAsync(client, "anna");
    Assert.Equal(10m, anna.GetProperty("goldAvailable").GetDecimal());
    Assert.Equal(0m, anna.GetProperty("goldReserved").GetDecimal());
  }

  [Fact]
  public async Task DeleteOrder_ReleasesReserve()
  {
    var factory = new WebApplicationFactory<Program>();
    var client = factory.CreateClient();

    var response = await client.PostAsJsonAsync("/orders", new { traderId = "anna", side = "Buy", type = "Limit", price = 99.00m, quantity = 2m });
    var body = await response.Content.ReadFromJsonAsync<JsonElement>();
    await client.DeleteAsync($"/orders/{body.GetProperty("orderId").GetInt64()}");

    var anna = await GetAccountAsync(client, "anna");
    Assert.Equal(10000m, anna.GetProperty("usdAvailable").GetDecimal());
    Assert.Equal(0m, anna.GetProperty("usdReserved").GetDecimal());
  }

  [Fact]
  public async Task DeleteOrder_PartlyFilled_ReleasesOnlyRemainder()
  {
    var factory = new WebApplicationFactory<Program>();
    var client = factory.CreateClient();

    var response = await client.PostAsJsonAsync("/orders", new { traderId = "anna", side = "Buy", type = "Limit", price = 100.00m, quantity = 5m });
    var body = await response.Content.ReadFromJsonAsync<JsonElement>();
    await client.PostAsJsonAsync("/orders", new { traderId = "bob", side = "Sell", type = "Limit", price = 100.00m, quantity = 2m });
    await client.DeleteAsync($"/orders/{body.GetProperty("orderId").GetInt64()}");

    var anna = await GetAccountAsync(client, "anna");
    Assert.Equal(0m, anna.GetProperty("usdReserved").GetDecimal());
    Assert.Equal(9800m, anna.GetProperty("usdAvailable").GetDecimal());
  }

  private static async Task<JsonElement> GetAccountAsync(HttpClient client, string traderId)
  {
    return await client.GetFromJsonAsync<JsonElement>($"/accounts/{traderId}");
  }
}
