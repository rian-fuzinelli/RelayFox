using RelayFox.Api.Modules.Workspaces.Contracts;
using RelayFox.Api.Shared.Results;
using RelayFox.Api.Shared.Validation;

namespace RelayFox.Api.Modules.Requests.Features.ExecuteRequest;

public sealed class ExecuteRequestHandler(IWorkspaceAccess workspaces, RequestRunner runner)
{
    public async Task<Result<ExecutionDetailResponse>> HandleAsync(string token, RequestDefinition definition, string? environment, CancellationToken cancellationToken)
    {
        var workspace = await workspaces.ResolveAsync(token, cancellationToken);
        if (workspace.IsFailure)
        {
            return workspace.Error;
        }

        var execution = await runner.RunAsync(workspace.Value, definition.ToSpec(), savedRequestId: null, environment, placement: null, cancellationToken);
        return execution.IsFailure ? execution.Error : execution.Value.ToDetail();
    }
}

internal static class ExecuteRequestEndpoint
{
    public static void MapExecuteRequest(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapPost("/api/workspaces/{token}/executions", async (
                string token,
                RequestDefinition definition,
                string? environment,
                ExecuteRequestHandler handler,
                CancellationToken cancellationToken) =>
                (await handler.HandleAsync(token, definition, environment, cancellationToken))
                    .Match(execution => TypedResults.Created($"/api/workspaces/{token}/executions/{execution.Id}", execution)))
            .WithName("ExecuteRequest")
            .WithTags("Requests")
            .WithValidation<RequestDefinition>()
            .Produces<ExecutionDetailResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status404NotFound);
}
