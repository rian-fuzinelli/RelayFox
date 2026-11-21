using System.Net;
using System.Net.Http.Json;
using RelayFox.Api.Modules.Workspaces.Features;
using RelayFox.Api.Shared.Security;
using RelayFox.IntegrationTests.Infrastructure;

namespace RelayFox.IntegrationTests.Workspaces;

public sealed class WorkspaceTests(RelayFoxApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Create_returns_201_with_location_and_token()
    {
        var response = await _client.PostAsync("/api/workspaces", content: null, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var workspace = (await response.Content.ReadFromJsonAsync<CreateWorkspaceResponse>(TestContext.Current.CancellationToken))!;
        Assert.True(SecureToken.IsValid(workspace.Token));
        Assert.Equal($"/api/workspaces/{workspace.Token}", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Get_returns_workspace_with_zero_counts()
    {
        var created = await _client.CreateWorkspaceAsync();

        var workspace = await _client.GetFromJsonAsync<GetWorkspaceResponse>($"/api/workspaces/{created.Token}", TestContext.Current.CancellationToken);

        Assert.Equal(created.Token, workspace!.Token);
        Assert.Equal(0, workspace.SavedRequestCount);
        Assert.Equal(0, workspace.ExecutionCount);
    }

    [Theory]
    [InlineData("not-a-token")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public async Task Unknown_or_malformed_token_returns_not_found(string token)
    {
        var response = await _client.GetAsync($"/api/workspaces/{token}", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
