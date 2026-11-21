using Microsoft.Extensions.Time.Testing;
using RelayFox.Api.Modules.Environments.Contracts;
using RelayFox.Api.Modules.Environments.Domain;

namespace RelayFox.UnitTests.Environments;

public sealed class VariableSetTests
{
    private static readonly Func<string, string> Protect = plain => $"enc({plain})";

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 11, 21, 12, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Environment_has_normalized_name_and_global_has_none()
    {
        var environment = VariableSet.CreateEnvironment(Guid.CreateVersion7(), "Staging", _time);
        var global = VariableSet.CreateGlobal(Guid.CreateVersion7(), _time);

        Assert.Equal(VariableSetKind.Environment, environment.Kind);
        Assert.Equal("STAGING", environment.NormalizedName);
        Assert.Equal(VariableSetKind.Global, global.Kind);
        Assert.Null(global.Name);
    }

    [Fact]
    public void ReplaceVariables_protects_secrets_and_keeps_plain_values()
    {
        var set = VariableSet.CreateEnvironment(Guid.CreateVersion7(), "dev", _time);

        var result = set.ReplaceVariables([new("baseUrl", "https://dev", false), new("token", "abc", true)], Protect, _time);

        Assert.True(result.IsSuccess);
        Assert.Equal(new Variable("baseUrl", "https://dev", false), set.Variables[0]);
        Assert.Equal(new Variable("token", "enc(abc)", true), set.Variables[1]);
    }

    [Fact]
    public void Null_secret_value_keeps_previous_ciphertext()
    {
        var set = VariableSet.CreateEnvironment(Guid.CreateVersion7(), "dev", _time);
        set.ReplaceVariables([new("token", "abc", true)], Protect, _time);
        _time.Advance(TimeSpan.FromMinutes(1));

        var result = set.ReplaceVariables([new("TOKEN", null, true), new("extra", "x", false)], Protect, _time);

        Assert.True(result.IsSuccess);
        Assert.Equal(new Variable("TOKEN", "enc(abc)", true), set.Variables[0]);
        Assert.Equal(_time.GetUtcNow(), set.UpdatedAt);
    }

    [Fact]
    public void Null_secret_value_without_previous_secret_fails()
    {
        var set = VariableSet.CreateEnvironment(Guid.CreateVersion7(), "dev", _time);
        set.ReplaceVariables([new("token", "plain", false)], Protect, _time);

        var result = set.ReplaceVariables([new("token", null, true)], Protect, _time);

        Assert.Equal("environments.secret_value_required", result.Error.Code);
        Assert.Equal(new Variable("token", "plain", false), Assert.Single(set.Variables));
    }

    [Fact]
    public void Rename_updates_normalized_name()
    {
        var set = VariableSet.CreateEnvironment(Guid.CreateVersion7(), "dev", _time);

        set.Rename("Prod", _time);

        Assert.Equal("Prod", set.Name);
        Assert.Equal("PROD", set.NormalizedName);
    }

    [Fact]
    public void Unresolved_variables_error_carries_missing_names()
    {
        var error = EnvironmentErrors.UnresolvedVariables(["b", "a"]);

        Assert.Equal(new[] { "a", "b" }, error.Metadata!["missing"]);
    }

    [Fact]
    public void Collection_layer_is_owned_by_the_collection_and_has_no_name()
    {
        var collectionId = Guid.CreateVersion7();

        var set = VariableSet.CreateForCollection(Guid.CreateVersion7(), collectionId, _time);

        Assert.Equal(VariableSetKind.Collection, set.Kind);
        Assert.Equal(collectionId, set.OwnerId);
        Assert.Null(set.Name);
    }
}
