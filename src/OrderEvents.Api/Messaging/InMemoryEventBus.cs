using OrderEvents.Api.Events;

namespace OrderEvents.Api.Messaging;

// Used only in the "Testing" environment, in place of a real broker connection - records what
// would have been published so a test can assert on it, without needing RabbitMQ running.
public class InMemoryEventBus : IEventBus
{
    private readonly List<OrderPlacedEvent> _published = [];

    public IReadOnlyList<OrderPlacedEvent> PublishedEvents => _published;

    public Task PublishOrderPlacedAsync(OrderPlacedEvent evt, CancellationToken cancellationToken = default)
    {
        _published.Add(evt);
        return Task.CompletedTask;
    }
}
