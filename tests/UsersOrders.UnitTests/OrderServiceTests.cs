using NSubstitute;
using UsersOrders.Api.Caching;
using UsersOrders.Api.Domain;
using UsersOrders.Api.Dtos;
using UsersOrders.Api.Errors;
using UsersOrders.Api.Repositories;
using UsersOrders.Api.Services;

namespace UsersOrders.UnitTests;

// OrderService with mocked repositories and cache: no database, no Redis
public class OrderServiceTests
{
    private const string UserId = "6740c1f2a9b3e45d12f0a7c3";

    private readonly IOrderRepository _orders = Substitute.For<IOrderRepository>();
    private readonly IUserRepository _users = Substitute.For<IUserRepository>();
    private readonly ICacheService _cache = Substitute.For<ICacheService>();
    private readonly OrderService _service;

    public OrderServiceTests()
    {
        _service = new OrderService(_orders, _users, _cache);
    }

    // 4. New order: total = quantity * unit price, status Pending, version 0, saved and cached
    [Fact]
    public async Task Create_ValidOrder_ComputesTotalAndSavesPendingOrder()
    {
        _users.ExistsOnPrimaryAsync(UserId, Arg.Any<CancellationToken>()).Returns(true);

        var order = await _service.CreateAsync(
            new CreateOrderRequest(UserId, "Monitor", 3, 4299.50m), CancellationToken.None);

        Assert.Equal(12898.50m, order.Total);
        Assert.Equal(OrderStatus.Pending, order.Status);
        Assert.Equal(0, order.Version);
        await _orders.Received(1).CreateAsync(Arg.Is<Order>(o => o.Total == 12898.50m), Arg.Any<CancellationToken>());
        await _cache.Received(1).SetAsync(CacheKeys.Order(order.Id), order, Arg.Any<CancellationToken>());
    }

    // 5. Order for a user that doesn't exist -> 400, nothing saved
    [Fact]
    public async Task Create_UnknownUser_ThrowsBadRequestAndSavesNothing()
    {
        _users.ExistsOnPrimaryAsync(UserId, Arg.Any<CancellationToken>()).Returns(false);

        await Assert.ThrowsAsync<BadRequestException>(() => _service.CreateAsync(
            new CreateOrderRequest(UserId, "Monitor", 1, 100m), CancellationToken.None));

        await _orders.DidNotReceive().CreateAsync(Arg.Any<Order>(), Arg.Any<CancellationToken>());
    }
}
