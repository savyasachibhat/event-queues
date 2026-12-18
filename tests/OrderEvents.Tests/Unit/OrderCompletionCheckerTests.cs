using OrderEvents.Api.Data;
using OrderEvents.Api.Models.Entities;
using OrderEvents.Api.Processors;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace OrderEvents.Tests.Unit;

// Reproduces the exact bug found during manual testing: three independent consumers, each with
// their own DbContext, all react to the same event. A naive completion check (FindAsync on the
// same context the processor just used) only ever sees that processor's own update, because
// FindAsync returns the locally-tracked copy instead of re-querying - so the order never actually
// reached Completed even though all three fields were individually Done. This test uses one
// separate AppDbContext per "consumer" (same InMemory database name) to prove the fix generalizes,
// not just happens to work with a single shared context.
public class OrderCompletionCheckerTests
{
    private static AppDbContext CreateDb(string databaseName) =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(databaseName).Options);

    [Fact]
    public async Task ThreeSeparateContexts_EachCompletingTheirOwnPart_StillFlipsOrderToCompleted()
    {
        var databaseName = Guid.NewGuid().ToString();
        int orderId;

        await using (var setupDb = CreateDb(databaseName))
        {
            var order = new Order { CustomerName = "Test Customer", TotalAmount = 100 };
            setupDb.Orders.Add(order);
            await setupDb.SaveChangesAsync();
            orderId = order.Id;
        }

        await using (var inventoryDb = CreateDb(databaseName))
        {
            await new InventoryProcessor(inventoryDb, new OrderCompletionChecker(inventoryDb)).ProcessAsync(orderId);
        }

        await using (var notificationDb = CreateDb(databaseName))
        {
            await new NotificationProcessor(notificationDb, new OrderCompletionChecker(notificationDb)).ProcessAsync(orderId);
        }

        await using (var paymentDb = CreateDb(databaseName))
        {
            await new PaymentProcessor(paymentDb, new OrderCompletionChecker(paymentDb)).ProcessAsync(orderId);
        }

        await using var verifyDb = CreateDb(databaseName);
        var finalOrder = await verifyDb.Orders.FindAsync(orderId);

        Assert.Equal(OrderStatus.Completed, finalOrder!.Status);
    }

    [Fact]
    public async Task OrderAlreadyPermanentlyFailed_NeverGetsFlippedBackToCompleted()
    {
        var databaseName = Guid.NewGuid().ToString();
        await using var db = CreateDb(databaseName);
        var order = new Order
        {
            CustomerName = "Test Customer",
            TotalAmount = 100,
            Status = OrderStatus.Failed,
            InventoryStatus = ProcessingStatus.Done,
            NotificationStatus = ProcessingStatus.Done,
            PaymentStatus = ProcessingStatus.Failed,
        };
        db.Orders.Add(order);
        await db.SaveChangesAsync();

        await new OrderCompletionChecker(db).CheckAsync(order.Id);

        var finalOrder = await db.Orders.FindAsync(order.Id);
        Assert.Equal(OrderStatus.Failed, finalOrder!.Status);
    }
}
