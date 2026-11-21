using FluentValidation;
using Microsoft.EntityFrameworkCore;
using RelayFox.Api.Modules.Webhooks.Domain;
using RelayFox.Api.Shared.Pagination;
using RelayFox.Api.Shared.Persistence;
using RelayFox.Api.Shared.Results;
using RelayFox.Api.Shared.Validation;

namespace RelayFox.Api.Modules.Webhooks.Features.ListEvents;

public sealed record ListEventsQuery(string? Cursor, int? Limit)
{
    public const int DefaultLimit = 50;
    public const int MaxLimit = 200;
}

public sealed record EventSummaryResponse(Guid Id, DateTimeOffset ReceivedAt, string Method, string Path, string? ContentType, long SizeBytes, string? SourceIp);

public sealed record ListEventsResponse(IReadOnlyList<EventSummaryResponse> Items, string? NextCursor);

public sealed class ListEventsValidator : AbstractValidator<ListEventsQuery>
{
    public ListEventsValidator()
    {
        RuleFor(query => query.Limit)
            .InclusiveBetween(1, ListEventsQuery.MaxLimit)
            .When(query => query.Limit.HasValue);
        RuleFor(query => query.Cursor)
            .Must(cursor => KeysetCursor.TryDecode(cursor, out _))
            .When(query => query.Cursor is not null)
            .WithMessage("The cursor is invalid.");
    }
}

public sealed class ListEventsHandler(RelayFoxDbContext db)
{
    public async Task<Result<ListEventsResponse>> HandleAsync(string token, ListEventsQuery query, CancellationToken cancellationToken)
    {
        var inbox = await db.FindByTokenAsync(token, cancellationToken);
        if (inbox.IsFailure)
        {
            return inbox.Error;
        }

        var limit = query.Limit ?? ListEventsQuery.DefaultLimit;
        var events = db.Set<CapturedEvent>().AsNoTracking().Where(e => e.InboxId == inbox.Value.Id);
        if (KeysetCursor.TryDecode(query.Cursor, out var cursor))
        {
            events = events.Where(e => e.ReceivedAt < cursor.Timestamp || (e.ReceivedAt == cursor.Timestamp && e.Id < cursor.Id));
        }

        var page = await events
            .OrderByDescending(e => e.ReceivedAt)
            .ThenByDescending(e => e.Id)
            .Take(limit + 1)
            .Select(e => new EventSummaryResponse(e.Id, e.ReceivedAt, e.Method, e.Path, e.ContentType, e.SizeBytes, e.SourceIp))
            .ToListAsync(cancellationToken);

        var hasMore = page.Count > limit;
        var items = hasMore ? page[..limit] : page;
        var nextCursor = hasMore ? new KeysetCursor(items[^1].ReceivedAt, items[^1].Id).Encode() : null;

        return new ListEventsResponse(items, nextCursor);
    }
}

internal static class ListEventsEndpoint
{
    public static void MapListEvents(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet("/api/inboxes/{token}/events", async (
                string token,
                [AsParameters] ListEventsQuery query,
                ListEventsHandler handler,
                CancellationToken cancellationToken) =>
                (await handler.HandleAsync(token, query, cancellationToken)).Match(events => TypedResults.Ok(events)))
            .WithName("ListEvents")
            .WithTags("Webhooks")
            .WithValidation<ListEventsQuery>()
            .Produces<ListEventsResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);
}
