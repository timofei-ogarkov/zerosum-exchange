using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using static ZeroSum.Api.Tests.TestClients;

namespace ZeroSum.Api.Tests;

[Collection("Database")]
public class AuthEndpointTests
{
  private readonly PostgresFixture _db;

  public AuthEndpointTests(PostgresFixture db)
  {
    _db = db;
  }

  [Fact]
  public async Task Register_NewUser_ReturnsCreated()
  {
    using var factory = new ExchangeFactory(_db.NewDatabase());
    var client = factory.CreateClient();

    var response = await client.PostAsJsonAsync("/auth/register", new { userName = "anna", email = "anna@example.com", password = "secret123" });

    Assert.Equal(HttpStatusCode.Created, response.StatusCode);
  }

  [Fact]
  public async Task Register_TakenUserName_ReturnsConflict()
  {
    using var factory = new ExchangeFactory(_db.NewDatabase());
    var client = factory.CreateClient();

    await client.PostAsJsonAsync("/auth/register", new { userName = "anna", email = "anna@example.com", password = "secret123" });
    var response = await client.PostAsJsonAsync("/auth/register", new { userName = "Anna", email = "other@example.com", password = "secret123" });

    Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
  }

  [Fact]
  public async Task Register_ShortPassword_ReturnsBadRequest()
  {
    using var factory = new ExchangeFactory(_db.NewDatabase());
    var client = factory.CreateClient();

    var response = await client.PostAsJsonAsync("/auth/register", new { userName = "anna", email = "anna@example.com", password = "short" });

    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
  }

  [Fact]
  public async Task Login_RightPassword_ReturnsOk()
  {
    using var factory = new ExchangeFactory(_db.NewDatabase());
    var client = factory.CreateClient();
    await client.PostAsJsonAsync("/auth/register", new { userName = "anna", email = "anna@example.com", password = "secret123" });
    await client.PostAsync("/auth/logout", null);

    var response = await client.PostAsJsonAsync("/auth/login", new { userName = "anna", password = "secret123" });

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    Assert.Contains(response.Headers.GetValues("Set-Cookie"), cookie => cookie.StartsWith("zerosum.auth="));
  }

  [Fact]
  public async Task Login_WrongPassword_ReturnsUnauthorized()
  {
    using var factory = new ExchangeFactory(_db.NewDatabase());
    var client = factory.CreateClient();
    await client.PostAsJsonAsync("/auth/register", new { userName = "anna", email = "anna@example.com", password = "secret123" });
    await client.PostAsync("/auth/logout", null);

    var wrongPassword = await client.PostAsJsonAsync("/auth/login", new { userName = "anna", password = "secret124" });
    var unknownUser = await client.PostAsJsonAsync("/auth/login", new { userName = "nobody", password = "secret123" });

    Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
    Assert.Equal(HttpStatusCode.Unauthorized, unknownUser.StatusCode);
  }

  [Fact]
  public async Task Login_ByEmail_ReturnsOk()
  {
    using var factory = new ExchangeFactory(_db.NewDatabase());
    var client = factory.CreateClient();
    await client.PostAsJsonAsync("/auth/register", new { userName = "anna", email = "anna@example.com", password = "secret123" });

    var response = await client.PostAsJsonAsync("/auth/login", new { userName = "Anna@Example.com", password = "secret123" });

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
  }

  [Fact]
  public async Task ChangePassword_OldPasswordStopsWorking()
  {
    using var factory = new ExchangeFactory(_db.NewDatabase());
    var client = await CreateLoggedInClientAsync(factory, "anna");

    var wrongOld = await client.PostAsJsonAsync("/me/password", new { oldPassword = "nope12345", newPassword = "newsecret1" });
    var change = await client.PostAsJsonAsync("/me/password", new { oldPassword = "secret123", newPassword = "newsecret1" });
    var oldLogin = await client.PostAsJsonAsync("/auth/login", new { userName = "anna", password = "secret123" });
    var newLogin = await client.PostAsJsonAsync("/auth/login", new { userName = "anna", password = "newsecret1" });

    Assert.Equal(HttpStatusCode.Unauthorized, wrongOld.StatusCode);
    Assert.Equal(HttpStatusCode.OK, change.StatusCode);
    Assert.Equal(HttpStatusCode.Unauthorized, oldLogin.StatusCode);
    Assert.Equal(HttpStatusCode.OK, newLogin.StatusCode);
  }

  [Fact]
  public async Task DeleteMe_CannotLogInAgain()
  {
    using var factory = new ExchangeFactory(_db.NewDatabase());
    var client = await CreateLoggedInClientAsync(factory, "anna");
    await PlaceOrderAsync(client, new { side = "Sell", type = "Limit", price = 101.00m, quantity = 2m });

    var delete = await client.DeleteAsync("/me");
    var login = await client.PostAsJsonAsync("/auth/login", new { userName = "anna", password = "secret123" });
    var me = await client.GetAsync("/me");
    var book = await client.GetFromJsonAsync<JsonElement>("/book");

    Assert.Equal(HttpStatusCode.OK, delete.StatusCode);
    Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
    Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
    Assert.Empty(book.GetProperty("asks").EnumerateArray());
  }

  [Fact]
  public async Task Register_ThenRestart_CanStillLogIn()
  {
    var connectionString = _db.NewDatabase();
    using (var first = new ExchangeFactory(connectionString))
    {
      await CreateLoggedInClientAsync(first, "anna");
    }

    using var second = new ExchangeFactory(connectionString);
    var client = second.CreateClient();
    var response = await client.PostAsJsonAsync("/auth/login", new { userName = "anna", password = "secret123" });

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
  }

  [Fact]
  public async Task Register_BankName_ReturnsConflict()
  {
    using var factory = new ExchangeFactory(_db.NewDatabase());
    var client = factory.CreateClient();

    var response = await client.PostAsJsonAsync("/auth/register", new { userName = "Bank", email = "bank@example.com", password = "secret123" });

    Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
  }

  [Fact]
  public async Task DeleteMe_OtherSessionStopsWorking()
  {
    using var factory = new ExchangeFactory(_db.NewDatabase());
    var laptop = await CreateLoggedInClientAsync(factory, "anna");
    var phone = await LogInClientAsync(factory, "anna");

    await laptop.DeleteAsync("/me");
    var me = await phone.GetAsync("/me");
    var order = await phone.PostAsJsonAsync("/orders", new { side = "Sell", type = "Limit", price = 101.00m, quantity = 1m });

    Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
    Assert.Equal(HttpStatusCode.Unauthorized, order.StatusCode);
  }
}
