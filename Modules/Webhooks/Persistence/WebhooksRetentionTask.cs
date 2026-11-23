using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RelayFox.Api.Modules.Webhooks.Domain;
using RelayFox.Api.Shared.Persistence;
using RelayFox.Api.Shared.Retention;

namespace RelayFox.Api.Modules.Webhooks.Persistence;

internal sealed class WebhooksRetentionTask(RelayFoxDbContext db, IOptions<RetentionOptions> options) : IRetentionTask
{
    public string Name => "webhooks";

    public async Task<int> PurgeAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var batchSize = options.Value.BatchSize;
        var cutoff = now.Cutoff(options.Value.ExpiredInboxDays);

        // Captured events and inbox links are removed by FK cascade.
        return await BatchedDelete.RunAsync(batchSize, ct => db.Set<Inbox>()
            .Where(inbox => db.Set<Inbox>()
                .Where(old => old.ExpiresAt < cutoff)
                .OrderBy(old => old.ExpiresAt)
                .Select(old => old.Id)
                .Take(batchSize)
                .Contains(inbox.Id))
            .ExecuteDeleteAsync(ct), cancellationToken);
    }
}
