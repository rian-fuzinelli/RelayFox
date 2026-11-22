using FluentValidation;
using RelayFox.Api.Modules.Webhooks.Features;
using RelayFox.Api.Modules.Webhooks.Features.CaptureWebhook;
using RelayFox.Api.Modules.Webhooks.Features.CreateInbox;
using RelayFox.Api.Modules.Webhooks.Features.GetEvent;
using RelayFox.Api.Modules.Webhooks.Features.GetInbox;
using RelayFox.Api.Modules.Webhooks.Features.ListEvents;
using RelayFox.Api.Modules.Webhooks.Options;
using RelayFox.Api.Modules.Webhooks.Realtime;

namespace RelayFox.Api.Modules.Webhooks;

public static class WebhooksModule
{
    public const string RedisConnectionStringName = "Redis";

    public static IServiceCollection AddWebhooksModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<RelayFox.Api.Shared.Retention.IRetentionTask, RelayFox.Api.Modules.Webhooks.Persistence.WebhooksRetentionTask>();
        services.AddOptions<WebhookInboxOptions>()
            .BindConfiguration(WebhookInboxOptions.SectionName)
            .ValidateDataAnnotations()
            .Validate(options => options.DefaultTtlMinutes <= options.MaxTtlMinutes, "DefaultTtlMinutes must not exceed MaxTtlMinutes.")
            .ValidateOnStart();

        services.AddValidatorsFromAssemblyContaining<CreateInboxValidator>(includeInternalTypes: true);
        services.AddScoped<CreateInboxHandler>();
        services.AddScoped<CaptureWebhookHandler>();
        services.AddScoped<GetInboxHandler>();
        services.AddScoped<ListEventsHandler>();
        services.AddScoped<GetEventHandler>();
        services.AddScoped<InboxLinksHandler>();
        services.AddScoped<Contracts.ICapturedEventSource, CapturedEventSource>();
        services.AddSingleton<IInboxNotifier, SignalRInboxNotifier>();

        var signalR = services.AddSignalR();
        var redisConnectionString = configuration.GetConnectionString(RedisConnectionStringName);
        if (!string.IsNullOrWhiteSpace(redisConnectionString))
        {
            signalR.AddStackExchangeRedis(redisConnectionString);
        }

        return services;
    }

    public static IEndpointRouteBuilder MapWebhooksModule(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapCreateInbox();
        endpoints.MapCaptureWebhook();
        endpoints.MapGetInbox();
        endpoints.MapListEvents();
        endpoints.MapGetEvent();
        endpoints.MapInboxLinks();
        endpoints.MapHub<InboxHub>(InboxHub.Route);
        return endpoints;
    }
}
