using System.Net;
using System.Net.Http.Json;
using RelayFox.Api.Modules.Environments.Contracts;
using RelayFox.Api.Modules.Environments.Features;
using RelayFox.IntegrationTests.Infrastructure;

namespace RelayFox.IntegrationTests.Environments;

public sealed class EnvironmentManagementTests(RelayFoxApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Globals_start_empty_and_are_replaced_with_masked_secrets()
    {
        var workspace = await _client.CreateWorkspaceAsync();

        var empty = await _client.GetFromJsonAsync<VariablesResponse>($"/api/workspaces/{workspace.Token}/variables", TestContext.Current.CancellationToken);
        var replaced = await _client.PutVariablesAsync(workspace.Token, [new("baseUrl", "https://api.dev", false), new("token", "plain", true)]);

        Assert.Empty(empty!.Variables);
        Assert.Null(empty.UpdatedAt);
        Assert.Equal([new VariableDto("baseUrl", "https://api.dev", false), new VariableDto("token", "***", true)], replaced.Variables);
    }

    [Fact]
    public async Task Environment_crud_round_trip()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var cancellationToken = TestContext.Current.CancellationToken;

        var staging = await _client.CreateEnvironmentAsync(workspace.Token, "staging", [new("baseUrl", "https://api.staging", false)]);
        await _client.CreateEnvironmentAsync(workspace.Token, "Dev", []);
        var list = await _client.GetFromJsonAsync<EnvironmentList>($"/api/workspaces/{workspace.Token}/environments", cancellationToken);
        var update = await _client.PutAsJsonAsync(
            $"/api/workspaces/{workspace.Token}/environments/{staging.Id}",
            new EnvironmentBody("Staging-EU", [new("baseUrl", "https://eu.api", false), new("region", "eu", false)]),
            cancellationToken);
        var updated = (await update.Content.ReadFromJsonAsync<EnvironmentResponse>(cancellationToken))!;
        var delete = await _client.DeleteAsync($"/api/workspaces/{workspace.Token}/environments/{staging.Id}", cancellationToken);
        var afterDelete = await _client.GetAsync($"/api/workspaces/{workspace.Token}/environments/{staging.Id}", cancellationToken);

        Assert.Equal(["Dev", "staging"], list!.Items.Select(i => i.Name));
        Assert.Equal(1, list.Items.Single(i => i.Name == "staging").VariableCount);
        Assert.Equal("Staging-EU", updated.Name);
        Assert.Equal(2, updated.Variables.Count);
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, afterDelete.StatusCode);
    }

    [Theory]
    [InlineData("prod", "prod")]
    [InlineData("prod", "PROD")]
    [InlineData("prod", " Prod ")]
    public async Task Duplicate_names_conflict_ignoring_case(string first, string second)
    {
        var workspace = await _client.CreateWorkspaceAsync();
        await _client.CreateEnvironmentAsync(workspace.Token, first, []);

        var response = await _client.PostAsJsonAsync($"/api/workspaces/{workspace.Token}/environments", new EnvironmentBody(second, null), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Renaming_onto_existing_name_conflicts()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        await _client.CreateEnvironmentAsync(workspace.Token, "prod", []);
        var dev = await _client.CreateEnvironmentAsync(workspace.Token, "dev", []);

        var response = await _client.PutAsJsonAsync($"/api/workspaces/{workspace.Token}/environments/{dev.Id}", new EnvironmentBody("Prod", null), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Secret_is_kept_when_value_is_null_and_required_when_new()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        await _client.PutVariablesAsync(workspace.Token, [new("token", "first", true)]);

        var kept = await _client.PutVariablesAsync(workspace.Token, [new("token", null, true), new("other", "x", false)]);
        var newSecretWithoutValue = await _client.PutAsJsonAsync(
            $"/api/workspaces/{workspace.Token}/variables",
            new ReplaceVariablesBody([new("brandNew", null, true)]),
            TestContext.Current.CancellationToken);

        Assert.Equal(new VariableDto("token", "***", true), kept.Variables[0]);
        Assert.Equal(HttpStatusCode.BadRequest, newSecretWithoutValue.StatusCode);
    }

    [Fact]
    public async Task Invalid_variables_return_bad_request()
    {
        var workspace = await _client.CreateWorkspaceAsync();

        var response = await _client.PutAsJsonAsync(
            $"/api/workspaces/{workspace.Token}/variables",
            new ReplaceVariablesBody([new("bad name", "x", false)]),
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Environment_of_another_workspace_is_not_found()
    {
        var owner = await _client.CreateWorkspaceAsync();
        var other = await _client.CreateWorkspaceAsync();
        var environment = await _client.CreateEnvironmentAsync(owner.Token, "private", []);

        var get = await _client.GetAsync($"/api/workspaces/{other.Token}/environments/{environment.Id}", TestContext.Current.CancellationToken);
        var delete = await _client.DeleteAsync($"/api/workspaces/{other.Token}/environments/{environment.Id}", TestContext.Current.CancellationToken);
        var list = await _client.GetFromJsonAsync<EnvironmentList>($"/api/workspaces/{other.Token}/environments", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
        Assert.Empty(list!.Items);
    }
}
