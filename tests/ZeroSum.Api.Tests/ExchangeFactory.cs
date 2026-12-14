using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ZeroSum.Api.Tests;

public class ExchangeFactory : WebApplicationFactory<Program>
{
  public string ConnectionString { get; }

  public ExchangeFactory(string connectionString)
  {
    ConnectionString = connectionString;
  }

  protected override void ConfigureWebHost(IWebHostBuilder builder)
  {
    builder.UseSetting("ConnectionStrings:Exchange", ConnectionString);
  }
}
