using FeeLedger.Domain.Audit;
using FeeLedger.Application.Common.Abstractions;
using FeeLedger.Domain.Branches;
using FeeLedger.Domain.Ledger;
using FeeLedger.Domain.Programs;
using FeeLedger.Domain.Students;
using Microsoft.EntityFrameworkCore;

namespace FeeLedger.Infrastructure.Persistence;

/// <summary>
/// PostgreSQL is the single source of truth for money, receipts and ledgers. Entity mappings live
/// in <c>Persistence/Configurations</c> as <see cref="IEntityTypeConfiguration{TEntity}"/> classes.
/// </summary>
public sealed class FeeLedgerDbContext(DbContextOptions<FeeLedgerDbContext> options) : DbContext(options), IAppDbContext
{
    public DbSet<Branch> Branches => Set<Branch>();

    public DbSet<AcademicProgram> Programs => Set<AcademicProgram>();

    public DbSet<Course> Courses => Set<Course>();

    public DbSet<CourseFeeChange> CourseFeeChanges => Set<CourseFeeChange>();

    public DbSet<Student> Students => Set<Student>();

    public DbSet<Payment> Payments => Set<Payment>();

    public DbSet<Reversal> Reversals => Set<Reversal>();

    public DbSet<Cashier> Cashiers => Set<Cashier>();

    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        // Trigram indexes back case-insensitive partial search on student name and mobile (NFR-06).
        modelBuilder.HasPostgresExtension("pg_trgm");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(FeeLedgerDbContext).Assembly);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        ArgumentNullException.ThrowIfNull(configurationBuilder);
        // Money is whole taka in bigint (BR-01); every instant is stored in UTC as timestamptz (BR-09).
        configurationBuilder.Properties<DateTimeOffset>().HaveColumnType("timestamp with time zone");
    }
}
