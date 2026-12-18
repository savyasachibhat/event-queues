using OrderEvents.Api.Data;
using OrderEvents.Api.Models.Entities;
using OrderEvents.Api.Processors;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace OrderEvents.Tests.Unit;

public class PaymentProcessorTests
{
    private static AppDbContext CreateDb() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static async Task<int> CreateOrderAsync(AppDbContext db, int simulateFailuresBeforeSuccess)
    {
        var order = new Order { CustomerName = "Test Customer", TotalAmount = 100, SimulatePaymentFailuresBeforeSuccess = simulateFailuresBeforeSuccess };
        db.Orders.Add(order);
        await db.SaveChangesAsync();
        return order.Id;
    }

    [Fact]
    public async Task ProcessAsync_NoSimulatedFailures_SucceedsImmediately()
    {
        await using var db = CreateDb();
        var orderId = await CreateOrderAsync(db, simulateFailuresBeforeSuccess: 0);

        var outcome = await new PaymentProcessor(db, new OrderCompletionChecker(db)).ProcessAsync(orderId);

        var order = await db.Orders.FindAsync(orderId);
        Assert.Equal(PaymentOutcome.Succeeded, outcome);
        Assert.Equal(ProcessingStatus.Done, order!.PaymentStatus);
        Assert.Equal(1, order.PaymentAttemptCount);
    }

    [Fact]
    public async Task ProcessAsync_FailsFewerTimesThanMaxAttempts_EventuallyRecovers()
    {
        await using var db = CreateDb();
        var orderId = await CreateOrderAsync(db, simulateFailuresBeforeSuccess: 2);
        var processor = new PaymentProcessor(db, new OrderCompletionChecker(db));

        var first = await processor.ProcessAsync(orderId);
        var second = await processor.ProcessAsync(orderId);
        var third = await processor.ProcessAsync(orderId);

        var order = await db.Orders.FindAsync(orderId);
        Assert.Equal(PaymentOutcome.TransientFailure, first);
        Assert.Equal(PaymentOutcome.TransientFailure, second);
        Assert.Equal(PaymentOutcome.Succeeded, third);
        Assert.Equal(ProcessingStatus.Done, order!.PaymentStatus);
        Assert.Equal(3, order.PaymentAttemptCount);
    }

    [Fact]
    public async Task ProcessAsync_FailsAtLeastMaxAttemptsTimes_EndsUpPermanentlyFailed()
    {
        await using var db = CreateDb();
        var orderId = await CreateOrderAsync(db, simulateFailuresBeforeSuccess: 3);
        var processor = new PaymentProcessor(db, new OrderCompletionChecker(db));

        await processor.ProcessAsync(orderId);
        await processor.ProcessAsync(orderId);
        var third = await processor.ProcessAsync(orderId);

        var order = await db.Orders.FindAsync(orderId);
        Assert.Equal(PaymentOutcome.PermanentFailure, third);
        Assert.Equal(ProcessingStatus.Failed, order!.PaymentStatus);
        Assert.Equal(OrderStatus.Failed, order.Status);
        Assert.Contains("Gave up", order.PaymentErrorMessage);
    }
}
