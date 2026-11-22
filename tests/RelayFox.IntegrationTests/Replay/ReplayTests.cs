using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using RelayFox.Api.Modules.Replay.Domain;
using RelayFox.Api.Modules.Replay.Features;
using RelayFox.Api.Shared.Pagination;
using RelayFox.IntegrationTests.Infrastructure;

namespace RelayFox.IntegrationTests.Replay;

public sealed class ReplayTests(RelayFoxApiFactory factory, TargetServer target)
{
    private readonly HttpClient _client = factory.CreateClient();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<(string Inbox, Guid EventId)> CaptureAsync(byte[] body, string path = "/stripe?x=1&y=2", int? ttlMinutes = null)
    {
        var inbox = await _client.CreateInboxAsync(ttlMinutes);
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/in/{inbox.Token}{path}") { Content = new ByteArrayContent(body) };
        request.Content.Headers.ContentType = new("application/json");
        request.Headers.Add("Stripe-Signature", "t=1,v1=abc");
        request.Headers.Add("X-Literal", "{{notAVariable}}");
        request.Headers.Add("X-Forwarded-For", "9.9.9.9");
        var eventId = await _client.CaptureAsync(request);
        return (inbox.Token, eventId);
    }

    [Fact]
    public async Task Event_replay_arrives_identical_to_the_original()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var body = Encoding.UTF8.GetBytes("""{"type":"charge.paid","tpl":"{{x}}"}""");
        var (inbox, eventId) = await CaptureAsync(body);

        var replay = await _client.ReplayEventAsync(workspace.Token, new EventReplayBody(inbox, eventId, target.Url("/echo/hooks"), null, null, null));
        var echo = await _client.EchoAsync(replay.ExecutionUrl);

        Assert.Equal("success", replay.Outcome);
        Assert.Equal(200, replay.StatusCode);
        Assert.Equal(ReplaySourceKind.Event, replay.Source.Kind);
        Assert.Equal(eventId, replay.Source.Id);
        Assert.Equal("POST", echo.Method);
        Assert.Equal("/echo/hooks/stripe", echo.Path);
        Assert.Equal("?x=1&y=2", echo.Query);
        Assert.Equal(body, Convert.FromBase64String(echo.BodyBase64));
        Assert.Equal("application/json", echo.ContentType);
        Assert.Equal(["t=1,v1=abc"], echo.Headers["Stripe-Signature"]);
        Assert.Equal(["{{notAVariable}}"], echo.Headers["X-Literal"]);
        Assert.False(echo.Headers.ContainsKey("X-Forwarded-For"));
        Assert.NotEqual("relayfox.test", echo.Headers["Host"].Single());
    }

    [Fact]
    public async Task Event_replay_applies_edits_and_leaves_the_event_intact()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        await _client.PutVariablesAsync(workspace.Token, [new("who", "edited", false)]);
        var (inbox, eventId) = await CaptureAsync("""{"a":1}"""u8.ToArray());
        var overrides = new ReplayOverrides(
            "PUT", null, new HeaderEdits(new() { ["X-Debug"] = ["{{who}}"] }, ["Stripe-Signature"]), new() { ["z"] = ["9"] }, """{"a":2}""", null, "text/plain");

        var replay = await _client.ReplayEventAsync(workspace.Token, new EventReplayBody(inbox, eventId, target.Url("/echo"), PreservePath: false, null, overrides));
        var echo = await _client.EchoAsync(replay.ExecutionUrl);
        var original = await _client.GetFromJsonAsync<JsonElement>($"/api/inboxes/{inbox}/events/{eventId}", Ct);

        Assert.Equal("PUT", echo.Method);
        Assert.Equal("/echo", echo.Path);
        Assert.Equal("?z=9", echo.Query);
        Assert.Equal(["edited"], echo.Headers["X-Debug"]);
        Assert.False(echo.Headers.ContainsKey("Stripe-Signature"));
        Assert.Equal("""{"a":2}""", Encoding.UTF8.GetString(Convert.FromBase64String(echo.BodyBase64)));
        Assert.Equal(["X-Debug"], replay.Overrides.SetHeaders);
        Assert.Equal("POST", original.GetProperty("method").GetString());
        Assert.Contains("\"a\": 1", original.GetProperty("body").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Binary_event_is_replayed_byte_for_byte()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        byte[] body = [0, 1, 2, 250, 255];
        var (inbox, eventId) = await CaptureAsync(body, path: "");

        var replay = await _client.ReplayEventAsync(workspace.Token, new EventReplayBody(inbox, eventId, target.Url("/echo"), null, null, null));

        Assert.Equal(body, Convert.FromBase64String((await _client.EchoAsync(replay.ExecutionUrl)).BodyBase64));
    }

    [Fact]
    public async Task Expired_inbox_events_can_still_be_replayed()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var (inbox, eventId) = await CaptureAsync("{}"u8.ToArray(), ttlMinutes: 5);
        factory.Time.Advance(TimeSpan.FromMinutes(10));

        var replay = await _client.ReplayEventAsync(workspace.Token, new EventReplayBody(inbox, eventId, target.Url("/echo"), null, null, null));

        Assert.Equal("success", replay.Outcome);
    }

    [Fact]
    public async Task Wrong_inbox_token_or_event_is_404()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var (inbox, eventId) = await CaptureAsync("{}"u8.ToArray());
        var other = await _client.CreateInboxAsync();

        var wrongToken = await _client.PostReplayAsync(workspace.Token, "events", new EventReplayBody(other.Token, eventId, target.Url("/echo"), null, null, null));
        var wrongEvent = await _client.PostReplayAsync(workspace.Token, "events", new EventReplayBody(inbox, Guid.NewGuid(), target.Url("/echo"), null, null, null));

        Assert.Equal(HttpStatusCode.NotFound, wrongToken.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, wrongEvent.StatusCode);
        Assert.Contains("replay.source_not_found", await wrongToken.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("not-a-url", null)]
    [InlineData("ftp://x/y", null)]
    [InlineData("https://x/y", "FETCH")]
    public async Task Invalid_event_replays_are_400(string targetUrl, string? method)
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var (inbox, eventId) = await CaptureAsync("{}"u8.ToArray());

        var response = await _client.PostReplayAsync(workspace.Token, "events",
            new EventReplayBody(inbox, eventId, targetUrl, null, null, ReplayOverrides.None with { Method = method }));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Blocked_destination_is_recorded_as_a_failed_replay()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var (inbox, eventId) = await CaptureAsync("{}"u8.ToArray());

        var replay = await _client.ReplayEventAsync(workspace.Token, new EventReplayBody(inbox, eventId, "http://10.0.0.1/hook", null, null, null));

        Assert.Equal("blocked_destination", replay.Outcome);
        Assert.Null(replay.StatusCode);
    }

    [Fact]
    public async Task Execution_replay_resolves_the_template_with_another_environment()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        await _client.CreateEnvironmentAsync(workspace.Token, "dev", [new("path", "dev", false)]);
        await _client.CreateEnvironmentAsync(workspace.Token, "staging", [new("path", "staging", false)]);
        var response = await _client.PostAsJsonAsync(
            $"/api/workspaces/{workspace.Token}/executions?environment=dev", ApiClientExtensions.Get(target.Url("/echo/") + "{{path}}"), Ct);
        var devExecution = (await response.Content.ReadFromJsonAsync<RelayFox.Api.Modules.Requests.Features.ExecutionDetailResponse>(TestJson.Options, Ct))!;

        var sameEnv = await _client.ReplayExecutionAsync(workspace.Token, new ExecutionReplayBody(devExecution.Id, null, null));
        var staging = await _client.ReplayExecutionAsync(workspace.Token, new ExecutionReplayBody(devExecution.Id, "staging", null));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("/echo/dev", (await _client.EchoAsync(sameEnv.ExecutionUrl)).Path);
        Assert.Equal("dev", sameEnv.Environment);
        Assert.Equal("/echo/staging", (await _client.EchoAsync(staging.ExecutionUrl)).Path);
        Assert.Equal(ReplaySourceKind.Execution, staging.Source.Kind);
    }

    [Fact]
    public async Task Masked_header_without_template_must_be_provided()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var definition = ApiClientExtensions.Get(target.Url("/echo")) with { Headers = new() { ["Authorization"] = ["Bearer plain"] } };
        var execution = await _client.ExecuteAsync(workspace.Token, definition);

        var rejected = await _client.PostReplayAsync(workspace.Token, "executions", new ExecutionReplayBody(execution.Id, null, null));
        var accepted = await _client.ReplayExecutionAsync(workspace.Token, new ExecutionReplayBody(
            execution.Id, null, ReplayOverrides.None with { Headers = new HeaderEdits(new() { ["Authorization"] = ["Bearer again"] }, null) }));

        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        Assert.Contains("replay.masked_value", await rejected.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
        Assert.Equal(["Bearer again"], (await _client.EchoAsync(accepted.ExecutionUrl)).Headers["Authorization"]);
    }

    [Fact]
    public async Task Secrets_never_appear_in_replay_records()
    {
        var secret = $"leak-probe-{Guid.NewGuid():N}";
        var workspace = await _client.CreateWorkspaceAsync();
        await _client.PutVariablesAsync(workspace.Token, [new("token", secret, true)]);
        var definition = ApiClientExtensions.Get(target.Url("/echo") + "?k={{token}}") with { Headers = new() { ["X-Key"] = ["{{token}}"] } };
        var execution = await _client.ExecuteAsync(workspace.Token, definition);

        var replay = await _client.ReplayExecutionAsync(workspace.Token, new ExecutionReplayBody(execution.Id, null, null));
        var list = await _client.GetStringAsync($"/api/workspaces/{workspace.Token}/replays", Ct);
        var echo = await _client.EchoAsync(replay.ExecutionUrl);

        Assert.Equal([secret], echo.Headers["X-Key"]);
        Assert.DoesNotContain(secret, JsonSerializer.Serialize(replay), StringComparison.Ordinal);
        Assert.DoesNotContain(secret, list, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Replays_are_listed_newest_first_and_isolated()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var other = await _client.CreateWorkspaceAsync();
        var execution = await _client.ExecuteAsync(workspace.Token, ApiClientExtensions.Get(target.Url("/echo")));
        var ids = new List<Guid>();
        for (var index = 0; index < 3; index++)
        {
            factory.Time.Advance(TimeSpan.FromSeconds(1));
            ids.Add((await _client.ReplayExecutionAsync(workspace.Token, new ExecutionReplayBody(execution.Id, null, null))).Id);
        }

        var first = await _client.GetFromJsonAsync<Page<ReplayResponse>>($"/api/workspaces/{workspace.Token}/replays?limit=2", TestJson.Options, Ct);
        var second = await _client.GetFromJsonAsync<Page<ReplayResponse>>($"/api/workspaces/{workspace.Token}/replays?limit=2&cursor={first!.NextCursor}", TestJson.Options, Ct);
        var single = await _client.GetFromJsonAsync<ReplayResponse>($"/api/workspaces/{workspace.Token}/replays/{ids[0]}", TestJson.Options, Ct);
        var foreign = await _client.GetAsync($"/api/workspaces/{other.Token}/replays/{ids[0]}", Ct);
        var foreignExecution = await _client.PostReplayAsync(other.Token, "executions", new ExecutionReplayBody(execution.Id, null, null));

        Assert.Equal([ids[2], ids[1]], first.Items.Select(r => r.Id));
        Assert.Equal([ids[0]], second!.Items.Select(r => r.Id));
        Assert.Null(second.NextCursor);
        Assert.Equal(execution.Id, single!.Source.Id);
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, foreignExecution.StatusCode);
    }

    [Fact]
    public async Task Replay_publishes_ReplayCompleted_and_RequestExecuted()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var (inbox, eventId) = await CaptureAsync("{}"u8.ToArray());

        var replay = await _client.ReplayEventAsync(workspace.Token, new EventReplayBody(inbox, eventId, target.Url("/echo"), null, null, null));

        var completed = Assert.Single(factory.ReplayHandler.Received, e => e.ReplayId == replay.Id);
        Assert.Equal("event", completed.SourceKind);
        Assert.Equal(eventId, completed.SourceId);
        Assert.Equal(200, completed.StatusCode);
        Assert.Contains(factory.RequestExecutedHandler.Received, e => e.ExecutionId == replay.ExecutionId);
    }
}
