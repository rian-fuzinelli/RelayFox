using Microsoft.Extensions.DependencyInjection;
using RelayFox.Api.Shared.Messaging;

namespace RelayFox.UnitTests.Shared;

public sealed class InProcessEventPublisherTests
{
    private sealed record SampleEvent(string Name);

    private sealed class RecordingHandler : IIntegrationEventHandler<SampleEvent>
    {
        public List<SampleEvent> Received { get; } = [];

        public Task HandleAsync(SampleEvent integrationEvent, CancellationToken cancellationToken)
        {
            Received.Add(integrationEvent);
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task Publish_dispatches_to_every_registered_handler()
    {
        var first = new RecordingHandler();
        var second = new RecordingHandler();
        var provider = new ServiceCollection()
            .AddSingleton<IIntegrationEventHandler<SampleEvent>>(first)
            .AddSingleton<IIntegrationEventHandler<SampleEvent>>(second)
            .BuildServiceProvider();
        var publisher = new InProcessEventPublisher(provider);

        await publisher.PublishAsync(new SampleEvent("captured"), TestContext.Current.CancellationToken);

        Assert.Single(first.Received);
        Assert.Single(second.Received);
    }

    [Fact]
    public async Task Publish_without_handlers_completes()
    {
        var publisher = new InProcessEventPublisher(new ServiceCollection().BuildServiceProvider());

        await publisher.PublishAsync(new SampleEvent("none"), TestContext.Current.CancellationToken);
    }
}
