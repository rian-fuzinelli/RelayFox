using System.Net;
using Microsoft.Extensions.Options;
using RelayFox.Api.Modules.Requests.Contracts;
using RelayFox.Api.Modules.Requests.Domain;
using RelayFox.Api.Modules.Requests.Features.ExecuteRequest;
using RelayFox.Api.Modules.Requests.Features.GetExecution;
using RelayFox.Api.Modules.Requests.Features.ListExecutions;
using RelayFox.Api.Modules.Requests.Features.PreviewRequest;
using RelayFox.Api.Modules.Requests.Features.SavedRequests;
using RelayFox.Api.Modules.Requests.Outbound;
using RelayFox.Api.Modules.Workspaces.Contracts;

namespace RelayFox.Api.Modules.Requests;

public static class RequestsModule
{
    public static IServiceCollection AddRequestsModule(this IServiceCollection services)
    {
        services.AddScoped<RelayFox.Api.Shared.Retention.IRetentionTask, RelayFox.Api.Modules.Requests.Persistence.RequestsRetentionTask>();
        services.AddOptions<OutboundHttpOptions>()
            .BindConfiguration(OutboundHttpOptions.SectionName)
            .ValidateDataAnnotations()
            .Validate(options => OutboundHttpOptions.Validate(options).Count == 0, "Requests:Outbound configuration is invalid.")
            .ValidateOnStart();

        services.AddSingleton(provider =>
            new SensitiveHeaderMasker(provider.GetRequiredService<IOptions<OutboundHttpOptions>>().Value.SensitiveHeaders));
        services.AddSingleton<DestinationPolicy>();
        services.AddSingleton<GuardedConnectCallback>();
        services.AddHttpClient(OutboundRequestExecutor.ClientName, client => client.Timeout = Timeout.InfiniteTimeSpan)
            .ConfigurePrimaryHttpMessageHandler(provider => new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                AutomaticDecompression = DecompressionMethods.None,
                UseCookies = false,
                UseProxy = false,
                PooledConnectionLifetime = TimeSpan.FromMinutes(2),
                ConnectCallback = provider.GetRequiredService<GuardedConnectCallback>().ConnectAsync,
            });

        services.AddScoped<OutboundRequestExecutor>();
        services.AddScoped<RequestRunner>();
        services.AddScoped<ExecuteRequestHandler>();
        services.AddScoped<ListExecutionsHandler>();
        services.AddScoped<GetExecutionHandler>();
        services.AddScoped<SavedRequestStore>();
        services.AddScoped<CreateSavedRequestHandler>();
        services.AddScoped<UpdateSavedRequestHandler>();
        services.AddScoped<ListSavedRequestsHandler>();
        services.AddScoped<GetSavedRequestHandler>();
        services.AddScoped<DeleteSavedRequestHandler>();
        services.AddScoped<ExecuteSavedRequestHandler>();
        services.AddScoped<PreviewRequestHandler>();
        services.AddScoped<IWorkspaceUsage, WorkspaceUsageCounter>();
        services.AddScoped<ISavedRequestCatalog, SavedRequestCatalog>();
        services.AddScoped<RequestDispatcher>();
        services.AddScoped<IRequestDispatcher>(provider => provider.GetRequiredService<RequestDispatcher>());
        services.AddScoped<IExecutionSource>(provider => provider.GetRequiredService<RequestDispatcher>());

        return services;
    }

    public static IEndpointRouteBuilder MapRequestsModule(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapExecuteRequest();
        endpoints.MapListExecutions();
        endpoints.MapGetExecution();
        endpoints.MapSavedRequests();
        endpoints.MapPreviewRequest();
        return endpoints;
    }
}
