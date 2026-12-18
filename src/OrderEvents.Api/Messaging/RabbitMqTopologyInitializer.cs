using RabbitMQ.Client;

namespace OrderEvents.Api.Messaging;

public static class RabbitMqTopologyInitializer
{
    public static async Task DeclareAsync(IConnection connection, CancellationToken cancellationToken = default)
    {
        using var channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);

        await channel.ExchangeDeclareAsync(RabbitMqTopology.OrdersExchange, ExchangeType.Topic, durable: true, cancellationToken: cancellationToken);
        await channel.ExchangeDeclareAsync(RabbitMqTopology.RetryExchange, ExchangeType.Direct, durable: true, cancellationToken: cancellationToken);

        // Inventory and notifications never simulate failure in this demo - no dead-lettering needed.
        await channel.QueueDeclareAsync(RabbitMqTopology.InventoryQueue, durable: true, exclusive: false, autoDelete: false, cancellationToken: cancellationToken);
        await channel.QueueBindAsync(RabbitMqTopology.InventoryQueue, RabbitMqTopology.OrdersExchange, RabbitMqTopology.OrderPlacedRoutingKey, cancellationToken: cancellationToken);

        await channel.QueueDeclareAsync(RabbitMqTopology.NotificationsQueue, durable: true, exclusive: false, autoDelete: false, cancellationToken: cancellationToken);
        await channel.QueueBindAsync(RabbitMqTopology.NotificationsQueue, RabbitMqTopology.OrdersExchange, RabbitMqTopology.OrderPlacedRoutingKey, cancellationToken: cancellationToken);

        // The payment queue: a transient failure gets nacked (without requeue), which - because
        // of these arguments - routes the message to the retry exchange instead of just dropping it.
        var paymentQueueArgs = new Dictionary<string, object?>
        {
            ["x-dead-letter-exchange"] = RabbitMqTopology.RetryExchange,
            ["x-dead-letter-routing-key"] = RabbitMqTopology.RetryRoutingKey,
        };
        await channel.QueueDeclareAsync(RabbitMqTopology.PaymentQueue, durable: true, exclusive: false, autoDelete: false, arguments: paymentQueueArgs, cancellationToken: cancellationToken);
        await channel.QueueBindAsync(RabbitMqTopology.PaymentQueue, RabbitMqTopology.OrdersExchange, RabbitMqTopology.OrderPlacedRoutingKey, cancellationToken: cancellationToken);

        // The retry "waiting room": nothing ever consumes from this queue directly. A message
        // just sits here until its TTL expires, then RabbitMQ dead-letters it again - this time
        // back to the original exchange, which redelivers it to orders.payment for another go.
        var retryQueueArgs = new Dictionary<string, object?>
        {
            ["x-message-ttl"] = RabbitMqTopology.RetryDelayMilliseconds,
            ["x-dead-letter-exchange"] = RabbitMqTopology.OrdersExchange,
            ["x-dead-letter-routing-key"] = RabbitMqTopology.OrderPlacedRoutingKey,
        };
        await channel.QueueDeclareAsync(RabbitMqTopology.PaymentRetryQueue, durable: true, exclusive: false, autoDelete: false, arguments: retryQueueArgs, cancellationToken: cancellationToken);
        await channel.QueueBindAsync(RabbitMqTopology.PaymentRetryQueue, RabbitMqTopology.RetryExchange, RabbitMqTopology.RetryRoutingKey, cancellationToken: cancellationToken);

        // The final parking lot - the payment consumer publishes here directly once it decides
        // to give up for good. Nothing consumes from it automatically; it's for manual inspection
        // (or alerting, in a real system), visible in the RabbitMQ management UI.
        await channel.QueueDeclareAsync(RabbitMqTopology.PaymentDeadLetterQueue, durable: true, exclusive: false, autoDelete: false, cancellationToken: cancellationToken);
    }
}
