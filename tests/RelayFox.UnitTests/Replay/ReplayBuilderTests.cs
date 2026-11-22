using System.Text;
using RelayFox.Api.Modules.Replay.Domain;
using RelayFox.Api.Modules.Requests.Contracts;
using RelayFox.Api.Modules.Webhooks.Contracts;

namespace RelayFox.UnitTests.Replay;

public sealed class ReplayBuilderTests
{
    private static CapturedEventSnapshot Event(byte[]? body = null, string path = "/stripe", string query = "?x=1") => new(
        Guid.NewGuid(),
        Guid.NewGuid(),
        "POST",
        path,
        query,
        new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["Host"] = ["relayfox.test"],
            ["Content-Length"] = ["10"],
            ["Content-Type"] = ["application/json"],
            ["X-Forwarded-For"] = ["1.2.3.4"],
            ["Proxy-Connection"] = ["keep"],
            ["Stripe-Signature"] = ["sig"],
            ["X-Template"] = ["{{notAVariable}}"],
        },
        "application/json",
        body ?? Encoding.UTF8.GetBytes("""{"a":"{{b}}"}"""));

    [Fact]
    public void Event_drops_transport_headers_and_keeps_application_ones()
    {
        var spec = ReplayBuilder.FromEvent(Event(), "https://dest/webhooks", preservePath: true, ReplayOverrides.None);

        Assert.Equal(["Stripe-Signature", "X-Template"], spec.Headers.Keys.Order(StringComparer.Ordinal));
        Assert.Equal("POST", spec.Method);
        Assert.Equal("application/json", spec.ContentType);
    }

    [Fact]
    public void Captured_values_are_escaped_so_they_are_not_templates()
    {
        var spec = ReplayBuilder.FromEvent(Event(), "https://dest", preservePath: true, ReplayOverrides.None);

        Assert.Equal([@"\{{notAVariable}}"], spec.Headers["X-Template"]);
        Assert.Equal(ReplaySpec.Text, spec.BodyEncoding);
        Assert.Equal("""{"a":"\{{b}}"}""", Encoding.UTF8.GetString(spec.Body));
    }

    [Theory]
    [InlineData("https://dest/webhooks", true, "/stripe", "?x=1", "https://dest/webhooks/stripe?x=1")]
    [InlineData("https://dest/webhooks/", true, "/", "", "https://dest/webhooks/")]
    [InlineData("https://dest/webhooks", false, "/stripe", "?x=1", "https://dest/webhooks?x=1")]
    [InlineData("https://dest/hook?k=v", true, "/a/b", "?x=1", "https://dest/hook/a/b?k=v&x=1")]
    public void Url_combines_target_path_and_query(string target, bool preserve, string path, string query, string expected) =>
        Assert.Equal(expected, ReplayBuilder.FromEvent(Event(path: path, query: query), target, preserve, ReplayOverrides.None).Url);

    [Fact]
    public void Edits_replace_remove_and_override()
    {
        var overrides = new ReplayOverrides(
            "PUT",
            null,
            new HeaderEdits(new() { ["x-template"] = ["{{token}}"], ["X-New"] = ["1"] }, ["stripe-signature"]),
            new() { ["page"] = ["2"] },
            "edited {{v}}",
            null,
            "text/plain");

        var spec = ReplayBuilder.FromEvent(Event(), "https://dest", preservePath: true, overrides);

        Assert.Equal("PUT", spec.Method);
        Assert.Equal("https://dest/stripe", spec.Url);
        Assert.Equal(["2"], spec.Query["page"]);
        Assert.False(spec.Headers.ContainsKey("Stripe-Signature"));
        Assert.Equal(["{{token}}"], spec.Headers["x-template"]);
        Assert.Equal("edited {{v}}", Encoding.UTF8.GetString(spec.Body));
        Assert.Equal("text/plain", spec.ContentType);
    }

    [Fact]
    public void Binary_body_is_sent_as_base64_untouched()
    {
        byte[] body = [0, 1, 2, 255];

        var spec = ReplayBuilder.FromEvent(Event(body), "https://dest", preservePath: false, ReplayOverrides.None);

        Assert.Equal(ReplaySpec.Base64, spec.BodyEncoding);
        Assert.Equal(body, spec.Body);
    }

    private static ExecutionSnapshot Execution(bool withTemplate)
    {
        var request = new ReplaySpec("GET", "https://api/orders", new(StringComparer.OrdinalIgnoreCase) { ["Authorization"] = ["***"], ["X-A"] = ["1"] }, [], [], ReplaySpec.Text, null, true, null);
        var template = withTemplate
            ? request with { Url = "{{baseUrl}}/orders", Headers = new(StringComparer.OrdinalIgnoreCase) { ["Authorization"] = ["Bearer {{token}}"] } }
            : null;
        return new ExecutionSnapshot(Guid.NewGuid(), request, template, "dev");
    }

    [Fact]
    public void Execution_uses_template_when_present()
    {
        var spec = ReplayBuilder.FromExecution(Execution(withTemplate: true), ReplayOverrides.None).Value;

        Assert.Equal("{{baseUrl}}/orders", spec.Url);
        Assert.Equal(["Bearer {{token}}"], spec.Headers["Authorization"]);
    }

    [Fact]
    public void Execution_without_template_rejects_masked_headers_unless_overridden()
    {
        var rejected = ReplayBuilder.FromExecution(Execution(withTemplate: false), ReplayOverrides.None);
        var accepted = ReplayBuilder.FromExecution(
            Execution(withTemplate: false),
            ReplayOverrides.None with { Headers = new HeaderEdits(new() { ["authorization"] = ["Bearer x"] }, null) });

        Assert.Equal("replay.masked_value", rejected.Error.Code);
        Assert.Equal(new[] { "Authorization" }, rejected.Error.Metadata!["headers"]);
        Assert.True(accepted.IsSuccess);
        Assert.Equal(["Bearer x"], accepted.Value.Headers["Authorization"]);
    }
}
