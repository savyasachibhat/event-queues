namespace OrderEvents.Api.Models.Dtos;

public record CreateOrderRequest(string CustomerName, decimal TotalAmount, int SimulatePaymentFailuresBeforeSuccess = 0);

public record OrderResponse(
    int Id,
    string CustomerName,
    decimal TotalAmount,
    string Status,
    DateTime CreatedAtUtc,
    string InventoryStatus,
    DateTime? InventoryProcessedAtUtc,
    string NotificationStatus,
    DateTime? NotificationProcessedAtUtc,
    string PaymentStatus,
    DateTime? PaymentProcessedAtUtc,
    int PaymentAttemptCount,
    string? PaymentErrorMessage);
