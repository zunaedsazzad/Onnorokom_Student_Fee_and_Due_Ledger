using FeeLedger.IntegrationTests.Fixtures;
using Npgsql;

namespace FeeLedger.IntegrationTests.Infrastructure;

public class DatabaseTests(ApiFactory factory) : ApiTestBase(factory)
{
    [Fact]
    public async Task Startup_migrations_install_pg_trgm()
    {
        await using var connection = new NpgsqlConnection(Factory.PostgresConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT count(*) FROM pg_extension WHERE extname = 'pg_trgm'", connection);

        Assert.Equal(1L, await command.ExecuteScalarAsync());
    }
}
