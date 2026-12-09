using FeeLedger.Api.Endpoints;
using FeeLedger.IntegrationTests.Support;
using FluentValidation;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using Respawn;
using StackExchange.Redis;
using Testcontainers.PostgreSql;
using Testcontainers.Redis;

namespace FeeLedger.IntegrationTests.Fixtures;

/// <summary>
/// Boots the real API against throwaway PostgreSQL and Redis containers (NFR-07). One instance is
/// shared by every test in <see cref="ApiTestGroup"/>; <see cref="ResetAsync"/> gives each test an
/// empty database, an empty Redis and a clock set to <see cref="DefaultNow"/>.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    /// <summary>10 Dec 2026, 12:00 in Dhaka.</summary>
    public static readonly DateTimeOffset DefaultNow = new(2026, 12, 10, 6, 0, 0, TimeSpan.Zero);

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly RedisContainer _redis = new RedisBuilder("redis:7-alpine").Build();
    private Respawner? _respawner;

    /// <summary>The API's <see cref="TimeProvider"/>; move it with <c>Set</c>/<c>Advance</c>.</summary>
    public TestClock Clock { get; } = new(DefaultNow);

    public string PostgresConnectionString => _postgres.GetConnectionString();

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _redis.StartAsync());
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Postgres", _postgres.GetConnectionString());
        builder.UseSetting("ConnectionStrings:Redis", $"{_redis.GetConnectionString()},allowAdmin=true");
        builder.UseSetting("Database:SeedDemoData", "false");

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);

            // Probe endpoints exercise the cross-cutting pipeline without depending on a feature.
            services.AddSingleton<IEndpointModule, ProbeEndpoints>();
            services.AddScoped<IValidator<ProbeRequest>, ProbeRequestValidator>();
        });
    }

    /// <summary>Empty database (schema kept), empty Redis, clock back to <see cref="DefaultNow"/>.</summary>
    public async Task ResetAsync()
    {
        _ = Services; // Starts the host on first use, which applies migrations.

        await using (var connection = new NpgsqlConnection(PostgresConnectionString))
        {
            await connection.OpenAsync();
            // Respawn refuses an empty schema, so wait until migrations have created a table.
            if (_respawner is null && await CountUserTablesAsync(connection) > 0)
            {
                _respawner = await Respawner.CreateAsync(connection, new RespawnerOptions
                {
                    DbAdapter = DbAdapter.Postgres,
                    SchemasToInclude = ["public"],
                    TablesToIgnore = ["__ef_migrations_history"],
                });
            }

            if (_respawner is not null)
            {
                await _respawner.ResetAsync(connection);
            }
        }

        var redis = Services.GetRequiredService<IConnectionMultiplexer>();
        foreach (var endpoint in redis.GetEndPoints())
        {
            await redis.GetServer(endpoint).FlushAllDatabasesAsync();
        }

        Clock.Set(DefaultNow);
    }

    private static async Task<long> CountUserTablesAsync(NpgsqlConnection connection)
    {
        await using var command = new NpgsqlCommand(
            """
            SELECT count(*) FROM information_schema.tables
            WHERE table_schema = 'public' AND table_type = 'BASE TABLE'
              AND table_name NOT IN ('__ef_migrations_history', 'probe_unique')
            """, connection);
        return (long)(await command.ExecuteScalarAsync())!;
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await Task.WhenAll(_postgres.DisposeAsync().AsTask(), _redis.DisposeAsync().AsTask());
    }
}

[CollectionDefinition(Name)]
public sealed class ApiTestGroup : ICollectionFixture<ApiFactory>
{
    public const string Name = "api";
}
