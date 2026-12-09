using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace FeeLedger.Application;

public static class DependencyInjection
{
    /// <summary>Registers use-case services and request validators.</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly, includeInternalTypes: true);
        services.AddSingleton(TimeProvider.System);
        return services;
    }
}
