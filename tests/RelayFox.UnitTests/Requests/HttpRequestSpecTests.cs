namespace RelayFox.UnitTests.Requests;

public sealed class HttpRequestSpecTests
{
    [Fact]
    public void BuildUri_keeps_url_without_extra_query()
    {
        var uri = RequestDomainBuilders.Spec("https://api.example.com/a?x=1").BuildUri();

        Assert.Equal("https://api.example.com/a?x=1", uri.AbsoluteUri);
    }

    [Fact]
    public void BuildUri_appends_query_preserving_repeated_keys()
    {
        var spec = RequestDomainBuilders.Spec(
            "https://api.example.com/a?x=1",
            query: new() { ["page"] = ["2"], ["tag"] = ["a b", "c"] });

        var uri = spec.BuildUri();

        Assert.Equal("https://api.example.com/a?x=1&page=2&tag=a%20b&tag=c", uri.AbsoluteUri);
    }

    [Fact]
    public void WithHeaders_returns_copy_and_keeps_original()
    {
        var spec = RequestDomainBuilders.Spec(headers: new() { ["A"] = ["1"] });

        var copy = spec.WithHeaders(new() { ["A"] = ["***"] });

        Assert.Equal(["1"], spec.Headers["A"]);
        Assert.Equal(["***"], copy.Headers["A"]);
    }
}
