using System.Text.Json;
using OrderEvents.Api.Events;
using OrderEvents.Api.Processors;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace OrderEvents.Api.Messaging;

public class PaymentConsumerService(
    RabbitMqConnectionProvider connectionProvider,
    IServiceScopeFactory scopeFactory,
    ILogger<PaymentConsumerService> logger) : BackgroundService
{
    private IChannel? _channel;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var connection = await connectionProvider.GetConnectionAsync(stoppingToken);
        _channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);
        await _channel.BasicQosAsync(0, 1, false, stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(_channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            int? orderId = null;
            try
            {
                var evt = JsonSerializer.Deserialize<OrderPlacedEvent>(ea.Body.Span)
                    ?? throw new InvalidOperationException("Could not deserialize OrderPlacedEvent.");
                orderId = evt.OrderId;

                using var scope = scopeFactory.CreateScope();
                var processor = scope.ServiceProvider.GetRequiredService<PaymentProcessor>();
                var outcome = await processor.ProcessAsync(evt.OrderId);

                switch (outcome)
                {
                    case PaymentOutcome.Succeeded:
                        await _channel.BasicAckAsync(ea.DeliveryTag, false, stoppingToken);
                        break;

                    case PaymentOutcome.TransientFailure:
                        // Not requeued back to this same queue - the queue's dead-letter-exchange
                        // (configured in RabbitMqTopologyInitializer) routes it to the retry
                        // "waiting room" instead, which redelivers it here after a delay.
                        await _channel.BasicNackAsync(ea.DeliveryTag, false, requeue: false, stoppingToken);
                        break;

                    case PaymentOutcome.PermanentFailure:
                        // Published directly to the final dead-letter queue (default exchange,
                        // routing key = queue name), then acked off the main queue - this is a
                        // deliberate "give up", not an error, so it doesn't go through the retry path.
                        await _channel.BasicPublishAsync(
                            exchange: string.Empty,
                            routingKey: RabbitMqTopology.PaymentDeadLetterQueue,
                            mandatory: false,
                            basicProperties: new BasicProperties { Persistent = true, ContentType = "application/json" },
                            body: ea.Body,
                            cancellationToken: stoppingToken);
                        await _channel.BasicAckAsync(ea.DeliveryTag, false, stoppingToken);
                        break;
                }
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Payment consumer failed unexpectedly for order {OrderId} - requeueing.", orderId);
                await _channel.BasicNackAsync(ea.DeliveryTag, false, requeue: true, stoppingToken);
            }
        };

        await _channel.BasicConsumeAsync(RabbitMqTopology.PaymentQueue, autoAck: false, consumer, stoppingToken);
        await Task.Delay(Timeout.Infinite, stoppingToken);
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_channel is not null)
        {
            await _channel.CloseAsync(cancellationToken);
        }

        await base.StopAsync(cancellationToken);
    }
}
