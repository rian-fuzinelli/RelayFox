using RelayFox.Api.Modules.Requests.Contracts;
using RelayFox.Api.Modules.Requests.Domain;
using RelayFox.Api.Modules.Requests.Outbound;
using RelayFox.Api.Modules.Workspaces.Contracts;
using RelayFox.Api.Shared.Messaging;
using RelayFox.Api.Shared.Persistence;

namespace RelayFox.Api.Modules.Requests.Features.ExecuteRequest;

public sealed partial class RequestRunner(
    OutboundRequestExecutor executor,
    RelayFoxDbContext db,
    SensitiveHeaderMasker masker,
    IIntegrationEventPublisher publisher,
    TimeProvider timeProvider,
    ILogger<RequestRunner> logger)
{
    public async Task<RequestExecution> RunAsync(WorkspaceRef workspace, HttpRequestSpec spec, Guid? savedRequestId, CancellationToken cancellationToken)
    {
        var input = new ExecutionInput(workspace.Id, savedRequestId, spec, timeProvider.GetUtcNow());
        var result = await executor.ExecuteAsync(spec, cancellationToken);

        var execution = result.Outcome == ExecutionOutcome.Success
            ? RequestExecution.Succeeded(input, masker, result.Response!, result.Redirects, result.DurationMs)
            : RequestExecution.Failed(input, masker, result.Outcome, result.ErrorMessage ?? result.Outcome.ToWire(), result.Redirects, result.DurationMs);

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
                    execution.EnvironmentName),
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
