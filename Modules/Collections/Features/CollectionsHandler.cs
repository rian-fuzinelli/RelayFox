using Microsoft.EntityFrameworkCore;
using Npgsql;
using RelayFox.Api.Modules.Collections.Domain;
using RelayFox.Api.Modules.Workspaces.Contracts;
using RelayFox.Api.Shared.Persistence;
using RelayFox.Api.Shared.Results;

namespace RelayFox.Api.Modules.Collections.Features;

public sealed class CollectionsHandler(IWorkspaceAccess workspaces, RelayFoxDbContext db, TimeProvider timeProvider)
{
    private const string UniqueViolation = "23505";

    public async Task<Result<CollectionResponse>> CreateAsync(string token, CollectionBody body, CancellationToken cancellationToken)
    {
        var workspace = await workspaces.ResolveAsync(token, cancellationToken);
        if (workspace.IsFailure)
        {
            return workspace.Error;
        }

        var collections = db.Set<Collection>().Where(c => c.WorkspaceId == workspace.Value.Id);
        if (await collections.CountAsync(cancellationToken) >= Collection.MaxPerWorkspace)
        {
            return CollectionErrors.LimitExceeded("collections per workspace", Collection.MaxPerWorkspace);
        }

        var normalized = Collection.Normalize(body.Name);
        if (await collections.AnyAsync(c => c.NormalizedName == normalized, cancellationToken))
        {
            return CollectionErrors.NameConflict;
        }

        var collection = Collection.Create(workspace.Value.Id, body.Name, timeProvider);
        db.Add(collection);
        return await SaveAsync(collection, cancellationToken);
    }

    public async Task<Result<CollectionList>> ListAsync(string token, CancellationToken cancellationToken)
    {
        var workspace = await workspaces.ResolveAsync(token, cancellationToken);
        if (workspace.IsFailure)
        {
            return workspace.Error;
        }

        var workspaceId = workspace.Value.Id;
        var summaries = await db.Set<Collection>()
            .AsNoTracking()
            .Where(c => c.WorkspaceId == workspaceId)
            .OrderBy(c => c.NormalizedName)
            .Select(c => new CollectionSummary(
                c.Id,
                c.Name,
                db.Set<CollectionItem>().Count(i => i.CollectionId == c.Id),
                db.Set<Folder>().Count(f => f.CollectionId == c.Id),
                c.UpdatedAt))
            .ToListAsync(cancellationToken);

        return new CollectionList(summaries);
    }

    public async Task<Result<CollectionResponse>> GetAsync(string token, Guid id, CancellationToken cancellationToken)
    {
        var collection = await FindAsync(token, id, cancellationToken);
        return collection.IsFailure ? collection.Error : collection.Value.ToResponse();
    }

    public async Task<Result<CollectionResponse>> RenameAsync(string token, Guid id, CollectionBody body, CancellationToken cancellationToken)
    {
        var found = await FindAsync(token, id, cancellationToken);
        if (found.IsFailure)
        {
            return found.Error;
        }

        var collection = found.Value;
        var normalized = Collection.Normalize(body.Name);
        if (await db.Set<Collection>().AnyAsync(c => c.WorkspaceId == collection.WorkspaceId && c.NormalizedName == normalized && c.Id != id, cancellationToken))
        {
            return CollectionErrors.NameConflict;
        }

        collection.Rename(body.Name, timeProvider);
        return await SaveAsync(collection, cancellationToken);
    }

    public async Task<Result<Collection>> FindAsync(string token, Guid id, CancellationToken cancellationToken)
    {
        var workspace = await workspaces.ResolveAsync(token, cancellationToken);
        if (workspace.IsFailure)
        {
            return workspace.Error;
        }

        var collection = await db.Set<Collection>().SingleOrDefaultAsync(c => c.Id == id && c.WorkspaceId == workspace.Value.Id, cancellationToken);
        return collection is null ? CollectionErrors.NotFound : collection;
    }

    private async Task<Result<CollectionResponse>> SaveAsync(Collection collection, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return collection.ToResponse();
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: UniqueViolation })
        {
            return CollectionErrors.NameConflict;
        }
    }
}
