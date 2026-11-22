using Microsoft.EntityFrameworkCore;
using RelayFox.Api.Modules.Webhooks.Contracts;
using RelayFox.Api.Modules.Webhooks.Domain;
using RelayFox.Api.Modules.Webhooks.Features;
using RelayFox.Api.Shared.Persistence;

namespace RelayFox.Api.Modules.Webhooks;

internal sealed class CapturedEventSource(RelayFoxDbContext db) : ICapturedEventSource
{
    public async Task<CapturedEventSnapshot?> GetAsync(string inboxToken, Guid eventId, CancellationToken cancellationToken)
    {
        var inbox = await db.FindByTokenAsync(inboxToken, cancellationToken);
        if (inbox.IsFailure)
        {
            return null;
        }

        var inboxId = inbox.Value.Id;
        return await db.Set<CapturedEvent>().AsNoTracking()
            .Where(e => e.Id == eventId && e.InboxId == inboxId)
            .Select(e => new CapturedEventSnapshot(e.Id, e.InboxId, e.Method, e.Path, e.QueryString, e.Headers, e.ContentType, e.Body))
            .SingleOrDefaultAsync(cancellationToken);
    }
}
