using Microsoft.EntityFrameworkCore;
using RelayFox.Api.Modules.Collections.Domain;
using RelayFox.Api.Modules.Collections.Persistence;
using RelayFox.Api.Modules.Requests.Contracts;
using RelayFox.Api.Shared.Messaging;
using RelayFox.Api.Shared.Persistence;

namespace RelayFox.Api.Modules.Collections;

internal sealed class SavedRequestDeletedHandler(RelayFoxDbContext db, CollectionTreeStore store, TimeProvider timeProvider)
    : IIntegrationEventHandler<SavedRequestDeleted>
{
    public async Task HandleAsync(SavedRequestDeleted integrationEvent, CancellationToken cancellationToken)
    {
        var collectionId = await db.Set<CollectionItem>()
            .AsNoTracking()
            .Where(item => item.SavedRequestId == integrationEvent.SavedRequestId)
            .Select(item => (Guid?)item.CollectionId)
            .SingleOrDefaultAsync(cancellationToken);
        if (collectionId is null)
        {
            return;
        }

        var opened = await store.OpenAsync(integrationEvent.WorkspaceId, collectionId.Value, cancellationToken);
        if (opened.IsFailure)
        {
            return;
        }

        await using var session = opened.Value;
        if (session.Tree(collectionId.Value).RemoveRequest(integrationEvent.SavedRequestId))
        {
            await session.CommitAsync(timeProvider, cancellationToken);
        }
    }
}
