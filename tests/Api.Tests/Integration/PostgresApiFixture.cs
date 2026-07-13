using Loanbook.Api.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Testcontainers.PostgreSql;

namespace Loanbook.Api.Tests.Integration;

/// <summary>
/// One throwaway Postgres container + one app factory per test run. Applying the real
/// migrations here doubles as a smoke test that they run on actual Postgres.
/// </summary>
public sealed class PostgresApiFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container =
        new PostgreSqlBuilder("postgres:16-alpine").Build();

    private LoanbookApiFactory _factory = null!;

    public HttpClient Client { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        _factory = new LoanbookApiFactory(_container.GetConnectionString());

        using var scope = _factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<LoanbookDbContext>().Database.MigrateAsync();

        Client = _factory.CreateClient();
    }

    /// <summary>Per-test isolation; the cascade FK clears facility_events with it.</summary>
    public async Task ResetAsync()
    {
        await using var connection = new NpgsqlConnection(_container.GetConnectionString());
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("TRUNCATE facilities CASCADE", connection);
        await command.ExecuteNonQueryAsync();
    }

    public async Task DisposeAsync()
    {
        Client.Dispose();
        await _factory.DisposeAsync();
        await _container.DisposeAsync();
    }
}

public sealed class LoanbookApiFactory(string connectionString) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.UseSetting("ConnectionStrings:Loanbook", connectionString);
}

[CollectionDefinition("api")]
public sealed class ApiCollection : ICollectionFixture<PostgresApiFixture>;
