using FeeLedger.Application.Features.Demo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FeeLedger.Infrastructure.Persistence;

/// <summary>
/// Applies migrations on startup, then the demo seed when enabled. EF Core takes a database-level
/// migration lock, so several API instances starting together is safe (NFR-03).
/// </summary>
public static class DatabaseInitializer
{
    public static async Task InitializeDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var options = scope.ServiceProvider.GetRequiredService<IOptions<DatabaseOptions>>().Value;
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(DatabaseInitializer));

        if (!options.MigrateOnStartup)
        {
            logger.LogInformation("Database migration on startup is disabled");
            return;
        }

        var db = scope.ServiceProvider.GetRequiredService<FeeLedgerDbContext>();
        var pending = (await db.Database.GetPendingMigrationsAsync(cancellationToken).ConfigureAwait(false)).ToList();
        logger.LogInformation("Applying {Count} pending migration(s)", pending.Count);
        await db.Database.MigrateAsync(cancellationToken).ConfigureAwait(false);

        if (options.SeedDemoData)
        {
            await SeedAsync(scope.ServiceProvider, logger, cancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task SeedAsync(IServiceProvider services, ILogger logger, CancellationToken cancellationToken)
    {
        try
        {
            await services.GetRequiredService<DemoSeeder>().SeedIfEmptyAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Demo data is a convenience: a second instance seeding at the same moment hits the unique
            // branch name and stops here, and the API still starts.
            logger.LogWarning(ex, "Demo seed did not complete");
        }
    }
}
