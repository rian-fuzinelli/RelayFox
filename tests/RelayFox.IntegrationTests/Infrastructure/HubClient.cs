using System.Threading.Channels;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using RelayFox.Api.Modules.Webhooks.Realtime;

namespace RelayFox.IntegrationTests.Infrastructure;

public sealed class HubClient : IAsyncDisposable
{
    private readonly Channel<EventSummaryDto> _received = Channel.CreateUnbounded<EventSummaryDto>();

    private HubClient(HubConnection connection)
    {
        Connection = connection;
        Connection.On<EventSummaryDto>(InboxHub.EventCapturedMethod, summary => _received.Writer.TryWrite(summary));
    }

    public HubConnection Connection { get; }

    public static async Task<HubClient> ConnectAsync(RelayFoxApiFactory factory)
    {
        var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(factory.Server.BaseAddress, InboxHub.Route), options =>
            {
                options.Transports = HttpTransportType.LongPolling;
                options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
            })
            .Build();
        await connection.StartAsync(TestContext.Current.CancellationToken);
        return new HubClient(connection);
    }

    public Task SubscribeAsync(string token) =>
        Connection.InvokeAsync("Subscribe", token, TestContext.Current.CancellationToken);

    public async Task<EventSummaryDto> WaitForEventAsync(Func<EventSummaryDto, bool> match, TimeSpan timeout)
    {
        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeoutSource.CancelAfter(timeout);
        await foreach (var summary in _received.Reader.ReadAllAsync(timeoutSource.Token))
        {
            if (match(summary))
            {
                return summary;
            }

            Seen.Add(summary);
        }

        throw new TimeoutException("No matching event was received.");
    }

    public List<EventSummaryDto> Seen { get; } = [];

    public ValueTask DisposeAsync() => Connection.DisposeAsync();
}
