using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using RelayFox.Api.Modules.Mocks.Domain;
using RelayFox.Api.Modules.Mocks.Runtime;
using RelayFox.Api.Shared.Http;
using RelayFox.IntegrationTests.Infrastructure;

namespace RelayFox.IntegrationTests.Mocks;

public sealed class MockRuntimeTests(RelayFoxApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Matched_rule_responds_with_template_and_headers()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var mock = await _client.CreateMockAsync(workspace.Token);
        var rule = await _client.AddRuleAsync(workspace.Token, mock.Id, MocksClient.Rule(
            "GET", "/orders/{id}", body: """{"id":"{{request.path.id}}","status":"paid"}""", headers: new() { ["X-Request-Id"] = ["{{request.header.X-Request-Id}}"] }));

        using var request = new HttpRequestMessage(HttpMethod.Get, mock.MockPath("/orders/42"));
        request.Headers.Add("X-Request-Id", "req-1");
        var response = await _client.SendAsync(request, Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("""{"id":"42","status":"paid"}""", await response.Content.ReadAsStringAsync(Ct));
        Assert.Equal("application/json", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal("req-1", response.Headers.GetValues("X-Request-Id").Single());
        Assert.Equal("matched", response.Headers.GetValues(MockRequestHandler.MockHeader).Single());
        Assert.Equal(rule.Id.ToString(), response.Headers.GetValues(MockRequestHandler.RuleHeader).Single());
    }

    [Fact]
    public async Task Unmatched_request_returns_explanatory_404()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var mock = await _client.CreateMockAsync(workspace.Token);

        var response = await _client.PostAsync(mock.MockPath("/nao-existe"), content: null, Ct);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("unmatched", response.Headers.GetValues(MockRequestHandler.MockHeader).Single());
        Assert.Equal("no_mock_matched", body.GetProperty("error").GetString());
        Assert.Equal("POST", body.GetProperty("method").GetString());
        Assert.Equal("/nao-existe", body.GetProperty("path").GetString());
    }

    [Theory]
    [InlineData("/mock/doesnotexist/x")]
    [InlineData("/mock/AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA/x")]
    public async Task Unknown_token_is_404(string url)
    {
        var response = await _client.GetAsync(url, Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.False(response.Headers.Contains(MockRequestHandler.MockHeader));
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("PATCH")]
    [InlineData("DELETE")]
    [InlineData("OPTIONS")]
    public async Task Any_rule_answers_every_method(string method)
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var mock = await _client.CreateMockAsync(workspace.Token);
        await _client.AddRuleAsync(workspace.Token, mock.Id, MocksClient.Rule("ANY", "/echo", body: "{{request.method}}", contentType: "text/plain"));

        var response = await _client.SendAsync(new HttpRequestMessage(new HttpMethod(method), mock.MockPath("/echo")), Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(method, await response.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task Head_without_head_rule_does_not_match_get()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var mock = await _client.CreateMockAsync(workspace.Token);
        await _client.AddRuleAsync(workspace.Token, mock.Id, MocksClient.Rule("GET", "/x", body: "x"));

        var response = await _client.SendAsync(new HttpRequestMessage(HttpMethod.Head, mock.MockPath("/x")), Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Most_specific_and_conditional_rules_win()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var mock = await _client.CreateMockAsync(workspace.Token);
        await _client.AddRuleAsync(workspace.Token, mock.Id, MocksClient.Rule("GET", "/orders/{id}", body: "param"));
        await _client.AddRuleAsync(workspace.Token, mock.Id, MocksClient.Rule("GET", "/orders/special", body: "literal"));
        await _client.AddRuleAsync(workspace.Token, mock.Id, MocksClient.Rule("POST", "/charges", status: "201", body: "ok"));
        await _client.AddRuleAsync(workspace.Token, mock.Id, MocksClient.Rule("POST", "/charges", status: "402", body: "declined", headerConditions: new() { ["X-Scenario"] = "declined" }));
        await _client.AddRuleAsync(workspace.Token, mock.Id, MocksClient.Rule("GET", "/files/*", body: "{{request.path.*}}"));
        await _client.AddRuleAsync(workspace.Token, mock.Id, MocksClient.Rule("GET", "/dup", body: "second", priority: 2));
        await _client.AddRuleAsync(workspace.Token, mock.Id, MocksClient.Rule("GET", "/dup", body: "first", priority: 1));
        await _client.AddRuleAsync(workspace.Token, mock.Id, MocksClient.Rule("GET", "/dup", body: "disabled", priority: 0, enabled: false));

        using var declined = new HttpRequestMessage(HttpMethod.Post, mock.MockPath("/charges"));
        declined.Headers.Add("x-scenario", "declined");
        var declinedResponse = await _client.SendAsync(declined, Ct);
        var plainResponse = await _client.PostAsync(mock.MockPath("/charges"), content: null, Ct);

        Assert.Equal("literal", await _client.GetStringAsync(mock.MockPath("/orders/special"), Ct));
        Assert.Equal("param", await _client.GetStringAsync(mock.MockPath("/orders/7/"), Ct));
        Assert.Equal(HttpStatusCode.PaymentRequired, declinedResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Created, plainResponse.StatusCode);
        Assert.Equal("a/b/c.txt", await _client.GetStringAsync(mock.MockPath("/files/a/b/c.txt"), Ct));
        Assert.Equal("first", await _client.GetStringAsync(mock.MockPath("/dup"), Ct));
    }

    [Fact]
    public async Task Encoded_segments_are_decoded_before_matching()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var mock = await _client.CreateMockAsync(workspace.Token);
        await _client.AddRuleAsync(workspace.Token, mock.Id, MocksClient.Rule("GET", "/files/{name}", body: "[{{request.path.name}}]"));

        Assert.Equal("[a b]", await _client.GetStringAsync(mock.MockPath("/files/a%20b"), Ct));
        Assert.Equal("[a/b]", await _client.GetStringAsync(mock.MockPath("/files/a%2Fb"), Ct));
    }

    [Fact]
    public async Task Editing_a_rule_invalidates_the_cache()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var mock = await _client.CreateMockAsync(workspace.Token);
        var rule = await _client.AddRuleAsync(workspace.Token, mock.Id, MocksClient.Rule("GET", "/v", body: "one"));
        var before = await _client.GetStringAsync(mock.MockPath("/v"), Ct);

        await _client.PutAsJsonAsync($"/api/workspaces/{workspace.Token}/mocks/{mock.Id}/rules/{rule.Id}", MocksClient.Rule("GET", "/v", body: "two"), Ct);
        var afterEdit = await _client.GetStringAsync(mock.MockPath("/v"), Ct);
        await _client.DeleteAsync($"/api/workspaces/{workspace.Token}/mocks/{mock.Id}/rules/{rule.Id}", Ct);
        var afterDelete = await _client.GetAsync(mock.MockPath("/v"), Ct);

        Assert.Equal("one", before);
        Assert.Equal("two", afterEdit);
        Assert.Equal(HttpStatusCode.NotFound, afterDelete.StatusCode);
    }

    [Fact]
    public async Task Variables_follow_environment_precedence_and_secrets_never_leak()
    {
        var secret = $"leak-probe-{Guid.NewGuid():N}";
        var workspace = await _client.CreateWorkspaceAsync();
        await _client.PutVariablesAsync(workspace.Token, [new("baseUrl", "https://global", false), new("region", "us", false), new("apiKey", secret, true)]);
        await _client.CreateEnvironmentAsync(workspace.Token, "staging", [new("baseUrl", "https://staging", false)]);
        var mock = await _client.CreateMockAsync(workspace.Token, environment: "staging");
        await _client.AddRuleAsync(workspace.Token, mock.Id, MocksClient.Rule(
            "GET", "/cfg", body: "{{baseUrl}} {{region}} {{request.query.page}} {{apiKey}}", headers: new() { ["X-Key"] = ["{{apiKey}}"] }, contentType: "text/plain"));

        var response = await _client.GetAsync(mock.MockPath("/cfg?page=3"), Ct);
        var text = await response.Content.ReadAsStringAsync(Ct);
        var call = await _client.CallAsync(workspace.Token, mock.Id, (await _client.CallsAsync(workspace.Token, mock.Id)).Items.Single().Id);

        Assert.Equal("https://staging us 3 {{apiKey}}", text);
        Assert.Equal("{{apiKey}}", response.Headers.GetValues("X-Key").Single());
        Assert.DoesNotContain(secret, response.Headers.ToString(), StringComparison.Ordinal);
        Assert.Equal(["apiKey"], call.MissingVariables);
        Assert.DoesNotContain(secret, JsonSerializer.Serialize(call), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Deleted_environment_falls_back_to_globals()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        await _client.PutVariablesAsync(workspace.Token, [new("baseUrl", "https://global", false)]);
        var staging = await _client.CreateEnvironmentAsync(workspace.Token, "staging", [new("baseUrl", "https://staging", false)]);
        var mock = await _client.CreateMockAsync(workspace.Token, environment: "staging");
        await _client.AddRuleAsync(workspace.Token, mock.Id, MocksClient.Rule("GET", "/u", body: "{{baseUrl}}"));

        await _client.DeleteAsync($"/api/workspaces/{workspace.Token}/environments/{staging.Id}", Ct);

        Assert.Equal("https://global", await _client.GetStringAsync(mock.MockPath("/u"), Ct));
    }

    [Fact]
    public async Task Status_template_and_binary_body()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var mock = await _client.CreateMockAsync(workspace.Token);
        await _client.AddRuleAsync(workspace.Token, mock.Id, MocksClient.Rule("GET", "/status", status: "{{request.query.code}}", body: "s"));
        await _client.AddRuleAsync(workspace.Token, mock.Id, MocksClient.Rule("GET", "/bin", body: "AAH/", encoding: "base64", contentType: "application/octet-stream"));
        await _client.AddRuleAsync(workspace.Token, mock.Id, MocksClient.Rule("DELETE", "/empty", status: "204", body: "ignored"));

        var unavailable = await _client.GetAsync(mock.MockPath("/status?code=503"), Ct);
        var invalid = await _client.GetAsync(mock.MockPath("/status?code=abc"), Ct);
        var binary = await _client.GetByteArrayAsync(mock.MockPath("/bin"), Ct);
        var empty = await _client.DeleteAsync(mock.MockPath("/empty"), Ct);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, unavailable.StatusCode);
        Assert.Equal(HttpStatusCode.InternalServerError, invalid.StatusCode);
        Assert.Equal([0, 1, 255], binary);
        Assert.Equal(HttpStatusCode.NoContent, empty.StatusCode);
        Assert.Empty(await empty.Content.ReadAsByteArrayAsync(Ct));

        var calls = (await _client.CallsAsync(workspace.Token, mock.Id)).Items;
        var invalidCall = await _client.CallAsync(workspace.Token, mock.Id, calls.Single(c => c.Path == "/status" && c.Status == 500).Id);
        var emptyCall = await _client.CallAsync(workspace.Token, mock.Id, calls.Single(c => c.Path == "/empty").Id);
        Assert.Contains("invalid status", invalidCall.Notes, StringComparison.Ordinal);
        Assert.Contains("body omitted", emptyCall.Notes, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Body_over_the_limit_is_413_and_recorded()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var mock = await _client.CreateMockAsync(workspace.Token);

        var response = await _client.PostAsync(mock.MockPath("/upload"), new ByteArrayContent(new byte[RelayFoxApiFactory.MaxBodyBytes + 1]), Ct);
        var call = (await _client.CallsAsync(workspace.Token, mock.Id)).Items.Single();

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        Assert.Equal(MockCallOutcome.PayloadTooLarge, call.Outcome);
        Assert.Equal(413, call.Status);
    }

    [Fact]
    public async Task Calls_are_recorded_newest_first_with_detail()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var mock = await _client.CreateMockAsync(workspace.Token);
        var rule = await _client.AddRuleAsync(workspace.Token, mock.Id, MocksClient.Rule("POST", "/orders", status: "201", body: """{"ok":true}""", name: "Criar"));

        for (var index = 0; index < 3; index++)
        {
            factory.Time.Advance(TimeSpan.FromSeconds(1));
            await _client.PostAsync(mock.MockPath($"/orders?n={index}"), new StringContent("""{"n":1}""", Encoding.UTF8, "application/json"), Ct);
        }

        factory.Time.Advance(TimeSpan.FromSeconds(1));
        await _client.GetAsync(mock.MockPath("/missing"), Ct);
        var first = await _client.CallsAsync(workspace.Token, mock.Id, "?limit=2");
        var second = await _client.CallsAsync(workspace.Token, mock.Id, $"?limit=2&cursor={first.NextCursor}");
        var detail = await _client.CallAsync(workspace.Token, mock.Id, first.Items[1].Id);
        var missing = await _client.GetAsync($"/api/workspaces/{workspace.Token}/mocks/{mock.Id}/calls/{Guid.NewGuid()}", Ct);

        Assert.Equal(MockCallOutcome.Unmatched, first.Items[0].Outcome);
        Assert.Null(first.Items[0].RuleName);
        Assert.Equal(4, first.Items.Count + second.Items.Count);
        Assert.Null(second.NextCursor);
        Assert.Equal(MockCallOutcome.Matched, detail.Outcome);
        Assert.Equal(rule.Id, detail.RuleId);
        Assert.Equal("Criar", detail.RuleName);
        Assert.Equal(201, detail.Status);
        Assert.Equal("?n=2", detail.Request.QueryString);
        Assert.Equal(BodyFormat.Json, detail.Request.BodyFormat);
        Assert.Equal(BodyFormat.Json, detail.Response.BodyFormat);
        Assert.Contains("\"ok\": true", detail.Response.Body, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task Every_call_publishes_MockCallReceived()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var mock = await _client.CreateMockAsync(workspace.Token);
        var rule = await _client.AddRuleAsync(workspace.Token, mock.Id, MocksClient.Rule("GET", "/e"));

        await _client.GetAsync(mock.MockPath("/e"), Ct);
        await _client.GetAsync(mock.MockPath("/none"), Ct);

        var events = factory.MockCallHandler.Received.Where(e => e.MockServerId == mock.Id).ToList();
        Assert.Equal(2, events.Count);
        Assert.Contains(events, e => e.Outcome == "matched" && e.RuleId == rule.Id && e.Status == 200 && e.Path == "/e");
        Assert.Contains(events, e => e.Outcome == "unmatched" && e.RuleId is null && e.Status == 404);
    }

    [Fact]
    public async Task Delay_is_applied_with_the_time_provider()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var mock = await _client.CreateMockAsync(workspace.Token);
        await _client.AddRuleAsync(workspace.Token, mock.Id, MocksClient.Rule("GET", "/slow", body: "late", delayMs: 2000));

        var pending = _client.GetStringAsync(mock.MockPath("/slow"), Ct);
        await Task.Delay(500, Ct);
        Assert.False(pending.IsCompleted);

        factory.Time.Advance(TimeSpan.FromMilliseconds(1999));
        await Task.Delay(200, Ct);
        Assert.False(pending.IsCompleted);

        factory.Time.Advance(TimeSpan.FromMilliseconds(1));
        Assert.Equal("late", await pending.WaitAsync(TimeSpan.FromSeconds(10), Ct));

        var call = (await _client.CallsAsync(workspace.Token, mock.Id)).Items.Single();
        Assert.True(call.DurationMs >= 2000);
    }

    [Fact]
    public async Task Client_cancelling_during_delay_is_recorded_as_499()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var mock = await _client.CreateMockAsync(workspace.Token);
        await _client.AddRuleAsync(workspace.Token, mock.Id, MocksClient.Rule("GET", "/slow", delayMs: 30_000));

        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        var pending = _client.GetAsync(mock.MockPath("/slow"), cancel.Token);
        await Task.Delay(500, Ct);
        await cancel.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);

        var calls = await WaitForCallsAsync(workspace.Token, mock.Id);
        Assert.Equal(MockCallOutcome.Cancelled, calls.Single().Outcome);
        Assert.Equal(499, calls.Single().Status);
    }

    [Fact]
    public async Task Overhead_p95_stays_below_30ms_with_200_rules()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var mock = await _client.CreateMockAsync(workspace.Token);
        for (var index = 0; index < MockServer.MaxRules; index++)
        {
            var path = index == MockServer.MaxRules - 1 ? "/target/{id}" : $"/r{index}/{{id}}/x";
            await _client.AddRuleAsync(workspace.Token, mock.Id, MocksClient.Rule("GET", path, body: "{\"id\":\"{{request.path.id}}\"}"));
        }

        var limit = await _client.PostAsJsonAsync($"/api/workspaces/{workspace.Token}/mocks/{mock.Id}/rules", MocksClient.Rule("GET", "/over"), Ct);
        Assert.Equal(HttpStatusCode.BadRequest, limit.StatusCode);

        for (var warmup = 0; warmup < 10; warmup++)
        {
            await _client.GetAsync(mock.MockPath("/target/1"), Ct);
        }

        var samples = new List<double>();
        for (var index = 0; index < 100; index++)
        {
            var watch = Stopwatch.StartNew();
            var response = await _client.GetAsync(mock.MockPath($"/target/{index}"), Ct);
            watch.Stop();
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            samples.Add(watch.Elapsed.TotalMilliseconds);
        }

        var p95 = samples.Order().ElementAt(94);
        Assert.True(p95 < 30, $"p95 was {p95:F1} ms");
    }

    private async Task<IReadOnlyList<RelayFox.Api.Modules.Mocks.Features.CallSummary>> WaitForCallsAsync(string workspaceToken, Guid mockId)
    {
        for (var attempt = 0; attempt < 50; attempt++)
        {
            var page = await _client.CallsAsync(workspaceToken, mockId);
            if (page.Items.Count > 0)
            {
                return page.Items;
            }

            await Task.Delay(100, Ct);
        }

        return [];
    }
}
