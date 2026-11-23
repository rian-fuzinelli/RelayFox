using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;
using RelayFox.Api.Modules.Webhooks.Features.CreateInbox;
using RelayFox.Api.Modules.Webhooks.Options;
using RelayFox.Api.Modules.Webhooks.Domain;
using RelayFox.Api.Modules.Workspaces.Contracts;
using RelayFox.Api.Shared.Persistence;
using RelayFox.Api.Shared.Results;

namespace RelayFox.Api.Modules.Webhooks.Features;

public sealed record InboxLinkResponse(Guid InboxId, string InboxToken, string Url, DateTimeOffset LinkedAt, DateTimeOffset ExpiresAt);

public sealed record InboxLinkList(IReadOnlyList<InboxLinkResponse> Items);

public sealed class InboxLinksHandler(IWorkspaceAccess workspaces, RelayFoxDbContext db, TimeProvider timeProvider, IOptions<WebhookInboxOptions> options)
{
    private const string UniqueViolation = "23505";

    public static readonly Error LinkedElsewhere =
        Error.Conflict("webhooks.inbox_linked_elsewhere", "The inbox is already linked to another workspace.");

    public async Task<Result<InboxLinkResponse>> LinkAsync(string token, string inboxToken, CancellationToken cancellationToken)
    {
        var target = await ResolveAsync(token, inboxToken, cancellationToken);
        if (target.IsFailure)
        {
            return target.Error;
        }

        var (workspace, inbox) = target.Value;
        var existing = await db.Set<InboxLink>().SingleOrDefaultAsync(l => l.InboxId == inbox.Id, cancellationToken);
        if (existing is not null)
        {
            return existing.WorkspaceId == workspace.Id ? ToResponse(existing, inbox) : LinkedElsewhere;
        }

        var link = InboxLink.Create(inbox.Id, workspace.Id, timeProvider);
        db.Add(link);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: UniqueViolation })
        {
            return LinkedElsewhere;
        }

        return ToResponse(link, inbox);
    }

    public async Task<Result<InboxLinkList>> ListAsync(string token, CancellationToken cancellationToken)
    {
        var workspace = await workspaces.ResolveAsync(token, cancellationToken);
        if (workspace.IsFailure)
        {
            return workspace.Error;
        }

        var workspaceId = workspace.Value.Id;
        var rows = await db.Set<InboxLink>().AsNoTracking()
            .Where(l => l.WorkspaceId == workspaceId)
            .Join(db.Set<Inbox>(), l => l.InboxId, i => i.Id, (l, i) => new { Link = l, Inbox = i })
            .OrderByDescending(row => row.Link.LinkedAt)
            .ToListAsync(cancellationToken);
        return new InboxLinkList([.. rows.Select(row => ToResponse(row.Link, row.Inbox))]);
    }

    public async Task<Result<bool>> UnlinkAsync(string token, string inboxToken, CancellationToken cancellationToken)
    {
        var target = await ResolveAsync(token, inboxToken, cancellationToken);
        if (target.IsFailure)
        {
            return target.Error;
        }

        var (workspace, inbox) = target.Value;
        var link = await db.Set<InboxLink>().SingleOrDefaultAsync(l => l.InboxId == inbox.Id && l.WorkspaceId == workspace.Id, cancellationToken);
        if (link is null)
        {
            return WebhookErrors.InboxNotFound;
        }

        db.Remove(link);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    private async Task<Result<(WorkspaceRef Workspace, Inbox Inbox)>> ResolveAsync(string token, string inboxToken, CancellationToken cancellationToken)
    {
        var workspace = await workspaces.ResolveAsync(token, cancellationToken);
        if (workspace.IsFailure)
        {
            return workspace.Error;
        }

        var inbox = await db.FindByTokenAsync(inboxToken, cancellationToken);
        return inbox.IsFailure ? inbox.Error : (workspace.Value, inbox.Value);
    }

    private InboxLinkResponse ToResponse(InboxLink link, Inbox inbox) =>
        new(inbox.Id, inbox.Token.Value, InboxUrl.For(options.Value, inbox.Token), link.LinkedAt, inbox.ExpiresAt);
}

internal static class InboxLinksEndpoints
{
    public static void MapInboxLinks(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/workspaces/{token}/inboxes").WithTags("Webhooks");

        group.MapPut("/{inboxToken}", async (string token, string inboxToken, InboxLinksHandler handler, CancellationToken ct) =>
                (await handler.LinkAsync(token, inboxToken, ct)).Match(link => TypedResults.Ok(link)))
            .WithName("LinkInbox").Produces<InboxLinkResponse>().ProducesProblem(StatusCodes.Status409Conflict);

        group.MapGet("/", async (string token, InboxLinksHandler handler, CancellationToken ct) =>
                (await handler.ListAsync(token, ct)).Match(list => TypedResults.Ok(list)))
            .WithName("ListLinkedInboxes").Produces<InboxLinkList>();

        group.MapDelete("/{inboxToken}", async (string token, string inboxToken, InboxLinksHandler handler, CancellationToken ct) =>
                (await handler.UnlinkAsync(token, inboxToken, ct)).Match(_ => TypedResults.NoContent()))
            .WithName("UnlinkInbox").Produces(StatusCodes.Status204NoContent);

        group.ProducesProblem(StatusCodes.Status404NotFound);
    }
}
