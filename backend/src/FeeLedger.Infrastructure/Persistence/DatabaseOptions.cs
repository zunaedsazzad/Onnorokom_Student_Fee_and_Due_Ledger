namespace FeeLedger.Infrastructure.Persistence;

public sealed class DatabaseOptions
{
    public const string SectionName = "Database";

    /// <summary>Apply pending EF Core migrations at startup (FR-CF-04).</summary>
    public bool MigrateOnStartup { get; init; } = true;

    /// <summary>Insert demo branches, programs and students when the database is empty (FR-CF-05).</summary>
    public bool SeedDemoData { get; init; }
}
