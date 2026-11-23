using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RelayFox.Api.Modules.Timeline.Domain;
using RelayFox.Api.Shared.Persistence;
using RelayFox.Api.Shared.Retention;

namespace RelayFox.Api.Modules.Timeline.Persistence;

internal sealed class TimelineRetentionTask(RelayFoxDbContext db, IOptions<RetentionOptions> options) : IRetentionTask
{
    public string Name => "timeline";

    public async Task<int> PurgeAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var batchSize = options.Value.BatchSize;
        var cutoff = now.Cutoff(options.Value.TimelineDays);

        // Entry links are removed by FK cascade.
        return await BatchedDelete.RunAsync(batchSize, ct => db.Set<TimelineEntry>()
            .Where(entry => db.Set<TimelineEntry>()
                .Where(old => old.OccurredAt < cutoff)
                .OrderBy(old => old.OccurredAt)
                .Select(old => old.Id)
                .Take(batchSize)
                .Contains(entry.Id))
            .ExecuteDeleteAsync(ct), cancellationToken);
    }
}
