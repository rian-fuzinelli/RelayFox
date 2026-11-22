using RelayFox.Api.Shared.Templating;

namespace RelayFox.UnitTests.Shared;

public sealed class PlaceholderTemplateTests
{
    private static readonly Dictionary<string, TemplateValue> Variables = new(StringComparer.OrdinalIgnoreCase)
    {
        ["baseUrl"] = new("https://api.dev", Secret: false),
        ["token"] = new("abc123", Secret: true),
        ["pin"] = new("1", Secret: true),
        ["a"] = new("A", Secret: false),
        ["b"] = new("B", Secret: false),
        ["nested"] = new("{{token}}", Secret: false),
        ["empty"] = new(string.Empty, Secret: false),
        ["tenant.id"] = new("t-1", Secret: false),
        ["_x-y"] = new("xy", Secret: false),
    };

    private static TemplateRender Render(string template) =>
        PlaceholderTemplate.Parse(template).Render(name => Variables.GetValueOrDefault(name));

    [Theory]
    [InlineData("no placeholders", "no placeholders", "no placeholders")]
    [InlineData("{{baseUrl}}/orders", "https://api.dev/orders", "https://api.dev/orders")]
    [InlineData("{{ baseUrl }}/orders", "https://api.dev/orders", "https://api.dev/orders")]
    [InlineData("{{BASEURL}}", "https://api.dev", "https://api.dev")]
    [InlineData("Bearer {{token}}", "Bearer abc123", "Bearer ***")]
    [InlineData("{{a}}{{b}}", "AB", "AB")]
    [InlineData("{{a}}-{{a}}-{{a}}", "A-A-A", "A-A-A")]
    [InlineData("{{token}}:{{token}}", "abc123:abc123", "***:***")]
    [InlineData("v1 pin={{pin}} code=1", "v1 pin=1 code=1", "v1 pin=*** code=1")]
    [InlineData("{{nested}}", "{{token}}", "{{token}}")]
    [InlineData("[{{empty}}]", "[]", "[]")]
    [InlineData("{{tenant.id}}/{{_x-y}}", "t-1/xy", "t-1/xy")]
    [InlineData(@"\{{baseUrl}}", "{{baseUrl}}", "{{baseUrl}}")]
    [InlineData(@"\{{baseUrl}} and {{a}}", "{{baseUrl}} and A", "{{baseUrl}} and A")]
    [InlineData("{{}}", "{{}}", "{{}}")]
    [InlineData("{{ }}", "{{ }}", "{{ }}")]
    [InlineData("{{a b}}", "{{a b}}", "{{a b}}")]
    [InlineData("{{1abc}}", "{{1abc}}", "{{1abc}}")]
    [InlineData("{{a", "{{a", "{{a")]
    [InlineData("a}}", "a}}", "a}}")]
    [InlineData("{{{a}}}", "{A}", "{A}")]
    [InlineData("", "", "")]
    public void Renders_real_and_masked_output(string template, string expectedReal, string expectedMasked)
    {
        var render = Render(template);

        Assert.Equal(expectedReal, render.Real);
        Assert.Equal(expectedMasked, render.Masked);
        Assert.Empty(render.Missing);
    }

    [Fact]
    public void Missing_variables_are_reported_and_kept_literal()
    {
        var render = Render("{{baseUrl}}/{{tenant}}?k={{ apiKey }}&again={{tenant}}");

        Assert.Equal(["apiKey", "tenant"], render.Missing.Order());
        Assert.Equal(["baseUrl"], render.Used);
        Assert.Equal("https://api.dev/{{tenant}}?k={{ apiKey }}&again={{tenant}}", render.Real);
    }

    [Fact]
    public void Used_lists_each_variable_once()
    {
        var render = Render("{{a}}{{a}}{{token}}");

        Assert.Equal(["a", "token"], render.Used.Order());
    }

    [Fact]
    public void HasPlaceholders_ignores_escaped_and_invalid()
    {
        Assert.False(PlaceholderTemplate.Parse(@"\{{a}} {{}} {{a b}}").HasPlaceholders);
        Assert.True(PlaceholderTemplate.Parse("x {{a}}").HasPlaceholders);
    }

    [Fact]
    public void Parse_returns_cached_instance_for_same_text()
    {
        Assert.Same(PlaceholderTemplate.Parse("{{cache.me}}"), PlaceholderTemplate.Parse("{{cache.me}}"));
    }

    [Fact]
    public void Wildcard_suffix_is_a_placeholder_but_not_a_valid_variable_name()
    {
        var render = PlaceholderTemplate.Parse("[{{request.path.*}}] {{a.*b}}").Render(name => name == "request.path.*" ? new TemplateValue("a/b", Secret: false) : null);

        Assert.Equal("[a/b] {{a.*b}}", render.Real);
        Assert.DoesNotMatch(PlaceholderTemplate.VariableName(), "request.path.*");
    }
}
