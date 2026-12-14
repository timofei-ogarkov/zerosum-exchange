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

  [Fact]
  public async Task BalanceChanged_GoesOnlyToOwner()
  {
    using var factory = new ExchangeFactory(_db.NewDatabase());
    var (anna, annaCookie) = await RegisterWithCookieAsync(factory, "anna");
    var (_, bobCookie) = await RegisterWithCookieAsync(factory, "bob");
    await using var annaHub = Connect(factory, annaCookie);
    await using var bobHub = Connect(factory, bobCookie);
    var annaBalance = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
    var annaOrder = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
    var bobGotSomething = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    annaHub.On<JsonElement>("BalanceChanged", balance => annaBalance.TrySetResult(balance));
    annaHub.On<JsonElement>("OrderChanged", order => annaOrder.TrySetResult(order));
    bobHub.On<JsonElement>("BalanceChanged", _ => bobGotSomething.TrySetResult());
    bobHub.On<JsonElement>("OrderChanged", _ => bobGotSomething.TrySetResult());
    await annaHub.StartAsync();
    await bobHub.StartAsync();

    long orderId = await PlaceOrderAsync(anna, new { side = "Buy", type = "Limit", price = 100.50m, quantity = 3m });

    var balance = await annaBalance.Task.WaitAsync(Timeout);
    Assert.Equal(301.50m, balance.GetProperty("usdReserved").GetDecimal());
    var order = await annaOrder.Task.WaitAsync(Timeout);
    Assert.Equal(orderId, order.GetProperty("orderId").GetInt64());
    Assert.Equal("Open", order.GetProperty("status").GetString());
    var bobResult = await Task.WhenAny(bobGotSomething.Task, Task.Delay(TimeSpan.FromSeconds(1)));
    Assert.NotSame(bobGotSomething.Task, bobResult);
  }

  [Fact]
  public async Task Trade_SendsBalanceChangedToBothSides()
  {
    using var factory = new ExchangeFactory(_db.NewDatabase());
    var (anna, _) = await RegisterWithCookieAsync(factory, "anna");
    var (bob, bobCookie) = await RegisterWithCookieAsync(factory, "bob");
    await PlaceOrderAsync(bob, new { side = "Sell", type = "Limit", price = 100.00m, quantity = 2m });
    await using var bobHub = Connect(factory, bobCookie);
    var bobBalance = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
    var bobOrder = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
    bobHub.On<JsonElement>("BalanceChanged", balance => bobBalance.TrySetResult(balance));
    bobHub.On<JsonElement>("OrderChanged", order => bobOrder.TrySetResult(order));
    await bobHub.StartAsync();

    await PlaceOrderAsync(anna, new { side = "Buy", type = "Limit", price = 100.00m, quantity = 2m });

    var balance = await bobBalance.Task.WaitAsync(Timeout);
    Assert.Equal(10200m, balance.GetProperty("usdAvailable").GetDecimal());
    Assert.Equal(0m, balance.GetProperty("goldReserved").GetDecimal());
    var order = await bobOrder.Task.WaitAsync(Timeout);
    Assert.Equal("Filled", order.GetProperty("status").GetString());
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
