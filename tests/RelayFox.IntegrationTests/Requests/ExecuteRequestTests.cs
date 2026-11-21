using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using RelayFox.Api.Modules.Requests.Domain;
using RelayFox.Api.Modules.Requests.Features.ExecuteRequest;
using RelayFox.Api.Shared.Http;
using RelayFox.IntegrationTests.Infrastructure;

namespace RelayFox.IntegrationTests.Requests;

public sealed class ExecuteRequestTests(RelayFoxApiFactory factory, TargetServer target)
{
    private readonly HttpClient _client = factory.CreateClient();

    [Theory]
    [InlineData("GET")]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("PATCH")]
    [InlineData("DELETE")]
    [InlineData("OPTIONS")]
    public async Task Every_method_reaches_the_destination(string method)
    {
        var workspace = await _client.CreateWorkspaceAsync();

        var execution = await _client.ExecuteAsync(workspace.Token, ApiClientExtensions.Get(target.Url("/echo")) with { Method = method });

        Assert.Equal("success", execution.Outcome);
        Assert.Equal(method, Echo(execution).Method);
    }

    [Fact]
    public async Task Head_returns_empty_body()
    {
        var workspace = await _client.CreateWorkspaceAsync();

        var execution = await _client.ExecuteAsync(workspace.Token, ApiClientExtensions.Get(target.Url("/echo")) with { Method = "HEAD" });

        Assert.Equal(200, execution.Response!.StatusCode);
        Assert.Equal(BodyFormat.Empty, execution.Response.BodyFormat);
    }

    [Fact]
    public async Task Headers_query_and_text_body_are_sent_faithfully()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        var definition = new RequestDefinition(
            "POST",
            target.Url("/echo/orders?source=lab"),
            Headers: new() { ["X-Tag"] = ["a", "b"], ["Authorization"] = ["Bearer secret"] },
            Query: new() { ["page"] = ["2"] },
            Body: "{\"sku\":\"A1\"}",
            BodyEncoding: null,
            ContentType: "application/json",
            FollowRedirects: null,
            TimeoutMs: null);

        var execution = await _client.ExecuteAsync(workspace.Token, definition);

        var echo = Echo(execution);
        Assert.Equal("/echo/orders", echo.Path);
        Assert.Equal("?source=lab&page=2", echo.Query);
        Assert.Equal("a, b", string.Join(", ", echo.Headers["X-Tag"]));
        Assert.Equal(["Bearer secret"], echo.Headers["Authorization"]);
        Assert.Equal("application/json", echo.ContentType);
        Assert.Equal("{\"sku\":\"A1\"}", Encoding.UTF8.GetString(Convert.FromBase64String(echo.BodyBase64)));
        Assert.Equal([SensitiveHeaderMasker.MaskedValue], execution.Request.Headers["Authorization"]);
        Assert.Equal(BodyFormat.Json, execution.Request.BodyFormat);
        Assert.Equal(BodyFormat.Json, execution.Response!.BodyFormat);
    }

    [Fact]
    public async Task Binary_body_in_base64_is_sent_byte_for_byte()
    {
        var workspace = await _client.CreateWorkspaceAsync();
        byte[] payload = [0x00, 0xFF, 0x10, 0x80];
        var definition = ApiClientExtensions.Get(target.Url("/echo")) with
        {
            Method = "PUT",
            Body = Convert.ToBase64String(payload),
            BodyEncoding = "base64",
            ContentType = "application/octet-stream",
        };

        var execution = await _client.ExecuteAsync(workspace.Token, definition);

        Assert.Equal(payload, Convert.FromBase64String(Echo(execution).BodyBase64));
        Assert.Equal(BodyFormat.Binary, execution.Request.BodyFormat);
    }

    [Theory]
    [InlineData(200)]
    [InlineData(204)]
    [InlineData(404)]
    [InlineData(500)]
    [InlineData(503)]
    public async Task Any_destination_status_is_a_successful_execution(int status)
    {
        var workspace = await _client.CreateWorkspaceAsync();

        var execution = await _client.ExecuteAsync(workspace.Token, ApiClientExtensions.Get(target.Url($"/status/{status}")));

        Assert.Equal("success", execution.Outcome);
        Assert.Equal(status, execution.Response!.StatusCode);
        Assert.Null(execution.ErrorMessage);
    }

    [Fact]
    public async Task Gzip_response_is_decompressed_and_encoding_recorded()
    {
        var workspace = await _client.CreateWorkspaceAsync();

        var execution = await _client.ExecuteAsync(workspace.Token, ApiClientExtensions.Get(target.Url("/gzip")));

        Assert.Equal("hello gzip", execution.Response!.Body);
        Assert.Equal("gzip", execution.Response.ContentEncoding);
        Assert.Equal(10, execution.Response.SizeBytes);
    }

    [Fact]
    public async Task Unknown_workspace_returns_not_found()
    {
        var response = await _client.PostAsJsonAsync(
            $"/api/workspaces/{Api.Shared.Security.SecureToken.New()}/executions",
            ApiClientExtensions.Get(target.Url("/echo")),
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Invalid_definition_returns_bad_request()
    {
        var workspace = await _client.CreateWorkspaceAsync();

        var response = await _client.PostAsJsonAsync(
            $"/api/workspaces/{workspace.Token}/executions",
            ApiClientExtensions.Get("file:///etc/passwd"),
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static EchoResponse Echo(Api.Modules.Requests.Features.ExecutionDetailResponse execution) =>
        JsonSerializer.Deserialize<EchoResponse>(Convert.FromBase64String(execution.Response!.BodyBase64), TestJson.Options)!;
}
