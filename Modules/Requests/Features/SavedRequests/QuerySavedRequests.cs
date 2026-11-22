using Microsoft.EntityFrameworkCore;
using RelayFox.Api.Modules.Collections.Contracts;
using RelayFox.Api.Modules.Requests.Contracts;
using RelayFox.Api.Modules.Requests.Domain;
using RelayFox.Api.Modules.Requests.Features.ExecuteRequest;
using RelayFox.Api.Modules.Workspaces.Contracts;
using RelayFox.Api.Shared.Messaging;
using RelayFox.Api.Shared.Persistence;
using RelayFox.Api.Shared.Results;

namespace RelayFox.Api.Modules.Requests.Features.SavedRequests;

public sealed class ListSavedRequestsHandler(IWorkspaceAccess workspaces, RelayFoxDbContext db, ICollectionPlacement placements)
{
    public async Task<Result<SavedRequestList>> HandleAsync(string token, bool unassignedOnly, CancellationToken cancellationToken)
    {
        var workspace = await workspaces.ResolveAsync(token, cancellationToken);
        if (workspace.IsFailure)
        {
            return workspace.Error;
        }

        var rows = await db.Set<SavedRequest>()
            .AsNoTracking()
            .Where(s => s.WorkspaceId == workspace.Value.Id)
            .OrderBy(s => s.Name)
            .ThenBy(s => s.Id)
            .Select(s => new { s.Id, s.Name, s.Spec.Method, s.Spec.Url, s.UpdatedAt })
            .ToListAsync(cancellationToken);
        var placed = await placements.ListPlacementsAsync(workspace.Value.Id, cancellationToken);

        var items = rows
            .Where(row => !unassignedOnly || !placed.ContainsKey(row.Id))
            .Select(row =>
            {
                var placement = placed.GetValueOrDefault(row.Id);
                return new SavedRequestSummary(row.Id, row.Name, row.Method, row.Url, row.UpdatedAt, placement?.CollectionId, placement?.FolderId);
            })
            .ToList();

        return new SavedRequestList(items);
    }
}

public sealed class GetSavedRequestHandler(SavedRequestStore store)
{
    public async Task<Result<SavedRequestResponse>> HandleAsync(string token, Guid id, CancellationToken cancellationToken)
    {
        var owned = await store.FindAsync(token, id, cancellationToken);
        return owned.IsFailure ? owned.Error : owned.Value.SavedRequest.ToResponse();
    }
}

public sealed partial class DeleteSavedRequestHandler(
    SavedRequestStore store, RelayFoxDbContext db, IIntegrationEventPublisher publisher, ILogger<DeleteSavedRequestHandler> logger)
{
    public async Task<Result<Guid>> HandleAsync(string token, Guid id, CancellationToken cancellationToken)
    {
        var owned = await store.FindAsync(token, id, cancellationToken);
        if (owned.IsFailure)
        {
            return owned.Error;
        }

        db.Remove(owned.Value.SavedRequest);
        await db.SaveChangesAsync(cancellationToken);

        try
        {
            await publisher.PublishAsync(new SavedRequestDeleted(id, owned.Value.Workspace.Id), cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogPublishFailed(exception, id);
        }

        return id;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to publish SavedRequestDeleted for {SavedRequestId}")]
    private partial void LogPublishFailed(Exception exception, Guid savedRequestId);
}

public sealed class ExecuteSavedRequestHandler(SavedRequestStore store, RequestRunner runner, ICollectionPlacement placements)
{
    public async Task<Result<ExecutionDetailResponse>> HandleAsync(string token, Guid id, string? environment, CancellationToken cancellationToken)
    {
        var owned = await store.FindAsync(token, id, cancellationToken);
        if (owned.IsFailure)
        {
            return owned.Error;
        }

        var execution = await runner.RunAsync(owned.Value.Workspace, owned.Value.SavedRequest.Spec, owned.Value.SavedRequest.Id, environment,
            await placements.GetPlacementAsync(owned.Value.SavedRequest.Id, cancellationToken), cancellationToken);
        return execution.IsFailure ? execution.Error : execution.Value.ToDetail();
    }
}
