using RelayFox.Api.Modules.Environments.Contracts;
using RelayFox.Api.Modules.Environments.Features;
using RelayFox.Api.Modules.Environments.Security;

namespace RelayFox.Api.Modules.Environments;

public static class EnvironmentsModule
{
    public static IServiceCollection AddEnvironmentsModule(this IServiceCollection services)
    {
        services.AddSingleton<SecretProtector>();
        services.AddScoped<GlobalsHandler>();
        services.AddScoped<EnvironmentsHandler>();
        services.AddScoped<IVariableScopeProvider, VariableScopeProvider>();
        services.AddScoped<ICollectionVariables, CollectionVariables>();
        return services;
    }

    public static IEndpointRouteBuilder MapEnvironmentsModule(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGlobals();
        endpoints.MapEnvironments();
        return endpoints;
    }
}
