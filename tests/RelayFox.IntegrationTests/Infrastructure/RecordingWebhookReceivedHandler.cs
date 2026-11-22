using System.Collections.Concurrent;
using RelayFox.Api.Modules.Requests.Contracts;
using RelayFox.Api.Modules.Webhooks.Contracts;
using RelayFox.Api.Shared.Messaging;

namespace RelayFox.IntegrationTests.Infrastructure;

public sealed class RecordingWebhookReceivedHandler : IIntegrationEventHandler<WebhookReceived>
{
    public ConcurrentQueue<WebhookReceived> Received { get; } = new();

    public Task HandleAsync(WebhookReceived integrationEvent, CancellationToken cancellationToken)
    {
        Received.Enqueue(integrationEvent);
        return Task.CompletedTask;
    }
}

public sealed class RecordingRequestExecutedHandler : IIntegrationEventHandler<RequestExecuted>
{
    public ConcurrentQueue<RequestExecuted> Received { get; } = new();

    public Task HandleAsync(RequestExecuted integrationEvent, CancellationToken cancellationToken)
    {
        Received.Enqueue(integrationEvent);
        return Task.CompletedTask;
    }
}

public sealed class RecordingHandler<TEvent> : IIntegrationEventHandler<TEvent>
{
    public ConcurrentQueue<TEvent> Received { get; } = new();

    public Task HandleAsync(TEvent integrationEvent, CancellationToken cancellationToken)
    {
        Received.Enqueue(integrationEvent);
        return Task.CompletedTask;
    }
}
