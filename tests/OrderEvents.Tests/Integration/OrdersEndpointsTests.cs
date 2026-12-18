using System.Net;
using System.Net.Http.Json;
using OrderEvents.Api.Messaging;
using OrderEvents.Api.Models.Dtos;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace OrderEvents.Tests.Integration;

public class OrdersEndpointsTests : IAsyncLifetime
{
    private CustomWebApplicationFactory _factory = null!;
    private HttpClient _client = null!;

    public Task InitializeAsync()
    {
        _factory = new CustomWebApplicationFactory();
        _client = _factory.CreateClient();
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task Create_ValidOrder_PublishesOrderPlacedEvent()
    {
        var response = await _client.PostAsJsonAsync("/api/orders",
            new CreateOrderRequest("Ananya Iyer", 1999.00m, SimulatePaymentFailuresBeforeSuccess: 0));
        var created = await response.Content.ReadFromJsonAsync<OrderResponse>();

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("Placed", created!.Status);

        var eventBus = _factory.Services.GetRequiredService<InMemoryEventBus>();
        var published = Assert.Single(eventBus.PublishedEvents);
        Assert.Equal(created.Id, published.OrderId);
        Assert.Equal("Ananya Iyer", published.CustomerName);
    }

    [Fact]
    public async Task GetById_UnknownId_Returns404()
    {
        var response = await _client.GetAsync("/api/orders/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetAll_ReturnsCreatedOrders()
    {
        await _client.PostAsJsonAsync("/api/orders", new CreateOrderRequest("Ananya Iyer", 500.00m));
        await _client.PostAsJsonAsync("/api/orders", new CreateOrderRequest("Rohan Mehta", 750.00m));

        var orders = await _client.GetFromJsonAsync<List<OrderResponse>>("/api/orders");

        Assert.True(orders!.Count >= 2);
    }

    [Fact]
    public async Task Create_ClampsSimulatedFailuresToMaxAttempts()
    {
        var response = await _client.PostAsJsonAsync("/api/orders",
            new CreateOrderRequest("Kavya Nair", 250.00m, SimulatePaymentFailuresBeforeSuccess: 999));
        var created = await response.Content.ReadFromJsonAsync<OrderResponse>();

        var eventBus = _factory.Services.GetRequiredService<InMemoryEventBus>();
        var published = eventBus.PublishedEvents.First(e => e.OrderId == created!.Id);

        Assert.Equal(3, published.SimulatePaymentFailuresBeforeSuccess);
    }
}
