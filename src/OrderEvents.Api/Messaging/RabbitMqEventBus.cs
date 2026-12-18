using System.Text.Json;
using OrderEvents.Api.Events;
using RabbitMQ.Client;

namespace OrderEvents.Api.Messaging;

public class RabbitMqEventBus(RabbitMqConnectionProvider connectionProvider) : IEventBus
{
    public async Task PublishOrderPlacedAsync(OrderPlacedEvent evt, CancellationToken cancellationToken = default)
    {
        var connection = await connectionProvider.GetConnectionAsync(cancellationToken);
        using var channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);

        var body = JsonSerializer.SerializeToUtf8Bytes(evt);
        var properties = new BasicProperties { Persistent = true, ContentType = "application/json" };

        await channel.BasicPublishAsync(
            exchange: RabbitMqTopology.OrdersExchange,
            routingKey: RabbitMqTopology.OrderPlacedRoutingKey,
            mandatory: false,
            basicProperties: properties,
            body: body,
            cancellationToken: cancellationToken);
    }
}
