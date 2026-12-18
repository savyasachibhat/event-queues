namespace OrderEvents.Api.Events;

// The message contract published to the "orders" exchange - every consumer deserializes exactly
// this shape, regardless of what it does with it.
public record OrderPlacedEvent(int OrderId, string CustomerName, decimal TotalAmount, int SimulatePaymentFailuresBeforeSuccess);
