using Microsoft.EntityFrameworkCore;

namespace FeeLedger.Infrastructure.Persistence;

/// <summary>
/// PostgreSQL is the single source of truth for money, receipts and ledgers. Entity mappings live
/// in <c>Persistence/Configurations</c> as <see cref="IEntityTypeConfiguration{TEntity}"/> classes.
/// </summary>
public sealed class FeeLedgerDbContext(DbContextOptions<FeeLedgerDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(FeeLedgerDbContext).Assembly);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        ArgumentNullException.ThrowIfNull(configurationBuilder);
        // Money is whole taka in bigint (BR-01); every instant is stored in UTC as timestamptz (BR-09).
        configurationBuilder.Properties<DateTimeOffset>().HaveColumnType("timestamp with time zone");
    }
}
