using System.Text.Json;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using static ZeroSum.Api.Tests.TestClients;

namespace ZeroSum.Api.Tests;

[Collection("Database")]
public class LiveTests
{
  private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);
  private readonly PostgresFixture _db;

  public LiveTests(PostgresFixture db)
  {
    _db = db;
  }

  [Fact]
  public async Task PostOrder_SendsBookUpdatedToListeners()
  {
    using var factory = new ExchangeFactory(_db.NewDatabase());
    var anna = await CreateLoggedInClientAsync(factory, "anna");
    await using var listener = Connect(factory);
    var received = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
    listener.On<JsonElement>("BookUpdated", book => received.TrySetResult(book));
    await listener.StartAsync();

    await PlaceOrderAsync(anna, new { side = "Sell", type = "Limit", price = 100.50m, quantity = 5m });

    var update = await received.Task.WaitAsync(Timeout);
    var ask = Assert.Single(update.GetProperty("asks").EnumerateArray());
    Assert.Equal(100.50m, ask.GetProperty("price").GetDecimal());
    Assert.Equal(5m, ask.GetProperty("quantity").GetDecimal());
  }

  [Fact]
  public async Task CrossingOrders_SendTradeExecuted()
  {
    using var factory = new ExchangeFactory(_db.NewDatabase());
    var anna = await CreateLoggedInClientAsync(factory, "anna");
    var bob = await CreateLoggedInClientAsync(factory, "bob");
    await using var listener = Connect(factory);
    var trades = new List<JsonElement>();
    var received = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    listener.On<JsonElement>("TradeExecuted", trade =>
    {
      lock (trades)
      {
        trades.Add(trade);
      }
      received.TrySetResult();
    });
    await listener.StartAsync();

    await PlaceOrderAsync(bob, new { side = "Sell", type = "Limit", price = 100.50m, quantity = 3m });
    await PlaceOrderAsync(anna, new { side = "Buy", type = "Limit", price = 101.00m, quantity = 3m });

    await received.Task.WaitAsync(Timeout);
    await Task.Delay(200);
    var trade = Assert.Single(trades);
    Assert.Equal(100.50m, trade.GetProperty("price").GetDecimal());
    Assert.Equal(3m, trade.GetProperty("quantity").GetDecimal());
    Assert.Equal("Buy", trade.GetProperty("side").GetString());
  }

  private static HubConnection Connect(WebApplicationFactory<Program> factory, string? cookie = null)
  {
    return new HubConnectionBuilder()
      .WithUrl(new Uri(factory.Server.BaseAddress, "hubs/market"), options =>
      {
        options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
        options.Transports = HttpTransportType.LongPolling;
        if (cookie is not null)
        {
          options.Headers["Cookie"] = cookie;
        }
      })
      .Build();
  }
}
