namespace FeeLedger.Api.Endpoints;

/// <summary>
/// A feature's HTTP surface (one per module: branches, programs, students, payments, collections...).
/// Modules in this assembly are registered automatically, so adding a feature never touches
/// <c>Program.cs</c>; tests can register extra probe modules through DI.
/// </summary>
internal interface IEndpointModule
{
    void MapEndpoints(IEndpointRouteBuilder app);
}

internal static class EndpointModuleExtensions
{
    public static IServiceCollection AddEndpointModules(this IServiceCollection services)
    {
        var modules = typeof(IEndpointModule).Assembly.GetTypes()
            .Where(t => t is { IsAbstract: false, IsInterface: false } && typeof(IEndpointModule).IsAssignableFrom(t));

        foreach (var module in modules)
        {
            services.AddSingleton(typeof(IEndpointModule), module);
        }

        return services;
    }

    public static IEndpointRouteBuilder MapEndpointModules(this IEndpointRouteBuilder app)
    {
        foreach (var module in app.ServiceProvider.GetServices<IEndpointModule>())
        {
            module.MapEndpoints(app);
        }

        return app;
    }
}
