using RelayFox.Api.Modules.Collections.Contracts;
using RelayFox.Api.Modules.Requests.Domain;
using RelayFox.Api.Modules.Requests.Features.ExecuteRequest;
using RelayFox.Api.Modules.Requests.Features.SavedRequests;
using RelayFox.Api.Modules.Workspaces.Contracts;
using RelayFox.Api.Shared.Results;
using RelayFox.Api.Shared.Validation;

namespace RelayFox.Api.Modules.Requests.Features.PreviewRequest;

public sealed record PreviewResponse(
    string? EnvironmentName,
    RequestDetail Request,
    IReadOnlyList<string> UsedVariables,
    IReadOnlyList<string> MissingVariables);

public sealed class PreviewRequestHandler(IWorkspaceAccess workspaces, SavedRequestStore store, RequestRunner runner, ICollectionPlacement placements)
{
    public async Task<Result<PreviewResponse>> PreviewAsync(string token, RequestDefinition definition, string? environment, CancellationToken cancellationToken)
    {
        var workspace = await workspaces.ResolveAsync(token, cancellationToken);
        return workspace.IsFailure
            ? workspace.Error
            : await PreviewAsync(workspace.Value, definition.ToSpec(), environment, placement: null, cancellationToken);
    }

    public async Task<Result<PreviewResponse>> PreviewSavedAsync(string token, Guid id, string? environment, CancellationToken cancellationToken)
    {
        var owned = await store.FindAsync(token, id, cancellationToken);
        return owned.IsFailure
            ? owned.Error
            : await PreviewAsync(owned.Value.Workspace, owned.Value.SavedRequest.Spec, environment,
                await placements.GetPlacementAsync(owned.Value.SavedRequest.Id, cancellationToken), cancellationToken);
    }

    private async Task<Result<PreviewResponse>> PreviewAsync(
        WorkspaceRef workspace, HttpRequestSpec template, string? environment, Placement? placement, CancellationToken cancellationToken)
    {
        var prepared = await runner.PrepareAsync(workspace, template, environment, placement, cancellationToken);
        if (prepared.IsFailure)
        {
            return prepared.Error;
        }

        var resolved = prepared.Value.Resolved;
        return new PreviewResponse(
            prepared.Value.EnvironmentName,
            ExecutionDetailMapper.ToDetail(resolved.Masked),
            [.. resolved.Used.Order(StringComparer.OrdinalIgnoreCase)],
            [.. resolved.Missing.Order(StringComparer.OrdinalIgnoreCase)]);
    }
}

internal static class PreviewRequestEndpoints
{
    public static void MapPreviewRequest(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/workspaces/{token}/previews", async (
                string token,
                RequestDefinition definition,
                string? environment,
                PreviewRequestHandler handler,
                CancellationToken cancellationToken) =>
                (await handler.PreviewAsync(token, definition, environment, cancellationToken)).Match(preview => TypedResults.Ok(preview)))
            .WithName("PreviewRequest")
            .WithTags("Requests")
            .WithValidation<RequestDefinition>()
            .Produces<PreviewResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        endpoints.MapGet("/api/workspaces/{token}/requests/{id:guid}/preview", async (
                string token,
                Guid id,
                string? environment,
                PreviewRequestHandler handler,
                CancellationToken cancellationToken) =>
                (await handler.PreviewSavedAsync(token, id, environment, cancellationToken)).Match(preview => TypedResults.Ok(preview)))
            .WithName("PreviewSavedRequest")
            .WithTags("Requests")
            .Produces<PreviewResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);
    }
}
