using System.Net.Http.Json;
using System.Threading.Channels;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using RelayFox.Api.Modules.Timeline.Features;
using RelayFox.Api.Modules.Timeline.Realtime;
using RelayFox.Api.Shared.Pagination;
using RelayFox.IntegrationTests.Infrastructure;

namespace RelayFox.IntegrationTests.Timeline;

public static class TimelineClient
{
    public static async Task<Page<TimelineEntryDto>> TimelineAsync(this HttpClient client, string workspaceToken, string query = "") =>
        (await client.GetFromJsonAsync<Page<TimelineEntryDto>>($"/api/workspaces/{workspaceToken}/timeline{query}", TestJson.Options, TestContext.Current.CancellationToken))!;

    public static async Task<ChainResponse> ChainAsync(this HttpClient client, string workspaceToken, Guid entryId) =>
        (await client.GetFromJsonAsync<ChainResponse>($"/api/workspaces/{workspaceToken}/timeline/{entryId}/chain", TestJson.Options, TestContext.Current.CancellationToken))!;

    public static async Task LinkInboxAsync(this HttpClient client, string workspaceToken, string inboxToken) =>
        (await client.PutAsync($"/api/workspaces/{workspaceToken}/inboxes/{inboxToken}", content: null, TestContext.Current.CancellationToken)).EnsureSuccessStatusCode();
}

public sealed class TimelineHubClient : IAsyncDisposable
{
    private readonly Channel<TimelineEntryDto> _received = Channel.CreateUnbounded<TimelineEntryDto>();

    private TimelineHubClient(HubConnection connection)
    {
        Connection = connection;
        Connection.On<TimelineEntryDto>(TimelineHub.EntryAddedMethod, entry => _received.Writer.TryWrite(entry));
    }

    public HubConnection Connection { get; }

    public static async Task<TimelineHubClient> ConnectAsync(RelayFoxApiFactory factory, string? accessToken = null, bool anonymous = false)
    {
        var token = anonymous ? null : accessToken ?? factory.AccessToken;
        var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(factory.Server.BaseAddress, TimelineHub.Route), options =>
            {
                options.Transports = HttpTransportType.LongPolling;
                options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
                if (token is not null)
                {
                    options.AccessTokenProvider = () => Task.FromResult<string?>(token);
                }
            })
            .Build();
        await connection.StartAsync(TestContext.Current.CancellationToken);
        return new TimelineHubClient(connection);
    }

    public Task SubscribeAsync(string workspaceToken) =>
        Connection.InvokeAsync("Subscribe", workspaceToken, TestContext.Current.CancellationToken);

    public async Task<TimelineEntryDto?> WaitForAsync(Func<TimelineEntryDto, bool> match, TimeSpan timeout)
    {
        using var source = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        source.CancelAfter(timeout);
        try
        {
            await foreach (var entry in _received.Reader.ReadAllAsync(source.Token))
            {
                if (match(entry))
                {
                    return entry;
                }
            }
        }
        catch (OperationCanceledException) when (!TestContext.Current.CancellationToken.IsCancellationRequested)
        {
        }

        return null;
    }

    public async ValueTask DisposeAsync() => await Connection.DisposeAsync();
}
