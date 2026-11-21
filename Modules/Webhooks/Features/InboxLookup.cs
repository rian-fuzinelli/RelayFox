using Microsoft.EntityFrameworkCore;
using RelayFox.Api.Modules.Webhooks.Domain;
using RelayFox.Api.Shared.Persistence;
using RelayFox.Api.Shared.Results;

namespace RelayFox.Api.Modules.Webhooks.Features;

internal static class InboxLookup
{
    public static async Task<Result<Inbox>> FindByTokenAsync(this RelayFoxDbContext db, string token, CancellationToken cancellationToken)
    {
        if (!InboxToken.TryParse(token, out var parsed))
        {
            return WebhookErrors.InboxNotFound;
        }

        var inbox = await db.Set<Inbox>().AsNoTracking().SingleOrDefaultAsync(i => i.Token == parsed, cancellationToken);
        return inbox is null ? WebhookErrors.InboxNotFound : inbox;
    }
}
