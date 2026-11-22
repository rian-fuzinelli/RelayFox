using RelayFox.Api.Modules.Replay.Domain;
using RelayFox.Api.Modules.Requests.Contracts;

namespace RelayFox.UnitTests.Replay;

public sealed class CollectionRunTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 22, 0, 0, 0, TimeSpan.Zero);

    private static DispatchedExecution Sent(string outcome, int? status) => new(Guid.NewGuid(), "GET", "https://x", outcome, status, 5, outcome == "success" ? null : "boom");

    [Theory]
    [InlineData("success", 200, false)]
    [InlineData("success", 399, false)]
    [InlineData("success", 400, true)]
    [InlineData("success", 503, true)]
    [InlineData("timeout", null, true)]
    public void Failure_means_send_error_or_status_400_plus(string outcome, int? status, bool failed) =>
        Assert.Equal(failed, CollectionRun.IsFailure(Sent(outcome, status)));

    [Fact]
    public void Records_items_in_order_and_counts_totals()
    {
        var run = CollectionRun.Start(Guid.NewGuid(), Guid.NewGuid(), null, "staging", stopOnFailure: true, total: 4, Now);

        run.RecordExecuted(Guid.NewGuid(), "ok", Sent("success", 200), Now);
        Assert.False(run.ShouldStop);
        run.RecordExecuted(Guid.NewGuid(), "bad", Sent("success", 500), Now);
        run.RecordFailed(Guid.NewGuid(), "missing var", "Undefined variables: x.", Now);
        run.RecordSkipped(Guid.NewGuid(), "rest", "not run", Now);
        run.Finish(stopped: true, Now);

        Assert.True(run.ShouldStop);
        Assert.Equal([0, 1, 2, 3], run.Items.Select(i => i.Order));
        Assert.Equal((1, 2, 1), (run.Succeeded, run.Failed, run.Skipped));
        Assert.Equal(RunStatus.Stopped, run.Status);
        Assert.Null(run.Items[1].Error);
        Assert.Equal(500, run.Items[1].StatusCode);
        Assert.Equal("Undefined variables: x.", run.Items[2].Error);
    }
}
