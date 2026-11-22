using RelayFox.Api.Modules.Environments.Contracts;
using RelayFox.Api.Modules.Environments.Features;

namespace RelayFox.UnitTests.Environments;

public sealed class VariableValidatorTests
{
    private readonly ReplaceVariablesBodyValidator _variables = new();
    private readonly EnvironmentBodyValidator _environment = new();

    [Fact]
    public void Valid_variables_pass()
    {
        var body = new ReplaceVariablesBody([new("baseUrl", "https://x", false), new("api.key", null, true), new("_t-1", "", false)]);

        Assert.True(_variables.Validate(body).IsValid);
    }

    [Theory]
    [InlineData("1abc")]
    [InlineData("has space")]
    [InlineData("")]
    [InlineData("{{x}}")]
    public void Invalid_names_fail(string name)
    {
        Assert.False(_variables.Validate(new ReplaceVariablesBody([new(name, "v", false)])).IsValid);
    }

    [Fact]
    public void Duplicate_names_ignoring_case_fail()
    {
        Assert.False(_variables.Validate(new ReplaceVariablesBody([new("token", "a", false), new("TOKEN", "b", false)])).IsValid);
    }

    [Fact]
    public void Non_secret_without_value_fails()
    {
        Assert.False(_variables.Validate(new ReplaceVariablesBody([new("x", null, false)])).IsValid);
    }

    [Fact]
    public void Value_above_16kb_fails()
    {
        Assert.False(_variables.Validate(new ReplaceVariablesBody([new("x", new string('a', 16 * 1024 + 1), false)])).IsValid);
    }

    [Fact]
    public void More_than_500_variables_fail()
    {
        var many = Enumerable.Range(0, 501).Select(i => new VariableDto($"v{i}", "x", false)).ToList();

        Assert.False(_variables.Validate(new ReplaceVariablesBody(many)).IsValid);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Environment_needs_a_name(string name)
    {
        Assert.False(_environment.Validate(new EnvironmentBody(name, null)).IsValid);
    }

    [Fact]
    public void Environment_name_above_100_characters_fails()
    {
        Assert.False(_environment.Validate(new EnvironmentBody(new string('e', 101), null)).IsValid);
    }
}
