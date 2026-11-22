using RelayFox.Api.Shared.Results;

namespace RelayFox.Api.Modules.Timeline.Domain;

public enum EntryKind
{
    Webhook,
    Execution,
    MockCall,
    Replay,
    Run,
}

public sealed record EntryRef(EntryKind Kind, Guid Id);

public sealed record RunTotals(int Total, int Succeeded, int Failed, int Skipped);

public sealed record EntrySummary(
    string? Method,
    string? Target,
    int? StatusCode,
    string? Outcome,
    long? DurationMs,
    long? SizeBytes = null,
    RunTotals? Totals = null);

public sealed class EntryLink
{
    private EntryLink()
    {
    }

    public Guid EntryId { get; private set; }

    public EntryKind TargetKind { get; private set; }

    public Guid TargetId { get; private set; }

    internal static EntryLink To(Guid entryId, EntryRef target) => new() { EntryId = entryId, TargetKind = target.Kind, TargetId = target.Id };
}

public sealed class TimelineEntry
{
    private TimelineEntry()
    {
    }

    public Guid Id { get; private set; }

    public Guid WorkspaceId { get; private set; }

    public EntryKind Kind { get; private set; }

    public Guid SourceId { get; private set; }

    public Guid? ParentId { get; private set; }

    public string? InboxToken { get; private set; }

    public DateTimeOffset OccurredAt { get; private set; }

    public EntrySummary Summary { get; private set; } = null!;

    public bool IsFailure { get; private set; }

    public DateTimeOffset RecordedAt { get; private set; }

    public List<EntryLink> Links { get; private set; } = [];

    public EntryRef Source => new(Kind, SourceId);

    public static TimelineEntry Create(
        Guid workspaceId, EntryKind kind, Guid sourceId, DateTimeOffset occurredAt, EntrySummary summary, bool isFailure,
        IEnumerable<EntryRef> links, DateTimeOffset recordedAt, Guid? parentId = null, string? inboxToken = null)
    {
        var entry = new TimelineEntry
        {
            Id = Guid.CreateVersion7(occurredAt),
            WorkspaceId = workspaceId,
            Kind = kind,
            SourceId = sourceId,
            ParentId = parentId,
            InboxToken = inboxToken,
            OccurredAt = occurredAt,
            Summary = summary,
            IsFailure = isFailure,
            RecordedAt = recordedAt,
        };
        entry.Links = [.. links.Distinct().Select(link => EntryLink.To(entry.Id, link))];
        return entry;
    }
}

public static class TimelineErrors
{
    public static readonly Error NotFound = Error.NotFound("timeline.not_found", "The timeline entry does not exist in this workspace.");
}

public static class EntryKinds
{
    private static readonly Dictionary<EntryKind, string> ToWireMap = new()
    {
        [EntryKind.Webhook] = "webhook",
        [EntryKind.Execution] = "execution",
        [EntryKind.MockCall] = "mock_call",
        [EntryKind.Replay] = "replay",
        [EntryKind.Run] = "run",
    };

    private static readonly Dictionary<string, EntryKind> FromWireMap = ToWireMap.ToDictionary(p => p.Value, p => p.Key, StringComparer.OrdinalIgnoreCase);

    public static string ToWire(this EntryKind kind) => ToWireMap[kind];

    public static bool TryParse(string value, out EntryKind kind) => FromWireMap.TryGetValue(value.Trim(), out kind);
}
