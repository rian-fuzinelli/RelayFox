using System.Text;
using RelayFox.Api.Modules.Environments.Contracts;
using RelayFox.Api.Modules.Requests.Domain;
using RelayFox.Api.Modules.Requests.Templating;

namespace RelayFox.UnitTests.Requests;

public sealed class RequestTemplateResolverTests
{
    private static readonly VariableScope Scope = new("staging", new Dictionary<string, ScopedVariable>(StringComparer.OrdinalIgnoreCase)
    {
        ["baseUrl"] = new("https://api.staging", Secret: false),
        ["token"] = new("t0k3n", Secret: true),
        ["tenant"] = new("acme", Secret: false),
        ["headerName"] = new("X-Tenant", Secret: false),
    });

    private static HttpRequestSpec Spec(string body = "{\"tenant\":\"{{tenant}}\",\"key\":\"{{token}}\"}", string encoding = HttpRequestSpec.TextEncoding) => new(
        "POST",
        "{{baseUrl}}/orders/{{tenant}}",
        new() { ["Authorization"] = ["Bearer {{token}}"], ["{{headerName}}"] = ["{{tenant}}"] },
        new() { ["t"] = ["{{tenant}}"] },
        Encoding.UTF8.GetBytes(body),
        "application/json",
        FollowRedirects: true,
        TimeoutMs: null,
        encoding);

    [Fact]
    public void Resolves_url_headers_query_and_text_body()
    {
        var resolved = RequestTemplateResolver.Resolve(Spec(), Scope);

        Assert.Empty(resolved.Missing);
        Assert.True(resolved.HadPlaceholders);
        Assert.Equal("https://api.staging/orders/acme", resolved.Real.Url);
        Assert.Equal(["Bearer t0k3n"], resolved.Real.Headers["Authorization"]);
        Assert.Equal(["acme"], resolved.Real.Headers["X-Tenant"]);
        Assert.Equal(["acme"], resolved.Real.Query["t"]);
        Assert.Equal("{\"tenant\":\"acme\",\"key\":\"t0k3n\"}", Encoding.UTF8.GetString(resolved.Real.Body));
        Assert.Equal(["baseUrl", "headerName", "tenant", "token"], resolved.Used.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Masked_copy_hides_only_secret_substitutions()
    {
        var resolved = RequestTemplateResolver.Resolve(Spec(), Scope);

        Assert.Equal(["Bearer ***"], resolved.Masked.Headers["Authorization"]);
        Assert.Equal("{\"tenant\":\"acme\",\"key\":\"***\"}", Encoding.UTF8.GetString(resolved.Masked.Body));
        Assert.Equal("https://api.staging/orders/acme", resolved.Masked.Url);
    }

    [Fact]
    public void Base64_body_is_not_substituted()
    {
        var resolved = RequestTemplateResolver.Resolve(Spec(encoding: HttpRequestSpec.Base64Encoding), Scope);

        Assert.Equal("{\"tenant\":\"{{tenant}}\",\"key\":\"{{token}}\"}", Encoding.UTF8.GetString(resolved.Real.Body));
    }

    [Fact]
    public void Missing_variables_are_collected_across_all_parts()
    {
        var spec = Spec("{{bodyVar}}") with { Url = "{{baseUrl}}/{{pathVar}}", Query = new() { ["{{queryKey}}"] = ["1"] } };

        var resolved = RequestTemplateResolver.Resolve(spec, Scope);

        Assert.Equal(["bodyVar", "pathVar", "queryKey"], resolved.Missing.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Spec_without_placeholders_is_returned_unchanged()
    {
        var spec = Spec("plain") with { Url = "https://example.com/", Headers = [], Query = [] };

        var resolved = RequestTemplateResolver.Resolve(spec, VariableScope.Empty);

        Assert.False(resolved.HadPlaceholders);
        Assert.Equal(spec.Url, resolved.Real.Url);
        Assert.Equal(spec.Body, resolved.Real.Body);
    }
}
