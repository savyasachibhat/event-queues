using OrderEvents.Api.Events;

namespace OrderEvents.Api.Messaging;

public interface IEventBus
{
    Task PublishOrderPlacedAsync(OrderPlacedEvent evt, CancellationToken cancellationToken = default);
}
