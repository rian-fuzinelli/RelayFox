using RelayFox.Api.Modules.Mocks.Contracts;
using RelayFox.Api.Modules.Replay.Contracts;
using RelayFox.Api.Modules.Requests.Contracts;
using RelayFox.Api.Modules.Timeline.Domain;
using RelayFox.Api.Modules.Webhooks.Contracts;

namespace RelayFox.UnitTests.Timeline;

public sealed class EntryFactoryTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 22, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Workspace = Guid.NewGuid();

    [Fact]
    public void Webhook_from_unlinked_inbox_has_no_entry() =>
        Assert.Null(EntryFactory.From(new WebhookReceived(Guid.NewGuid(), Guid.NewGuid(), "tok", "POST", "/x", 3, Now), Now));

    [Fact]
    public void Webhook_from_linked_inbox_keeps_inbox_token()
    {
        var entry = EntryFactory.From(new WebhookReceived(Guid.NewGuid(), Guid.NewGuid(), "tok", "POST", "/x", 3, Now, Workspace), Now)!;

        Assert.Equal((EntryKind.Webhook, Workspace, "tok", false), (entry.Kind, entry.WorkspaceId, entry.InboxToken, entry.IsFailure));
        Assert.Equal(3, entry.Summary.SizeBytes);
    }

    [Theory]
    [InlineData("success", 200, false)]
    [InlineData("success", 399, false)]
    [InlineData("success", 400, true)]
    [InlineData("timeout", null, true)]
    public void Execution_failure_is_send_error_or_status_400_plus(string outcome, int? status, bool failed)
    {
        var entry = EntryFactory.From(new RequestExecuted(Guid.NewGuid(), Workspace, null, "GET", "https://x", outcome, status, 5, Now, null, null), Now);

        Assert.Equal(failed, entry.IsFailure);
        Assert.Equal("https://x", entry.Summary.Target);
    }

    [Theory]
    [InlineData("matched", 200, false)]
    [InlineData("matched", 503, true)]
    [InlineData("unmatched", 404, true)]
    [InlineData("cancelled", 499, true)]
    public void Mock_call_failure(string outcome, int status, bool failed)
    {
        var mockId = Guid.NewGuid();
        var entry = EntryFactory.From(new MockCallReceived(Guid.NewGuid(), mockId, Workspace, "GET", "/a", outcome, status, null, Now), Now);

        Assert.Equal(failed, entry.IsFailure);
        Assert.Equal(mockId, entry.ParentId);
    }

    [Theory]
    [InlineData("event", EntryKind.Webhook)]
    [InlineData("execution", EntryKind.Execution)]
    public void Replay_links_to_its_source_and_generated_execution(string sourceKind, EntryKind expected)
    {
        var source = Guid.NewGuid();
        var execution = Guid.NewGuid();

        var entry = EntryFactory.From(new ReplayCompleted(Guid.NewGuid(), Workspace, sourceKind, source, execution, "success", 200, Now), Now);

        Assert.Equal(
            [(expected, source), (EntryKind.Execution, execution)],
            entry.Links.Select(l => (l.TargetKind, l.TargetId)));
    }

    [Fact]
    public void Run_links_to_executions_and_fails_with_failed_items()
    {
        Guid[] executions = [Guid.NewGuid(), Guid.NewGuid()];

        var entry = EntryFactory.From(new CollectionRunCompleted(Guid.NewGuid(), Workspace, Guid.NewGuid(), "completed", 3, 1, 1, 1, Now, executions), Now);

        Assert.True(entry.IsFailure);
        Assert.Equal(executions, entry.Links.Select(l => l.TargetId));
        Assert.Equal(new RunTotals(3, 1, 1, 1), entry.Summary.Totals);
    }
}
