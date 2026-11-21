using RelayFox.Api.Modules.Collections.Features;
using RelayFox.Api.Modules.Collections.Persistence;

namespace RelayFox.Api.Modules.Collections;

public static class CollectionsModule
{
    public static IServiceCollection AddCollectionsModule(this IServiceCollection services)
    {
        services.AddScoped<CollectionTreeStore>();
        services.AddScoped<CollectionsHandler>();
        services.AddScoped<StructureHandler>();
        return services;
    }

    public static IEndpointRouteBuilder MapCollectionsModule(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapCollectionEndpoints();
        return endpoints;
    }
}
