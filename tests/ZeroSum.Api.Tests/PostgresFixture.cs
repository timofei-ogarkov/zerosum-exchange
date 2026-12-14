using Npgsql;
using Testcontainers.PostgreSql;

namespace ZeroSum.Api.Tests;

public class PostgresFixture : IAsyncLifetime
{
  private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17")
    .WithCommand("-c", "max_connections=500")
    .Build();

  public async Task InitializeAsync()
  {
    await _container.StartAsync();
  }

  public async Task DisposeAsync()
  {
    await _container.DisposeAsync();
  }

  public string NewDatabase()
  {
    var connection = new NpgsqlConnectionStringBuilder(_container.GetConnectionString())
    {
      Database = $"test_{Guid.NewGuid():N}"
    };
    return connection.ConnectionString;
  }
}

[CollectionDefinition("Database")]
public class DatabaseCollection : ICollectionFixture<PostgresFixture>
{
}
