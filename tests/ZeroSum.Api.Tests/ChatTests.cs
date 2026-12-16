using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using static ZeroSum.Api.Tests.TestClients;

namespace ZeroSum.Api.Tests;

[Collection("Database")]
public class ChatTests
{
  private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);
  private readonly PostgresFixture _db;

  public ChatTests(PostgresFixture db)
  {
    _db = db;
  }

  [Fact]
  public async Task SendGlobal_ReachesEveryoneAndIsKeptInHistory()
  {
    using var factory = new ExchangeFactory(_db.NewDatabase());
    var (_, annaCookie) = await RegisterWithCookieAsync(factory, "anna");
    await using var annaHub = Connect(factory, annaCookie);
    await using var guest = Connect(factory);
    var received = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
    guest.On<JsonElement>("ChatMessage", message => received.TrySetResult(message));
    await annaHub.StartAsync();
    await guest.StartAsync();

    await annaHub.InvokeAsync<JsonElement>("SendGlobal", "  hello everyone  ");

    var message = await received.Task.WaitAsync(Timeout);
    Assert.Equal("anna", message.GetProperty("from").GetString());
    Assert.Equal("hello everyone", message.GetProperty("text").GetString());
    var history = await factory.CreateClient().GetFromJsonAsync<JsonElement>("/chat/global");
    Assert.Equal("hello everyone", Assert.Single(history.EnumerateArray()).GetProperty("text").GetString());
  }

  [Fact]
  public async Task SendGlobal_WithoutLogin_IsRefused()
  {
    using var factory = new ExchangeFactory(_db.NewDatabase());
    await using var guest = Connect(factory);
    await guest.StartAsync();

    var error = await Assert.ThrowsAsync<HubException>(() => guest.InvokeAsync<JsonElement>("SendGlobal", "hi"));

    Assert.Contains("Log in", error.Message);
  }

  [Fact]
  public async Task SendGlobal_EmptyOrTooLong_IsRefused()
  {
    using var factory = new ExchangeFactory(_db.NewDatabase());
    var (_, annaCookie) = await RegisterWithCookieAsync(factory, "anna");
    await using var annaHub = Connect(factory, annaCookie);
    await annaHub.StartAsync();

    await Assert.ThrowsAsync<HubException>(() => annaHub.InvokeAsync<JsonElement>("SendGlobal", "   "));
    await Assert.ThrowsAsync<HubException>(() => annaHub.InvokeAsync<JsonElement>("SendGlobal", new string('a', 501)));
  }

  [Fact]
  public async Task SendDirect_GoesOnlyToSenderAndRecipient()
  {
    using var factory = new ExchangeFactory(_db.NewDatabase());
    var (_, annaCookie) = await RegisterWithCookieAsync(factory, "anna");
    var (bob, bobCookie) = await RegisterWithCookieAsync(factory, "bob");
    var (_, carlCookie) = await RegisterWithCookieAsync(factory, "carl");
    await using var annaHub = Connect(factory, annaCookie);
    await using var bobHub = Connect(factory, bobCookie);
    await using var carlHub = Connect(factory, carlCookie);
    var bobGot = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
    var carlGot = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    bobHub.On<JsonElement>("DirectMessage", message => bobGot.TrySetResult(message));
    carlHub.On<JsonElement>("DirectMessage", _ => carlGot.TrySetResult());
    await annaHub.StartAsync();
    await bobHub.StartAsync();
    await carlHub.StartAsync();

    await annaHub.InvokeAsync<JsonElement>("SendDirect", "BOB", "two more at 101?");

    var message = await bobGot.Task.WaitAsync(Timeout);
    Assert.Equal("anna", message.GetProperty("from").GetString());
    Assert.Equal("bob", message.GetProperty("to").GetString());
    var carlResult = await Task.WhenAny(carlGot.Task, Task.Delay(TimeSpan.FromSeconds(1)));
    Assert.NotSame(carlGot.Task, carlResult);
    var bobHistory = await bob.GetFromJsonAsync<JsonElement>("/chat/direct");
    Assert.Equal("two more at 101?", Assert.Single(bobHistory.EnumerateArray()).GetProperty("text").GetString());
  }

  [Fact]
  public async Task SendDirect_ToUnknownPlayer_IsRefused()
  {
    using var factory = new ExchangeFactory(_db.NewDatabase());
    var (_, annaCookie) = await RegisterWithCookieAsync(factory, "anna");
    await using var annaHub = Connect(factory, annaCookie);
    await annaHub.StartAsync();

    var error = await Assert.ThrowsAsync<HubException>(() => annaHub.InvokeAsync<JsonElement>("SendDirect", "nobody", "hi"));

    Assert.Contains("No such player", error.Message);
  }

  [Fact]
  public async Task Presence_CountsSignedInPlayersAndGuests()
  {
    using var factory = new ExchangeFactory(_db.NewDatabase());
    var (_, annaCookie) = await RegisterWithCookieAsync(factory, "anna");
    await using var annaHub = Connect(factory, annaCookie);
    await using var guest = Connect(factory);
    await annaHub.StartAsync();
    await guest.StartAsync();

    var presence = await factory.CreateClient().GetFromJsonAsync<JsonElement>("/presence");

    Assert.Equal(1, presence.GetProperty("players").GetInt32());
    Assert.Equal(1, presence.GetProperty("watching").GetInt32());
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
