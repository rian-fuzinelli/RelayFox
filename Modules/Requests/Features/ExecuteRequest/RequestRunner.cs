using RelayFox.Api.Modules.Collections.Contracts;
using RelayFox.Api.Modules.Environments.Contracts;
using RelayFox.Api.Modules.Requests.Contracts;
using RelayFox.Api.Modules.Requests.Domain;
using RelayFox.Api.Modules.Requests.Outbound;
using RelayFox.Api.Modules.Requests.Templating;
using RelayFox.Api.Modules.Workspaces.Contracts;
using RelayFox.Api.Shared.Messaging;
using RelayFox.Api.Shared.Persistence;
using RelayFox.Api.Shared.Results;

namespace RelayFox.Api.Modules.Requests.Features.ExecuteRequest;

public sealed record PreparedRequest(ResolvedRequest Resolved, string? EnvironmentName);

public sealed partial class RequestRunner(
    OutboundRequestExecutor executor,
    IVariableScopeProvider scopes,
    RelayFoxDbContext db,
    SensitiveHeaderMasker masker,
    IIntegrationEventPublisher publisher,
    TimeProvider timeProvider,
    ILogger<RequestRunner> logger)
{
    public async Task<Result<PreparedRequest>> PrepareAsync(
        WorkspaceRef workspace, HttpRequestSpec template, string? environmentName, Placement? placement, CancellationToken cancellationToken)
    {
        var scope = await scopes.GetAsync(workspace.Id, environmentName, placement?.CollectionId, cancellationToken);
        if (scope.IsFailure)
        {
            return scope.Error;
        }

        return new PreparedRequest(RequestTemplateResolver.Resolve(template, scope.Value), scope.Value.EnvironmentName);
    }

    public async Task<Result<RequestExecution>> RunAsync(
        WorkspaceRef workspace,
        HttpRequestSpec template,
        Guid? savedRequestId,
        string? environmentName,
        Placement? placement,
        CancellationToken cancellationToken)
    {
        var prepared = await PrepareAsync(workspace, template, environmentName, placement, cancellationToken);
        if (prepared.IsFailure)
        {
            return prepared.Error;
        }

        var resolved = prepared.Value.Resolved;
        if (resolved.Missing.Count > 0)
        {
            return EnvironmentErrors.UnresolvedVariables(resolved.Missing);
        }

        var valid = HttpRequestRules.ValidateResolved(resolved.Real);
        if (valid.IsFailure)
        {
            return valid.Error;
        }

        var input = new ExecutionInput(
            workspace.Id,
            savedRequestId,
            resolved.Masked,
            timeProvider.GetUtcNow(),
            resolved.HadPlaceholders ? template : null,
            prepared.Value.EnvironmentName,
            placement?.CollectionId,
            placement?.CollectionName);
        var result = await executor.ExecuteAsync(resolved.Real, cancellationToken);

        var redactor = new ExecutionRedactor(resolved);
        var redirects = redactor.Redact(result.Redirects);
        var execution = result.Outcome == ExecutionOutcome.Success
            ? RequestExecution.Succeeded(input, masker, redactor.Redact(result.Response!), redirects, result.DurationMs)
            : RequestExecution.Failed(input, masker, result.Outcome, redactor.Redact(result.ErrorMessage ?? result.Outcome.ToWire()), redirects, result.DurationMs);

        db.Add(execution);
        await db.SaveChangesAsync(cancellationToken);
        await PublishBestEffortAsync(execution, cancellationToken);

        return execution;
    }

    private async Task PublishBestEffortAsync(RequestExecution execution, CancellationToken cancellationToken)
    {
        try
        {
            await publisher.PublishAsync(
                new RequestExecuted(
                    execution.Id,
                    execution.WorkspaceId,
                    execution.SavedRequestId,
                    execution.Request.Method,
                    execution.Request.Url,
                    execution.Outcome.ToWire(),
                    execution.Response?.StatusCode,
                    execution.DurationMs,
                    execution.StartedAt,
                    execution.EnvironmentName,
                    execution.CollectionId),
                cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogPublishFailed(exception, execution.Id);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to publish RequestExecuted for execution {ExecutionId}")]
    private partial void LogPublishFailed(Exception exception, Guid executionId);
}
