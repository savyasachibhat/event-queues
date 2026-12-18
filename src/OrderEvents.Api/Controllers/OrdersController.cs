using OrderEvents.Api.Data;
using OrderEvents.Api.Events;
using OrderEvents.Api.Messaging;
using OrderEvents.Api.Models.Dtos;
using OrderEvents.Api.Models.Entities;
using OrderEvents.Api.Processors;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace OrderEvents.Api.Controllers;

[ApiController]
[Route("api/orders")]
public class OrdersController(AppDbContext db, IEventBus eventBus) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<OrderResponse>> Create(CreateOrderRequest request)
    {
        var order = new Order
        {
            CustomerName = request.CustomerName,
            TotalAmount = request.TotalAmount,
            SimulatePaymentFailuresBeforeSuccess = Math.Clamp(request.SimulatePaymentFailuresBeforeSuccess, 0, PaymentProcessor.MaxAttempts),
        };
        db.Orders.Add(order);
        await db.SaveChangesAsync();

        await eventBus.PublishOrderPlacedAsync(new OrderPlacedEvent(
            order.Id, order.CustomerName, order.TotalAmount, order.SimulatePaymentFailuresBeforeSuccess));

        return CreatedAtAction(nameof(GetById), new { id = order.Id }, ToResponse(order));
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<OrderResponse>>> GetAll()
    {
        var orders = await db.Orders.OrderByDescending(o => o.CreatedAtUtc).Take(50).ToListAsync();
        return orders.Select(ToResponse).ToList();
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<OrderResponse>> GetById(int id)
    {
        var order = await db.Orders.FindAsync(id);
        return order is null ? NotFound() : ToResponse(order);
    }

    private static OrderResponse ToResponse(Order o) => new(
        o.Id, o.CustomerName, o.TotalAmount, o.Status.ToString(), o.CreatedAtUtc,
        o.InventoryStatus.ToString(), o.InventoryProcessedAtUtc,
        o.NotificationStatus.ToString(), o.NotificationProcessedAtUtc,
        o.PaymentStatus.ToString(), o.PaymentProcessedAtUtc, o.PaymentAttemptCount, o.PaymentErrorMessage);
}
