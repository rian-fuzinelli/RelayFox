using RelayFox.Api.Shared.Results;
using RelayFox.Api.Shared.Validation;

namespace RelayFox.Api.Modules.Requests.Features.SavedRequests;

internal static class SavedRequestEndpoints
{
    public static void MapSavedRequests(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/workspaces/{token}/requests").WithTags("Requests");

        group.MapPost("/", async (string token, SaveRequestBody body, CreateSavedRequestHandler handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(token, body, cancellationToken))
                    .Match(saved => TypedResults.Created($"/api/workspaces/{token}/requests/{saved.Id}", saved)))
            .WithName("CreateSavedRequest")
            .WithValidation<SaveRequestBody>()
            .Produces<SavedRequestResponse>(StatusCodes.Status201Created);

        group.MapGet("/", async (string token, bool? unassigned, ListSavedRequestsHandler handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(token, unassigned ?? false, cancellationToken)).Match(list => TypedResults.Ok(list)))
            .WithName("ListSavedRequests")
            .Produces<SavedRequestList>();

        group.MapGet("/{id:guid}", async (string token, Guid id, GetSavedRequestHandler handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(token, id, cancellationToken)).Match(saved => TypedResults.Ok(saved)))
            .WithName("GetSavedRequest")
            .Produces<SavedRequestResponse>();

        group.MapPut("/{id:guid}", async (string token, Guid id, SaveRequestBody body, UpdateSavedRequestHandler handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(token, id, body, cancellationToken)).Match(saved => TypedResults.Ok(saved)))
            .WithName("UpdateSavedRequest")
            .WithValidation<SaveRequestBody>()
            .Produces<SavedRequestResponse>();

        group.MapDelete("/{id:guid}", async (string token, Guid id, DeleteSavedRequestHandler handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(token, id, cancellationToken)).Match(_ => TypedResults.NoContent()))
            .WithName("DeleteSavedRequest")
            .Produces(StatusCodes.Status204NoContent);

        group.MapPost("/{id:guid}/execute", async (string token, Guid id, string? environment, ExecuteSavedRequestHandler handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(token, id, environment, cancellationToken))
                    .Match(execution => TypedResults.Created($"/api/workspaces/{token}/executions/{execution.Id}", execution)))
            .WithName("ExecuteSavedRequest")
            .Produces<ExecutionDetailResponse>(StatusCodes.Status201Created);

        group.ProducesProblem(StatusCodes.Status404NotFound);
    }
}
