using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ZeroSum.Api.Tests;

public static class TestClients
{
  public static async Task<HttpClient> CreateLoggedInClientAsync(WebApplicationFactory<Program> factory, string userName)
  {
    var client = factory.CreateClient();
    var response = await client.PostAsJsonAsync("/auth/register", new { userName, email = $"{userName}@example.com", password = "secret123" });
    response.EnsureSuccessStatusCode();
    return client;
  }

  public static async Task<JsonElement> GetMeAsync(HttpClient client)
  {
    return await client.GetFromJsonAsync<JsonElement>("/me");
  }

  public static async Task<long> PlaceOrderAsync(HttpClient client, object order)
  {
    var response = await client.PostAsJsonAsync("/orders", order);
    response.EnsureSuccessStatusCode();
    var body = await response.Content.ReadFromJsonAsync<JsonElement>();
    return body.GetProperty("orderId").GetInt64();
  }

  public static async Task<HttpClient> LogInClientAsync(WebApplicationFactory<Program> factory, string userName)
  {
    var client = factory.CreateClient();
    var response = await client.PostAsJsonAsync("/auth/login", new { userName, password = "secret123" });
    response.EnsureSuccessStatusCode();
    return client;
  }

  public static async Task<(HttpClient Client, string Cookie)> RegisterWithCookieAsync(WebApplicationFactory<Program> factory, string userName)
  {
    var client = factory.CreateClient();
    var response = await client.PostAsJsonAsync("/auth/register", new { userName, email = $"{userName}@example.com", password = "secret123" });
    response.EnsureSuccessStatusCode();
    var setCookie = response.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("zerosum.auth="));
    return (client, setCookie.Split(';')[0]);
  }
}
