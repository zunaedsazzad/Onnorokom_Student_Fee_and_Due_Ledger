using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace FeeLedger.Infrastructure.Persistence;

/// <summary>Used only by <c>dotnet ef</c> tooling to create migrations without booting the API.</summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<FeeLedgerDbContext>
{
    public FeeLedgerDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Postgres")
            ?? "Host=localhost;Port=5432;Database=feeledger;Username=feeledger;Password=feeledger;Gss Encryption Mode=Disable";

        var options = new DbContextOptionsBuilder<FeeLedgerDbContext>()
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history"))
            .UseSnakeCaseNamingConvention()
            .Options;

        return new FeeLedgerDbContext(options);
    }
}
