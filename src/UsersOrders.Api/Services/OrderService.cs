using MongoDB.Bson;
using UsersOrders.Api.Caching;
using UsersOrders.Api.Domain;
using UsersOrders.Api.Dtos;
using UsersOrders.Api.Errors;
using UsersOrders.Api.Filters;
using UsersOrders.Api.Repositories;

namespace UsersOrders.Api.Services;

public interface IOrderService
{
    Task<PagedResult<Order>> GetAsync(OrderFilter filter, CancellationToken ct);
    Task<Order> GetByIdAsync(string id, CancellationToken ct);
    Task<Order> CreateAsync(CreateOrderRequest request, CancellationToken ct);
    Task<Order> UpdateAsync(string id, UpdateOrderRequest request, CancellationToken ct);
    Task DeleteAsync(string id, CancellationToken ct);
}

public class OrderService(IOrderRepository orders, IUserRepository users, ICacheService cache) : IOrderService
{
    public Task<PagedResult<Order>> GetAsync(OrderFilter filter, CancellationToken ct) =>
        orders.GetAsync(filter, ct);

    public async Task<Order> GetByIdAsync(string id, CancellationToken ct)
    {
        var cached = await cache.GetAsync<Order>(CacheKeys.Order(id), ct);
        if (cached is not null) return cached;

        var order = await orders.GetByIdAsync(id, ct) ?? throw new NotFoundException($"Order {id} not found");
        await cache.SetAsync(CacheKeys.Order(id), order, ct);
        return order;
    }

    public async Task<Order> CreateAsync(CreateOrderRequest request, CancellationToken ct)
    {
        if (!await users.ExistsOnPrimaryAsync(request.UserId, ct))
            throw new BadRequestException($"User {request.UserId} does not exist");

        var order = new Order
        {
            Id = ObjectId.GenerateNewId().ToString(),
            UserId = request.UserId,
            Product = request.Product,
            Quantity = request.Quantity,
            UnitPrice = request.UnitPrice,
            Total = request.Quantity * request.UnitPrice,
            Status = OrderStatus.Pending,
            CreatedAt = DateTime.UtcNow,
            Version = 0
        };

        await orders.CreateAsync(order, ct);
        await cache.SetAsync(CacheKeys.Order(order.Id), order, ct);
        return order;
    }

    public async Task<Order> UpdateAsync(string id, UpdateOrderRequest request, CancellationToken ct)
    {
        var order = await orders.UpdateAsync(id, request.Product, request.Quantity, request.UnitPrice,
            request.Status, request.Version, ct);
        await cache.SetAsync(CacheKeys.Order(id), order, ct);
        return order;
    }

    public async Task DeleteAsync(string id, CancellationToken ct)
    {
        if (!await orders.DeleteAsync(id, ct)) throw new NotFoundException($"Order {id} not found");
        await cache.RemoveAsync(CacheKeys.Order(id), ct);
    }
}
