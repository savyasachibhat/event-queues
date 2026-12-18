namespace OrderEvents.Api.Models.Entities;

// One event (OrderPlaced) triggers three independent consumers - this entity tracks each of
// their outcomes separately, plus an overall Status derived from all three.
public class Order
{
    public int Id { get; set; }
    public required string CustomerName { get; set; }
    public decimal TotalAmount { get; set; }
    public OrderStatus Status { get; set; } = OrderStatus.Placed;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public ProcessingStatus InventoryStatus { get; set; } = ProcessingStatus.Pending;
    public DateTime? InventoryProcessedAtUtc { get; set; }

    public ProcessingStatus NotificationStatus { get; set; } = ProcessingStatus.Pending;
    public DateTime? NotificationProcessedAtUtc { get; set; }

    public ProcessingStatus PaymentStatus { get; set; } = ProcessingStatus.Pending;
    public DateTime? PaymentProcessedAtUtc { get; set; }
    public int PaymentAttemptCount { get; set; }
    public string? PaymentErrorMessage { get; set; }

    // How many times the demo payment processor fails on purpose before letting the order
    // succeed - 0 means "just process normally". Lets a demo reliably show either "recovered
    // after a retry" or "gave up and landed in the dead-letter queue".
    public int SimulatePaymentFailuresBeforeSuccess { get; set; }
}
