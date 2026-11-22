using System.Net;
using System.Net.Http.Json;
using RelayFox.Api.Modules.Mocks.Features;
using RelayFox.Api.Shared.Pagination;
using RelayFox.IntegrationTests.Infrastructure;

namespace RelayFox.IntegrationTests.Mocks;

public static class MocksClient
{
    public static async Task<MockServerResponse> CreateMockAsync(this HttpClient client, string workspaceToken, string name = "Pagamentos", string? environment = null)
    {
        var response = await client.PostAsJsonAsync($"/api/workspaces/{workspaceToken}/mocks", new MockServerBody(name, environment), TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<MockServerResponse>(TestJson.Options, TestContext.Current.CancellationToken))!;
    }

    public static RuleBody Rule(
        string method,
        string path,
        string status = "200",
        string? body = null,
        string name = "rule",
        int priority = 0,
        int delayMs = 0,
        Dictionary<string, string>? headerConditions = null,
        Dictionary<string, string[]>? headers = null,
        bool enabled = true,
        string? encoding = null,
        string? contentType = "application/json") =>
        new(name, enabled, method, path, new ConditionsDto(headerConditions, null), new RuleResponseDto(status, headers, body, encoding, contentType), delayMs, priority);

    public static async Task<RuleResponse> AddRuleAsync(this HttpClient client, string workspaceToken, Guid mockId, RuleBody rule)
    {
        var response = await client.PostAsJsonAsync($"/api/workspaces/{workspaceToken}/mocks/{mockId}/rules", rule, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<RuleResponse>(TestJson.Options, TestContext.Current.CancellationToken))!;
    }

    public static string MockPath(this MockServerResponse mock, string path = "") => $"/mock/{mock.Token}{path}";

    public static async Task<Page<CallSummary>> CallsAsync(this HttpClient client, string workspaceToken, Guid mockId, string query = "") =>
        (await client.GetFromJsonAsync<Page<CallSummary>>($"/api/workspaces/{workspaceToken}/mocks/{mockId}/calls{query}", TestJson.Options, TestContext.Current.CancellationToken))!;

    public static async Task<CallDetail> CallAsync(this HttpClient client, string workspaceToken, Guid mockId, Guid callId) =>
        (await client.GetFromJsonAsync<CallDetail>($"/api/workspaces/{workspaceToken}/mocks/{mockId}/calls/{callId}", TestJson.Options, TestContext.Current.CancellationToken))!;
}
