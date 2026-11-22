using System.Net;
using System.Net.Http.Json;
using RelayFox.Api.Modules.Environments.Contracts;
using RelayFox.Api.Modules.Environments.Features;
using RelayFox.Api.Modules.Requests.Features;
using RelayFox.Api.Modules.Requests.Features.ExecuteRequest;
using RelayFox.Api.Modules.Webhooks.Features.CaptureWebhook;
using RelayFox.Api.Modules.Webhooks.Features.CreateInbox;
using RelayFox.Api.Modules.Workspaces.Features;

namespace RelayFox.IntegrationTests.Infrastructure;

public static class ApiClientExtensions
{
    public static async Task<CreateInboxResponse> CreateInboxAsync(this HttpClient client, int? ttlMinutes = null)
    {
        var response = await client.PostAsJsonAsync("/api/inboxes", new CreateInboxRequest(ttlMinutes), TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<CreateInboxResponse>(TestContext.Current.CancellationToken))!;
    }

    public static async Task<Guid> CaptureAsync(this HttpClient client, HttpRequestMessage request)
    {
        var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<CaptureWebhookResponse>(TestContext.Current.CancellationToken))!.Id;
    }

    public static Task<Guid> CaptureAsync(this HttpClient client, string token, string path = "", HttpContent? content = null, HttpMethod? method = null) =>
        client.CaptureAsync(new HttpRequestMessage(method ?? HttpMethod.Post, $"/in/{token}{path}") { Content = content });

    public static async Task<CreateWorkspaceResponse> CreateWorkspaceAsync(this HttpClient client)
    {
        var response = await client.PostAsync("/api/workspaces", content: null, TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<CreateWorkspaceResponse>(TestContext.Current.CancellationToken))!;
    }

    public static async Task<ExecutionDetailResponse> ExecuteAsync(this HttpClient client, string workspaceToken, RequestDefinition definition)
    {
        var response = await client.PostAsJsonAsync($"/api/workspaces/{workspaceToken}/executions", definition, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ExecutionDetailResponse>(TestJson.Options, TestContext.Current.CancellationToken))!;
    }

    public static RequestDefinition Get(string url) =>
        new("GET", url, Headers: null, Query: null, Body: null, BodyEncoding: null, ContentType: null, FollowRedirects: null, TimeoutMs: null);

    public static async Task<VariablesResponse> PutVariablesAsync(this HttpClient client, string workspaceToken, IReadOnlyList<VariableDto> variables)
    {
        var response = await client.PutAsJsonAsync($"/api/workspaces/{workspaceToken}/variables", new ReplaceVariablesBody(variables), TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<VariablesResponse>(TestContext.Current.CancellationToken))!;
    }

    public static async Task<EnvironmentResponse> CreateEnvironmentAsync(this HttpClient client, string workspaceToken, string name, IReadOnlyList<VariableDto> variables)
    {
        var response = await client.PostAsJsonAsync($"/api/workspaces/{workspaceToken}/environments", new EnvironmentBody(name, variables), TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<EnvironmentResponse>(TestContext.Current.CancellationToken))!;
    }
}
