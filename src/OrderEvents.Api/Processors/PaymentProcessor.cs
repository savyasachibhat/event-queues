using OrderEvents.Api.Data;
using OrderEvents.Api.Models.Entities;

namespace OrderEvents.Api.Processors;

// Decides success, "retry me", or "give up for good" - the consumer that calls this is the one
// that translates the outcome into the right RabbitMQ acknowledgement (ack / nack-to-retry /
// publish-to-dead-letter). This class doesn't know RabbitMQ exists, which is what makes it
// directly unit-testable without a broker.
public class PaymentProcessor(AppDbContext db, OrderCompletionChecker completionChecker)
{
    public const int MaxAttempts = 3;

    public async Task<PaymentOutcome> ProcessAsync(int orderId)
    {
        var order = await db.Orders.FindAsync(orderId)
            ?? throw new InvalidOperationException($"Order {orderId} not found.");

        order.PaymentAttemptCount++;

        if (order.PaymentAttemptCount <= order.SimulatePaymentFailuresBeforeSuccess)
        {
            if (order.PaymentAttemptCount >= MaxAttempts)
            {
                order.PaymentStatus = ProcessingStatus.Failed;
                order.PaymentErrorMessage = $"Gave up after {MaxAttempts} attempts (simulated payment gateway failure).";
                order.Status = OrderStatus.Failed;
                await db.SaveChangesAsync();
                return PaymentOutcome.PermanentFailure;
            }

            order.PaymentErrorMessage = $"Attempt {order.PaymentAttemptCount} failed on purpose (simulated payment gateway failure) - retrying.";
            await db.SaveChangesAsync();
            return PaymentOutcome.TransientFailure;
        }

        order.PaymentStatus = ProcessingStatus.Done;
        order.PaymentProcessedAtUtc = DateTime.UtcNow;
        order.PaymentErrorMessage = null;
        await db.SaveChangesAsync();

        await completionChecker.CheckAsync(orderId);
        return PaymentOutcome.Succeeded;
    }
}
