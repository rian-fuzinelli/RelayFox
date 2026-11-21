using RelayFox.Api.Modules.Workspaces.Contracts;
using RelayFox.Api.Modules.Workspaces.Features;

namespace RelayFox.Api.Modules.Workspaces;

public static class WorkspacesModule
{
    public static IServiceCollection AddWorkspacesModule(this IServiceCollection services)
    {
        services.AddScoped<IWorkspaceAccess, WorkspaceAccess>();
        services.AddScoped<CreateWorkspaceHandler>();
        services.AddScoped<GetWorkspaceHandler>();
        return services;
    }

    public static IEndpointRouteBuilder MapWorkspacesModule(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapCreateWorkspace();
        endpoints.MapGetWorkspace();
        return endpoints;
    }
}
