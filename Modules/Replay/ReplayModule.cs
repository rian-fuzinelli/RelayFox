using RelayFox.Api.Modules.Replay.Features;
using RelayFox.Api.Shared.Pagination;
using RelayFox.Api.Shared.Results;
using RelayFox.Api.Shared.Validation;

namespace RelayFox.Api.Modules.Replay;

public static class ReplayModule
{
    public static IServiceCollection AddReplayModule(this IServiceCollection services)
    {
        services.AddScoped<RelayFox.Api.Shared.Retention.IRetentionTask, RelayFox.Api.Modules.Replay.Persistence.ReplayRetentionTask>();
        services.AddScoped<ReplayHandler>();
        return services;
    }

    public static IEndpointRouteBuilder MapReplayModule(this IEndpointRouteBuilder endpoints)
    {
        var workspace = endpoints.MapGroup("/api/workspaces/{token}").WithTags("Replay");

        workspace.MapPost("/replays/events", async (string token, EventReplayBody body, ReplayHandler handler, CancellationToken ct) =>
                (await handler.ReplayEventAsync(token, body, ct)).Match(r => TypedResults.Created($"/api/workspaces/{token}/replays/{r.Id}", r)))
            .WithName("ReplayEvent").WithValidation<EventReplayBody>()
            .Produces<ReplayResponse>(StatusCodes.Status201Created).ProducesProblem(StatusCodes.Status400BadRequest);

        workspace.MapPost("/replays/executions", async (string token, ExecutionReplayBody body, ReplayHandler handler, CancellationToken ct) =>
                (await handler.ReplayExecutionAsync(token, body, ct)).Match(r => TypedResults.Created($"/api/workspaces/{token}/replays/{r.Id}", r)))
            .WithName("ReplayExecution").WithValidation<ExecutionReplayBody>()
            .Produces<ReplayResponse>(StatusCodes.Status201Created).ProducesProblem(StatusCodes.Status400BadRequest);

        workspace.MapGet("/replays", async (string token, [AsParameters] PageQuery query, ReplayHandler handler, CancellationToken ct) =>
                (await handler.ListAsync(token, query, ct)).Match(page => TypedResults.Ok(page)))
            .WithName("ListReplays").WithValidation<PageQuery>().Produces<Page<ReplayResponse>>();

        workspace.MapGet("/replays/{id:guid}", async (string token, Guid id, ReplayHandler handler, CancellationToken ct) =>
                (await handler.GetAsync(token, id, ct)).Match(r => TypedResults.Ok(r)))
            .WithName("GetReplay").Produces<ReplayResponse>();

        workspace.MapPost("/collections/{id:guid}/runs", async (string token, Guid id, RunBody body, ReplayHandler handler, CancellationToken ct) =>
                (await handler.StartRunAsync(token, id, body, ct)).Match(run => TypedResults.Created($"/api/workspaces/{token}/runs/{run.Id}", run)))
            .WithName("StartCollectionRun")
            .Produces<RunResponse>(StatusCodes.Status201Created).ProducesProblem(StatusCodes.Status400BadRequest);

        workspace.MapGet("/collections/{id:guid}/runs", async (string token, Guid id, [AsParameters] PageQuery query, ReplayHandler handler, CancellationToken ct) =>
                (await handler.ListRunsAsync(token, id, query, ct)).Match(page => TypedResults.Ok(page)))
            .WithName("ListCollectionRuns").WithValidation<PageQuery>().Produces<Page<RunSummary>>();

        workspace.MapGet("/runs/{runId:guid}", async (string token, Guid runId, ReplayHandler handler, CancellationToken ct) =>
                (await handler.GetRunAsync(token, runId, ct)).Match(run => TypedResults.Ok(run)))
            .WithName("GetCollectionRun").Produces<RunResponse>();

        workspace.ProducesProblem(StatusCodes.Status404NotFound);
        return endpoints;
    }
}
