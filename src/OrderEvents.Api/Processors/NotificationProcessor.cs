using OrderEvents.Api.Data;
using OrderEvents.Api.Models.Entities;

namespace OrderEvents.Api.Processors;

public class NotificationProcessor(AppDbContext db, OrderCompletionChecker completionChecker)
{
    public async Task ProcessAsync(int orderId)
    {
        var order = await db.Orders.FindAsync(orderId)
            ?? throw new InvalidOperationException($"Order {orderId} not found.");

        order.NotificationStatus = ProcessingStatus.Done;
        order.NotificationProcessedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync();

        await completionChecker.CheckAsync(orderId);
    }
}
