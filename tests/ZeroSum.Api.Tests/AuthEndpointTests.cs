using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ZeroSum.Api.Tests;

public class AuthEndpointTests
{
  [Fact]
  public async Task Register_NewUser_ReturnsCreated()
  {
    var factory = new WebApplicationFactory<Program>();
    var client = factory.CreateClient();

    var response = await client.PostAsJsonAsync("/auth/register", new { userName = "anna", email = "anna@example.com", password = "secret123" });

    Assert.Equal(HttpStatusCode.Created, response.StatusCode);
  }

  [Fact]
  public async Task Register_TakenUserName_ReturnsConflict()
  {
    var factory = new WebApplicationFactory<Program>();
    var client = factory.CreateClient();

    await client.PostAsJsonAsync("/auth/register", new { userName = "anna", email = "anna@example.com", password = "secret123" });
    var response = await client.PostAsJsonAsync("/auth/register", new { userName = "Anna", email = "other@example.com", password = "secret123" });

    Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
  }

  [Fact]
  public async Task Register_ShortPassword_ReturnsBadRequest()
  {
    var factory = new WebApplicationFactory<Program>();
    var client = factory.CreateClient();

    var response = await client.PostAsJsonAsync("/auth/register", new { userName = "anna", email = "anna@example.com", password = "short" });

    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
  }
}
