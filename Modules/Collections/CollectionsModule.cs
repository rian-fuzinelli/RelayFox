using RelayFox.Api.Modules.Collections.Contracts;
using RelayFox.Api.Modules.Collections.Features;
using RelayFox.Api.Modules.Collections.Persistence;
using RelayFox.Api.Modules.Requests.Contracts;
using RelayFox.Api.Shared.Messaging;

namespace RelayFox.Api.Modules.Collections;

public static class CollectionsModule
{
    public static IServiceCollection AddCollectionsModule(this IServiceCollection services)
    {
        services.AddScoped<CollectionTreeStore>();
        services.AddScoped<CollectionsHandler>();
        services.AddScoped<StructureHandler>();
        services.AddScoped<GetTreeHandler>();
        services.AddScoped<ICollectionPlacement, CollectionPlacement>();
        services.AddScoped<ICollectionTraversal, CollectionTraversal>();
        services.AddScoped<DeleteStructureHandler>();
        services.AddScoped<IIntegrationEventHandler<SavedRequestDeleted>, SavedRequestDeletedHandler>();
        return services;
    }

    public static IEndpointRouteBuilder MapCollectionsModule(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapCollectionEndpoints();
        endpoints.MapGetTree();
        endpoints.MapDeleteStructure();
        return endpoints;
    }
}
