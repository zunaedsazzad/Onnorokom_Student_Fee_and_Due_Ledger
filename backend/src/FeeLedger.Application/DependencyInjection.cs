using FeeLedger.Application.Common;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FeeLedger.Application;

public static class DependencyInjection
{
    /// <summary>Registers use-case handlers (by <see cref="IHandler"/> scan) and request validators.</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var assembly = typeof(DependencyInjection).Assembly;

        services.AddValidatorsFromAssembly(assembly, includeInternalTypes: true);

        var handlers = assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(IHandler).IsAssignableFrom(t));
        foreach (var handler in handlers)
        {
            services.TryAddScoped(handler);
        }

        services.TryAddSingleton(TimeProvider.System);
        return services;
    }
}
