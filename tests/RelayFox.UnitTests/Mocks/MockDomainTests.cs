using System.Text;
using Microsoft.Extensions.Time.Testing;
using RelayFox.Api.Modules.Mocks.Domain;
using RelayFox.Api.Shared.Http;

namespace RelayFox.UnitTests.Mocks;

public sealed class RoutePatternTests
{
    [Theory]
    [InlineData("/orders/{id}", "/orders/42", true)]
    [InlineData("/orders/{id}", "/orders/42/", true)]
    [InlineData("/orders/{id}", "/orders", false)]
    [InlineData("/orders/{id}", "/orders/42/items", false)]
    [InlineData("/Orders", "/orders", false)]
    [InlineData("/files/*", "/files/a/b/c.txt", true)]
    [InlineData("/files/*", "/other/a", false)]
    [InlineData("/", "/", true)]
    public void Matches_paths(string pattern, string path, bool expected)
    {
        var parsed = RoutePattern.Parse(pattern);

        Assert.True(parsed.IsSuccess);
        Assert.Equal(expected, parsed.Value.Match(RoutePattern.SplitPath(path)) is not null);
    }

    [Fact]
    public void Captures_parameters_and_wildcard()
    {
        var match = RoutePattern.Parse("/users/{user}/files/*").Value.Match(RoutePattern.SplitPath("/users/ana/files/a/b.txt"))!;

        Assert.Equal("ana", match.Parameters["user"]);
        Assert.Equal("a/b.txt", match.Wildcard);
    }

    [Theory]
    [InlineData("orders")]
    [InlineData("")]
    [InlineData("/orders/{}")]
    [InlineData("/orders/{id}/{id}")]
    [InlineData("/files/*/x")]
    [InlineData("/files/**")]
    [InlineData("/a{id}")]
    [InlineData("/{a}{b}")]
    [InlineData("/{1x}")]
    public void Rejects_invalid_patterns(string pattern)
    {
        var parsed = RoutePattern.Parse(pattern);

        Assert.True(parsed.IsFailure);
        Assert.Equal("mocks.invalid_pattern", parsed.Error.Code);
    }
}

public sealed class RouteMatcherTests
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 21, 0, 0, 0, TimeSpan.Zero);

    private static CompiledRule Rule(string name, string method, string path, int priority = 0, int minutes = 0, Dictionary<string, string>? headers = null, Dictionary<string, string>? query = null) =>
        new(Guid.NewGuid(), name, method, RoutePattern.Parse(path).Value, new MockConditions(headers ?? [], query ?? []),
            new MockResponse("200", [], [], BodyEncodings.Text, null), 0, priority, T0.AddMinutes(minutes));

    private static string? Pick(string method, string path, IEnumerable<CompiledRule> rules, Dictionary<string, string[]>? headers = null, Dictionary<string, string[]>? query = null) =>
        RouteMatcher.Match(rules, new IncomingRequest(method, RoutePattern.SplitPath(path), headers ?? new(StringComparer.OrdinalIgnoreCase), query ?? []))?.Rule.Name;

    [Fact]
    public void Literal_beats_parameter() =>
        Assert.Equal("literal", Pick("GET", "/orders/special", [Rule("param", "GET", "/orders/{id}"), Rule("literal", "GET", "/orders/special")]));

    [Fact]
    public void Parameter_beats_wildcard() =>
        Assert.Equal("param", Pick("GET", "/orders/1", [Rule("wild", "GET", "/orders/*"), Rule("param", "GET", "/orders/{id}")]));

    [Fact]
    public void More_literals_beat_wildcard() =>
        Assert.Equal("deep", Pick("GET", "/a/b/c", [Rule("wild", "GET", "/a/*"), Rule("deep", "GET", "/a/b/*")]));

    [Fact]
    public void Conditions_beat_no_conditions()
    {
        var plain = Rule("plain", "POST", "/charges");
        var declined = Rule("declined", "POST", "/charges", headers: new() { ["X-Scenario"] = "declined" });
        var headers = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase) { ["x-scenario"] = ["declined"] };

        Assert.Equal("declined", Pick("POST", "/charges", [plain, declined], headers));
        Assert.Equal("plain", Pick("POST", "/charges", [plain, declined]));
    }

    [Fact]
    public void Query_condition_compares_first_value()
    {
        var rule = Rule("paged", "GET", "/items", query: new() { ["page"] = "2" });

        Assert.Equal("paged", Pick("GET", "/items", [rule], query: new() { ["page"] = ["2", "3"] }));
        Assert.Null(Pick("GET", "/items", [rule], query: new() { ["page"] = ["3", "2"] }));
    }

    [Fact]
    public void Specific_method_beats_any() =>
        Assert.Equal("get", Pick("GET", "/x", [Rule("any", "ANY", "/x"), Rule("get", "GET", "/x")]));

    [Fact]
    public void Any_covers_other_methods_but_get_does_not_cover_head()
    {
        Assert.Equal("any", Pick("DELETE", "/x", [Rule("any", "ANY", "/x")]));
        Assert.Null(Pick("HEAD", "/x", [Rule("get", "GET", "/x")]));
    }

    [Fact]
    public void Lower_priority_then_older_wins()
    {
        Assert.Equal("first", Pick("GET", "/x", [Rule("second", "GET", "/x", priority: 2), Rule("first", "GET", "/x", priority: 1)]));
        Assert.Equal("older", Pick("GET", "/x", [Rule("newer", "GET", "/x", minutes: 5), Rule("older", "GET", "/x", minutes: 1)]));
    }

    [Fact]
    public void Specificity_outranks_priority() =>
        Assert.Equal("literal", Pick("GET", "/orders/1", [Rule("param", "GET", "/orders/{id}", priority: -10), Rule("literal", "GET", "/orders/1", priority: 10)]));

    [Fact]
    public void Nothing_matches_returns_null() =>
        Assert.Null(Pick("GET", "/nothing", [Rule("x", "GET", "/x")]));

    [Fact]
    public void Disabled_rules_are_not_compiled()
    {
        var time = new FakeTimeProvider(T0);
        var definition = new MockRuleDefinition("off", Enabled: false, "GET", "/x", MockConditions.None, new MockResponse("200", [], [], BodyEncodings.Text, null), 0, 0);

        Assert.Null(CompiledRule.From(MockRule.Create(Guid.NewGuid(), definition, time).Value));
    }
}

public sealed class MockRuleTests
{
    [Fact]
    public void Rejects_forbidden_response_headers()
    {
        var response = new MockResponse("200", new(StringComparer.OrdinalIgnoreCase) { ["content-length"] = ["1"] }, [], BodyEncodings.Text, null);
        var rule = MockRule.Create(Guid.NewGuid(), new MockRuleDefinition("r", true, "GET", "/x", MockConditions.None, response, 0, 0), new FakeTimeProvider());

        Assert.Equal("mocks.forbidden_response_header", rule.Error.Code);
    }

    [Fact]
    public void Server_normalizes_name_and_gets_secure_token()
    {
        var server = MockServer.Create(Guid.NewGuid(), "  Pagamentos ", " staging ", new FakeTimeProvider());

        Assert.Equal("Pagamentos", server.Name);
        Assert.Equal("PAGAMENTOS", server.NormalizedName);
        Assert.Equal("staging", server.EnvironmentName);
        Assert.Equal(43, server.Token.Length);
    }
}

public sealed class ResponseRendererTests
{
    private static RenderedResponse Render(string status, string body, string path = "/orders/42", string pattern = "/orders/{id}", string encoding = BodyEncodings.Text, byte[]? rawBody = null, Dictionary<string, string>? variables = null)
    {
        var rule = new CompiledRule(Guid.NewGuid(), "r", "GET", RoutePattern.Parse(pattern).Value, MockConditions.None,
            new MockResponse(status, new(StringComparer.OrdinalIgnoreCase) { ["X-Echo"] = ["{{request.header.X-Id}}"] }, rawBody ?? Encoding.UTF8.GetBytes(body), encoding, "application/json"),
            0, 0, DateTimeOffset.UnixEpoch);
        var request = new CapturedRequest("GET", path, "?page=3", new(StringComparer.OrdinalIgnoreCase) { ["page"] = ["3", "4"] },
            new(StringComparer.OrdinalIgnoreCase) { ["X-Id"] = ["abc"] }, "127.0.0.1", "text/plain", Encoding.UTF8.GetBytes("hello"),
            new EventMetadata("HTTP/1.1", "http", "localhost", null));
        var match = new RuleMatch(rule, rule.Pattern.Match(RoutePattern.SplitPath(path))!);
        return ResponseRenderer.Render(match, request, variables ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));
    }

    [Fact]
    public void Substitutes_request_values_and_variables()
    {
        var rendered = Render("200", "{{request.method}} {{request.path}} {{request.path.id}} {{request.query.page}} {{request.body}} {{baseUrl}}",
            variables: new(StringComparer.OrdinalIgnoreCase) { ["baseUrl"] = "https://api" });

        Assert.Equal("GET /orders/42 42 3 hello https://api", Encoding.UTF8.GetString(rendered.Body));
        Assert.Equal(["abc"], rendered.Headers["X-Echo"]);
        Assert.Empty(rendered.MissingVariables);
    }

    [Fact]
    public void Wildcard_value_is_available() =>
        Assert.Equal("a/b.txt", Encoding.UTF8.GetString(Render("200", "{{request.path.*}}", "/files/a/b.txt", "/files/*").Body));

    [Fact]
    public void Missing_placeholders_stay_literal_and_are_reported()
    {
        var rendered = Render("200", "{{nope}} {{request.query.none}}");

        Assert.Equal("{{nope}} {{request.query.none}}", Encoding.UTF8.GetString(rendered.Body));
        Assert.Equal(["nope", "request.query.none"], rendered.MissingVariables);
    }

    [Theory]
    [InlineData("{{request.query.page}}0", 30, null)]
    [InlineData("201", 201, null)]
    [InlineData("abc", 500, "invalid status")]
    [InlineData("99", 500, "invalid status")]
    [InlineData("600", 500, "invalid status")]
    public void Status_comes_from_template_with_fallback(string template, int expected, string? note)
    {
        var rendered = Render(template, "x");

        Assert.Equal(expected is >= 100 and <= 599 ? expected : 500, rendered.Status);
        if (note is not null)
        {
            Assert.Contains(rendered.Notes, n => n.Contains(note, StringComparison.Ordinal));
        }
    }

    [Fact]
    public void Base64_body_is_sent_untouched()
    {
        byte[] raw = [0, 1, .. "{{request.method}}"u8.ToArray()];

        Assert.Equal(raw, Render("200", string.Empty, encoding: BodyEncodings.Base64, rawBody: raw).Body);
    }

    [Theory]
    [InlineData("204")]
    [InlineData("304")]
    public void No_body_statuses_drop_the_body(string status)
    {
        var rendered = Render(status, "content");

        Assert.Empty(rendered.Body);
        Assert.Contains(rendered.Notes, n => n.Contains("body omitted", StringComparison.Ordinal));
    }
}
