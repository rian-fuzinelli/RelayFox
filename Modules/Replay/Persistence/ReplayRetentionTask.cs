using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RelayFox.Api.Modules.Replay.Domain;
using RelayFox.Api.Shared.Persistence;
using RelayFox.Api.Shared.Retention;

namespace RelayFox.Api.Modules.Replay.Persistence;

internal sealed class ReplayRetentionTask(RelayFoxDbContext db, IOptions<RetentionOptions> options) : IRetentionTask
{
    public string Name => "replay";

    public async Task<int> PurgeAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var batchSize = options.Value.BatchSize;
        var replayCutoff = now.Cutoff(options.Value.ReplayDays);
        var runCutoff = now.Cutoff(options.Value.CollectionRunDays);

        var replays = await BatchedDelete.RunAsync(batchSize, ct => db.Set<ReplayRecord>()
            .Where(replay => db.Set<ReplayRecord>()
                .Where(old => old.CreatedAt < replayCutoff)
                .OrderBy(old => old.CreatedAt)
                .Select(old => old.Id)
                .Take(batchSize)
                .Contains(replay.Id))
            .ExecuteDeleteAsync(ct), cancellationToken);

        // Run items are removed by FK cascade.
        var runs = await BatchedDelete.RunAsync(batchSize, ct => db.Set<CollectionRun>()
            .Where(run => db.Set<CollectionRun>()
                .Where(old => old.StartedAt < runCutoff)
                .OrderBy(old => old.StartedAt)
                .Select(old => old.Id)
                .Take(batchSize)
                .Contains(run.Id))
            .ExecuteDeleteAsync(ct), cancellationToken);

        return replays + runs;
    }
}
