using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RelayFox.Api.Modules.Requests.Domain;
using RelayFox.Api.Shared.Persistence;
using RelayFox.Api.Shared.Retention;

namespace RelayFox.Api.Modules.Requests.Persistence;

internal sealed class RequestsRetentionTask(RelayFoxDbContext db, IOptions<RetentionOptions> options) : IRetentionTask
{
    public string Name => "requests";

    public async Task<int> PurgeAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var batchSize = options.Value.BatchSize;
        var cutoff = now.Cutoff(options.Value.ExecutionDays);

        return await BatchedDelete.RunAsync(batchSize, ct => db.Set<RequestExecution>()
            .Where(execution => db.Set<RequestExecution>()
                .Where(old => old.StartedAt < cutoff)
                .OrderBy(old => old.StartedAt)
                .Select(old => old.Id)
                .Take(batchSize)
                .Contains(execution.Id))
            .ExecuteDeleteAsync(ct), cancellationToken);
    }
}
