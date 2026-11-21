using RelayFox.Api.Modules.Requests.Domain;

namespace RelayFox.UnitTests.Requests;

public sealed class RequestExecutionTests
{
    private static readonly SensitiveHeaderMasker Masker = new([]);
    private static readonly DateTimeOffset StartedAt = new(2026, 11, 21, 12, 0, 0, TimeSpan.Zero);

    private static ExecutionInput Input() => new(
        Guid.CreateVersion7(),
        SavedRequestId: null,
        RequestDomainBuilders.Spec(headers: new() { ["Authorization"] = ["Bearer secret"] }),
        StartedAt);

    private static ResponseSnapshot Response() =>
        new(200, "OK", "1.1", [], "text/plain", null, "ok"u8.ToArray(), 2, Truncated: false, "https://api.example.com/orders");

    [Fact]
    public void Succeeded_stores_masked_request_and_response()
    {
        var execution = RequestExecution.Succeeded(Input(), Masker, Response(), [], durationMs: 42);

        Assert.Equal(ExecutionOutcome.Success, execution.Outcome);
        Assert.Equal([SensitiveHeaderMasker.MaskedValue], execution.Request.Headers["Authorization"]);
        Assert.Equal(200, execution.Response!.StatusCode);
        Assert.Equal(42, execution.DurationMs);
        Assert.Equal(StartedAt, execution.StartedAt);
        Assert.Null(execution.ErrorMessage);
    }

    [Fact]
    public void Failed_has_no_response_and_keeps_message()
    {
        var execution = RequestExecution.Failed(Input(), Masker, ExecutionOutcome.Timeout, "timed out", [], durationMs: 300);

        Assert.Equal(ExecutionOutcome.Timeout, execution.Outcome);
        Assert.Null(execution.Response);
        Assert.Equal("timed out", execution.ErrorMessage);
    }

    [Fact]
    public void Failed_rejects_success_outcome()
    {
        Assert.Throws<ArgumentException>(() => RequestExecution.Failed(Input(), Masker, ExecutionOutcome.Success, "x", [], 0));
    }

    [Theory]
    [InlineData(ExecutionOutcome.Success, "success")]
    [InlineData(ExecutionOutcome.ConnectionRefused, "connection_refused")]
    [InlineData(ExecutionOutcome.BlockedDestination, "blocked_destination")]
    [InlineData(ExecutionOutcome.TooManyRedirects, "too_many_redirects")]
    public void Outcome_wire_format_is_snake_case(ExecutionOutcome outcome, string wire)
    {
        Assert.Equal(wire, outcome.ToWire());
        Assert.Equal(outcome, ExecutionOutcomeWire.Parse(wire));
    }

    [Fact]
    public void Template_and_environment_are_kept_and_template_headers_masked()
    {
        var template = RequestDomainBuilders.Spec(headers: new() { ["Authorization"] = ["Bearer {{token}}"] });
        var input = Input() with { Template = template, EnvironmentName = "staging" };

        var execution = RequestExecution.Succeeded(input, Masker, Response(), [], durationMs: 1);

        Assert.Equal("staging", execution.EnvironmentName);
        Assert.Equal([SensitiveHeaderMasker.MaskedValue], execution.Template!.Headers["Authorization"]);
    }
}
