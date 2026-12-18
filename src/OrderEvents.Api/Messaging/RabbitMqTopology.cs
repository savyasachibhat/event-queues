namespace OrderEvents.Api.Messaging;

// The whole queue layout in one place. See README for the diagram - short version: one event
// fans out to three independent queues; the payment queue's failures loop through a delay queue
// (TTL + dead-letter-exchange, the standard way to do delayed retries in RabbitMQ without a
// plugin) before coming back for another attempt, and permanently-failed payments are published
// straight to a final, un-consumed "parking lot" queue for manual inspection.
public static class RabbitMqTopology
{
    public const string OrdersExchange = "orders";
    public const string OrderPlacedRoutingKey = "order.placed";

    public const string InventoryQueue = "orders.inventory";
    public const string NotificationsQueue = "orders.notifications";
    public const string PaymentQueue = "orders.payment";

    public const string RetryExchange = "orders.retry";
    public const string RetryRoutingKey = "retry";
    public const string PaymentRetryQueue = "orders.payment.retry";
    public const int RetryDelayMilliseconds = 5000;

    public const string PaymentDeadLetterQueue = "orders.payment.dlq";
}
