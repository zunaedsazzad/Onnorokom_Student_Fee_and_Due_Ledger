using FeeLedger.Application.Common.Abstractions;
using FeeLedger.Application.Common.Errors;
using FeeLedger.Infrastructure.Caching;
using FeeLedger.Infrastructure.Persistence;
using FeeLedger.Infrastructure.Persistence.Auditing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;

namespace FeeLedger.Infrastructure;

public static class DependencyInjection
{
    /// <summary>
    /// Registers PostgreSQL, Redis and health checks. Connection strings come from configuration
    /// (env vars <c>ConnectionStrings__Postgres</c> and <c>ConnectionStrings__Redis</c>, FR-CF-02).
    /// </summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var postgres = configuration.GetConnectionString("Postgres")
            ?? throw new InvalidOperationException("Missing connection string 'Postgres' (env: ConnectionStrings__Postgres).");
        var redis = configuration.GetConnectionString("Redis")
            ?? throw new InvalidOperationException("Missing connection string 'Redis' (env: ConnectionStrings__Redis).");

        services.AddOptions<DatabaseOptions>().Bind(configuration.GetSection(DatabaseOptions.SectionName));

        // Audit log (EX-10): stateless apart from the clock, so one instance serves every pooled context.
        services.AddSingleton<AuditInterceptor>();
        services.AddDbContextPool<FeeLedgerDbContext>((sp, options) => options
            // No EnableRetryOnFailure: money writes run in explicit transactions with row locks,
            // and blind retries there would need an execution strategy around every unit of work.
            .UseNpgsql(postgres, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history"))
            .UseSnakeCaseNamingConvention()
            .AddInterceptors(sp.GetRequiredService<AuditInterceptor>()));
        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<FeeLedgerDbContext>());
        services.AddScoped<ITransactionRunner, EfTransactionRunner>();
        services.AddScoped<IRegistrationSerialAllocator, RegistrationSerialAllocator>();
        services.AddScoped<ILedgerLocks, LedgerLocks>();
        services.AddSingleton<IExceptionTranslator, PostgresExceptionTranslator>();

        // AbortOnConnectFail=false: the API starts and serves requests even when Redis is down.
        var redisOptions = ConfigurationOptions.Parse(redis);
        redisOptions.AbortOnConnectFail = false;
        services.AddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(redisOptions));
        services.AddSingleton<ICacheService, RedisCacheService>();

        services.AddHealthChecks()
            .AddNpgSql(postgres, name: "postgres", tags: ["ready"])
            // Redis down = Degraded, not Unhealthy: the app stays correct without it (NFR-05).
            .AddRedis(sp => sp.GetRequiredService<IConnectionMultiplexer>(), name: "redis",
                failureStatus: Microsoft.Extensions.Diagnostics.HealthChecks.HealthStatus.Degraded, tags: ["ready"]);

        return services;
    }
}
