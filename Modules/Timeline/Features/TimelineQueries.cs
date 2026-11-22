using FluentValidation;
using Microsoft.EntityFrameworkCore;
using RelayFox.Api.Modules.Timeline.Domain;
using RelayFox.Api.Modules.Workspaces.Contracts;
using RelayFox.Api.Shared.Pagination;
using RelayFox.Api.Shared.Persistence;
using RelayFox.Api.Shared.Results;

namespace RelayFox.Api.Modules.Timeline.Features;

public sealed record RefDto(string Kind, Guid Id);

public sealed record TimelineEntryDto(
    Guid Id,
    string Kind,
    DateTimeOffset OccurredAt,
    RefDto Source,
    EntrySummary Summary,
    bool IsFailure,
    string? DetailUrl,
    IReadOnlyList<RefDto> Links);

public sealed record ChainItem(RefDto Source, TimelineEntryDto? Entry);

public sealed record ChainResponse(IReadOnlyList<ChainItem> Items);

public sealed record TimelineQuery(string? Kinds, DateTimeOffset? From, DateTimeOffset? To, string? Result, string? Cursor, int? Limit)
{
    public const string Success = "success";
    public const string Failure = "failure";

    public IReadOnlyList<EntryKind> ParsedKinds() =>
        [.. (Kinds ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(value => EntryKinds.TryParse(value, out var kind) ? kind : (EntryKind?)null)
            .OfType<EntryKind>()];
}

public sealed class TimelineQueryValidator : AbstractValidator<TimelineQuery>
{
    public TimelineQueryValidator()
    {
        RuleFor(q => q.Kinds)
            .Must(kinds => kinds!.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).All(k => EntryKinds.TryParse(k, out _)))
            .When(q => q.Kinds is not null)
            .WithMessage("Kinds must be a comma-separated list of: webhook, execution, mock_call, replay, run.");
        RuleFor(q => q.Result)
            .Must(result => result is TimelineQuery.Success or TimelineQuery.Failure)
            .When(q => q.Result is not null)
            .WithMessage("Result must be 'success' or 'failure'.");
        RuleFor(q => q.To)
            .GreaterThanOrEqualTo(q => q.From!.Value)
            .When(q => q.From.HasValue && q.To.HasValue)
            .WithMessage("'to' must not be before 'from'.");
        RuleFor(q => q.Limit).InclusiveBetween(1, PageQuery.MaxLimit).When(q => q.Limit.HasValue);
        RuleFor(q => q.Cursor).Must(c => KeysetCursor.TryDecode(c, out _)).When(q => q.Cursor is not null).WithMessage("The cursor is invalid.");
    }
}

internal static class TimelineMapping
{
    public static RefDto ToDto(this EntryRef reference) => new(reference.Kind.ToWire(), reference.Id);

    public static TimelineEntryDto ToDto(this TimelineEntry entry, string? workspaceToken) => new(
        entry.Id,
        entry.Kind.ToWire(),
        entry.OccurredAt,
        entry.Source.ToDto(),
        entry.Summary,
        entry.IsFailure,
        workspaceToken is null ? null : DetailUrl(entry, workspaceToken),
        [.. entry.Links.Select(link => new RefDto(link.TargetKind.ToWire(), link.TargetId))]);

    private static string? DetailUrl(TimelineEntry entry, string token) => entry.Kind switch
    {
        EntryKind.Execution => $"/api/workspaces/{token}/executions/{entry.SourceId}",
        EntryKind.MockCall => $"/api/workspaces/{token}/mocks/{entry.ParentId}/calls/{entry.SourceId}",
        EntryKind.Replay => $"/api/workspaces/{token}/replays/{entry.SourceId}",
        EntryKind.Run => $"/api/workspaces/{token}/runs/{entry.SourceId}",
        EntryKind.Webhook when entry.InboxToken is not null => $"/api/inboxes/{entry.InboxToken}/events/{entry.SourceId}",
        _ => null,
    };
}

public sealed class TimelineHandler(IWorkspaceAccess workspaces, RelayFoxDbContext db)
{
    private const int MaxChainDepth = 2;

    public async Task<Result<Page<TimelineEntryDto>>> ListAsync(string token, TimelineQuery query, CancellationToken cancellationToken)
    {
        var workspace = await workspaces.ResolveAsync(token, cancellationToken);
        if (workspace.IsFailure)
        {
            return workspace.Error;
        }

        var workspaceId = workspace.Value.Id;
        var entries = db.Set<TimelineEntry>().AsNoTracking().Where(e => e.WorkspaceId == workspaceId);
        var kinds = query.ParsedKinds();
        if (kinds.Count > 0)
        {
            entries = entries.Where(e => kinds.Contains(e.Kind));
        }

        if (query.From is { } from)
        {
            entries = entries.Where(e => e.OccurredAt >= from);
        }

        if (query.To is { } to)
        {
            entries = entries.Where(e => e.OccurredAt <= to);
        }

        if (query.Result is { } result)
        {
            var failure = result == TimelineQuery.Failure;
            entries = entries.Where(e => e.IsFailure == failure);
        }

        if (KeysetCursor.TryDecode(query.Cursor, out var cursor))
        {
            entries = entries.Where(e => e.OccurredAt < cursor.Timestamp || (e.OccurredAt == cursor.Timestamp && e.Id < cursor.Id));
        }

        var limit = query.Limit ?? PageQuery.DefaultLimit;
        var page = await entries.OrderByDescending(e => e.OccurredAt).ThenByDescending(e => e.Id)
            .Take(limit + 1)
            .Include(e => e.Links)
            .AsSplitQuery()
            .ToListAsync(cancellationToken);
        var hasMore = page.Count > limit;
        var items = hasMore ? page[..limit] : page;
        return new Page<TimelineEntryDto>(
            [.. items.Select(e => e.ToDto(token))],
            hasMore ? new KeysetCursor(items[^1].OccurredAt, items[^1].Id).Encode() : null);
    }

    public async Task<Result<TimelineEntryDto>> GetAsync(string token, Guid entryId, CancellationToken cancellationToken)
    {
        var found = await FindAsync(token, entryId, cancellationToken);
        return found.IsFailure ? found.Error : found.Value.ToDto(token);
    }

    public async Task<Result<ChainResponse>> ChainAsync(string token, Guid entryId, CancellationToken cancellationToken)
    {
        var found = await FindAsync(token, entryId, cancellationToken);
        if (found.IsFailure)
        {
            return found.Error;
        }

        var root = found.Value;
        var workspaceId = root.WorkspaceId;
        var entries = new Dictionary<Guid, TimelineEntry> { [root.Id] = root };
        var missing = new HashSet<EntryRef>();
        var frontier = new List<TimelineEntry> { root };

        for (var depth = 0; depth < MaxChainDepth && frontier.Count > 0; depth++)
        {
            var next = new List<TimelineEntry>();
            foreach (var entry in frontier)
            {
                foreach (var link in entry.Links)
                {
                    var target = await db.Set<TimelineEntry>().AsNoTracking().Include(e => e.Links)
                        .SingleOrDefaultAsync(e => e.WorkspaceId == workspaceId && e.Kind == link.TargetKind && e.SourceId == link.TargetId, cancellationToken);
                    if (target is null)
                    {
                        missing.Add(new EntryRef(link.TargetKind, link.TargetId));
                    }
                    else if (entries.TryAdd(target.Id, target))
                    {
                        next.Add(target);
                    }
                }

                var kind = entry.Kind;
                var sourceId = entry.SourceId;
                var referencing = await db.Set<TimelineEntry>().AsNoTracking().Include(e => e.Links)
                    .Where(e => e.WorkspaceId == workspaceId && e.Links.Any(l => l.TargetKind == kind && l.TargetId == sourceId))
                    .ToListAsync(cancellationToken);
                next.AddRange(referencing.Where(e => entries.TryAdd(e.Id, e)));
            }

            frontier = next;
        }

        var items = entries.Values
            .OrderBy(e => e.OccurredAt).ThenBy(e => e.Id)
            .Select(e => new ChainItem(e.Source.ToDto(), e.ToDto(token)))
            .Concat(missing.Select(reference => new ChainItem(reference.ToDto(), null)));
        return new ChainResponse([.. items]);
    }

    private async Task<Result<TimelineEntry>> FindAsync(string token, Guid entryId, CancellationToken cancellationToken)
    {
        var workspace = await workspaces.ResolveAsync(token, cancellationToken);
        if (workspace.IsFailure)
        {
            return workspace.Error;
        }

        var entry = await db.Set<TimelineEntry>().AsNoTracking().Include(e => e.Links)
            .SingleOrDefaultAsync(e => e.Id == entryId && e.WorkspaceId == workspace.Value.Id, cancellationToken);
        return entry is null ? TimelineErrors.NotFound : entry;
    }
}
