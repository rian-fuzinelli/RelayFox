using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RelayFox.Api.Modules.Mocks.Domain;
using RelayFox.Api.Shared.Persistence;
using RelayFox.Api.Shared.Retention;

namespace RelayFox.Api.Modules.Mocks.Persistence;

internal sealed class MocksRetentionTask(RelayFoxDbContext db, IOptions<RetentionOptions> options) : IRetentionTask
{
    public string Name => "mocks";

    public async Task<int> PurgeAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var batchSize = options.Value.BatchSize;
        var cutoff = now.Cutoff(options.Value.MockCallDays);

        // Only the call log ages out; mock servers and rules are user configuration.
        return await BatchedDelete.RunAsync(batchSize, ct => db.Set<MockCall>()
            .Where(call => db.Set<MockCall>()
                .Where(old => old.ReceivedAt < cutoff)
                .OrderBy(old => old.ReceivedAt)
                .Select(old => old.Id)
                .Take(batchSize)
                .Contains(call.Id))
            .ExecuteDeleteAsync(ct), cancellationToken);
    }
}
