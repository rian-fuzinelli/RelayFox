using RelayFox.Api.Modules.Mocks.Contracts;
using RelayFox.Api.Modules.Replay.Contracts;
using RelayFox.Api.Modules.Requests.Contracts;
using RelayFox.Api.Modules.Timeline.Features;
using RelayFox.Api.Modules.Timeline.Realtime;
using RelayFox.Api.Modules.Timeline.Recording;
using RelayFox.Api.Modules.Webhooks.Contracts;
using RelayFox.Api.Shared.Messaging;
using RelayFox.Api.Shared.Pagination;
using RelayFox.Api.Shared.Results;
using RelayFox.Api.Shared.Validation;

namespace RelayFox.Api.Modules.Timeline;

public static class TimelineModule
{
    public static IServiceCollection AddTimelineModule(this IServiceCollection services)
    {
        services.AddScoped<RelayFox.Api.Shared.Retention.IRetentionTask, RelayFox.Api.Modules.Timeline.Persistence.TimelineRetentionTask>();
        services.AddSingleton<ITimelineNotifier, SignalRTimelineNotifier>();
        services.AddSingleton<TimelineRecorder>();
        services.AddSingleton<TimelineEventHandlers>();
        services.AddSingleton<IIntegrationEventHandler<WebhookReceived>>(p => p.GetRequiredService<TimelineEventHandlers>());
        services.AddSingleton<IIntegrationEventHandler<RequestExecuted>>(p => p.GetRequiredService<TimelineEventHandlers>());
        services.AddSingleton<IIntegrationEventHandler<MockCallReceived>>(p => p.GetRequiredService<TimelineEventHandlers>());
        services.AddSingleton<IIntegrationEventHandler<ReplayCompleted>>(p => p.GetRequiredService<TimelineEventHandlers>());
        services.AddSingleton<IIntegrationEventHandler<CollectionRunCompleted>>(p => p.GetRequiredService<TimelineEventHandlers>());
        services.AddScoped<TimelineHandler>();
        return services;
    }

    public static IEndpointRouteBuilder MapTimelineModule(this IEndpointRouteBuilder endpoints)
    {
        var timeline = endpoints.MapGroup("/api/workspaces/{token}/timeline").WithTags("Timeline");

        timeline.MapGet("/", async (string token, [AsParameters] TimelineQuery query, TimelineHandler handler, CancellationToken ct) =>
                (await handler.ListAsync(token, query, ct)).Match(page => TypedResults.Ok(page)))
            .WithName("ListTimeline").WithValidation<TimelineQuery>().Produces<Page<TimelineEntryDto>>();

        timeline.MapGet("/{entryId:guid}", async (string token, Guid entryId, TimelineHandler handler, CancellationToken ct) =>
                (await handler.GetAsync(token, entryId, ct)).Match(entry => TypedResults.Ok(entry)))
            .WithName("GetTimelineEntry").Produces<TimelineEntryDto>();

        timeline.MapGet("/{entryId:guid}/chain", async (string token, Guid entryId, TimelineHandler handler, CancellationToken ct) =>
                (await handler.ChainAsync(token, entryId, ct)).Match(chain => TypedResults.Ok(chain)))
            .WithName("GetTimelineChain").Produces<ChainResponse>();

        timeline.ProducesProblem(StatusCodes.Status404NotFound);
        endpoints.MapHub<TimelineHub>(TimelineHub.Route);
        return endpoints;
    }
}
