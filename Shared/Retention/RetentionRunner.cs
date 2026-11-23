using Microsoft.Extensions.Logging;

namespace RelayFox.Api.Shared.Retention;

public sealed partial class RetentionRunner(IServiceScopeFactory scopeFactory, TimeProvider timeProvider, ILogger<RetentionRunner> logger)
{
    /// <summary>Runs every registered task in a fresh scope; a failing task is logged and does not stop the others.</summary>
    public async Task<int> RunOnceAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var now = timeProvider.GetUtcNow();
        var total = 0;

        foreach (var task in scope.ServiceProvider.GetServices<IRetentionTask>())
        {
            try
            {
                var deleted = await task.PurgeAsync(now, cancellationToken);
                total += deleted;
                LogPurged(task.Name, deleted);
            }
            catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                LogFailed(exception, task.Name);
            }
        }

        return total;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Retention task {Task} purged {Deleted} rows")]
    private partial void LogPurged(string task, int deleted);

    [LoggerMessage(Level = LogLevel.Error, Message = "Retention task {Task} failed")]
    private partial void LogFailed(Exception exception, string task);
}
