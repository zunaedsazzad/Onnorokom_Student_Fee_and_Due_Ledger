using System.Reflection;

namespace FeeLedger.Api.Endpoints;

/// <summary>
/// A feature's HTTP surface (one per module: branches, programs, students, payments, collections...).
/// Modules are discovered by reflection so adding a feature never touches <c>Program.cs</c>.
/// </summary>
internal interface IEndpointModule
{
    void MapEndpoints(IEndpointRouteBuilder app);
}

internal static class EndpointModuleExtensions
{
    public static IEndpointRouteBuilder MapEndpointModules(this IEndpointRouteBuilder app)
    {
        var modules = Assembly.GetExecutingAssembly().GetTypes()
            .Where(t => t is { IsAbstract: false, IsInterface: false } && typeof(IEndpointModule).IsAssignableFrom(t))
            .Select(t => (IEndpointModule)Activator.CreateInstance(t)!);

        foreach (var module in modules)
        {
            module.MapEndpoints(app);
        }

        return app;
    }
}
