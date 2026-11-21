using RelayFox.Api.Modules.Environments.Contracts;
using RelayFox.Api.Modules.Requests.Domain;
using RelayFox.Api.Modules.Requests.Templating;

namespace RelayFox.UnitTests.Requests;

public sealed class ExecutionRedactorTests
{
    private static ExecutionRedactor Redactor(string url, params (string Name, string Value, bool Secret)[] variables)
    {
        var scope = new VariableScope(null, variables.ToDictionary(v => v.Name, v => new ScopedVariable(v.Value, v.Secret), StringComparer.OrdinalIgnoreCase));
        var spec = new HttpRequestSpec("GET", url, [], [], [], null, FollowRedirects: true, TimeoutMs: null);
        return new ExecutionRedactor(RequestTemplateResolver.Resolve(spec, scope));
    }

    [Fact]
    public void Final_url_equal_to_resolved_url_is_masked_by_origin()
    {
        var redactor = Redactor("https://api.example.com/x?k={{key}}&p=1", ("key", "1", true));

        Assert.Equal("https://api.example.com/x?k=***&p=1", redactor.Redact("https://api.example.com/x?k=1&p=1"));
    }

    [Fact]
    public void Secret_values_in_other_urls_and_messages_are_replaced_including_escaped_form()
    {
        var redactor = Redactor("https://api.example.com/{{key}}", ("key", "s3cr et/value", true));

        Assert.Equal("https://other.example.com/next?t=***", redactor.Redact("https://other.example.com/next?t=s3cr%20et%2Fvalue"));
        Assert.Equal("failed for *** at host", redactor.Redact("failed for s3cr et/value at host"));
    }

    [Fact]
    public void Short_secrets_are_not_replaced_outside_resolved_url()
    {
        var redactor = Redactor("https://api.example.com/{{pin}}", ("pin", "1", true));

        Assert.Equal("http://127.0.0.1:8080/redirected", redactor.Redact("http://127.0.0.1:8080/redirected"));
    }

    [Fact]
    public void Non_secret_values_are_untouched()
    {
        var redactor = Redactor("https://api.example.com/{{tenant}}", ("tenant", "acme-corp", false));

        Assert.Equal("https://elsewhere/acme-corp", redactor.Redact("https://elsewhere/acme-corp"));
    }
}
