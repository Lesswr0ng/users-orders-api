using MongoDB.Bson;
using UsersOrders.Api.Caching;
using UsersOrders.Api.Domain;
using UsersOrders.Api.Dtos;
using UsersOrders.Api.Errors;
using UsersOrders.Api.Filters;
using UsersOrders.Api.Repositories;

namespace UsersOrders.Api.Services;

public interface IUserService
{
    Task<PagedResult<User>> GetAsync(UserFilter filter, CancellationToken ct);
    Task<User> GetByIdAsync(string id, CancellationToken ct);
    Task<User> CreateAsync(CreateUserRequest request, CancellationToken ct);
    Task<User> UpdateAsync(string id, UpdateUserRequest request, CancellationToken ct);
    Task DeleteAsync(string id, CancellationToken ct);
    Task<PagedResult<Order>> GetOrdersAsync(string userId, OrderFilter filter, CancellationToken ct);
}

// Cache-aside for reads by id, write-through on create/update, invalidate on delete.
// Lists (filtered queries) are not cached: too many key combinations to invalidate correctly.
public class UserService(IUserRepository users, IOrderRepository orders, ICacheService cache) : IUserService
{
    public Task<PagedResult<User>> GetAsync(UserFilter filter, CancellationToken ct) =>
        users.GetAsync(filter, ct);

    public async Task<User> GetByIdAsync(string id, CancellationToken ct)
    {
        var cached = await cache.GetAsync<User>(CacheKeys.User(id), ct);
        if (cached is not null) return cached;

        var user = await users.GetByIdAsync(id, ct) ?? throw new NotFoundException($"User {id} not found");
        await cache.SetAsync(CacheKeys.User(id), user, ct);
        return user;
    }

    public async Task<User> CreateAsync(CreateUserRequest request, CancellationToken ct)
    {
        var user = new User
        {
            Id = ObjectId.GenerateNewId().ToString(),
            Name = request.Name,
            Email = request.Email,
            City = request.City,
            CreatedAt = DateTime.UtcNow,
            Version = 0
        };

        await users.CreateAsync(user, ct);
        await cache.SetAsync(CacheKeys.User(user.Id), user, ct);
        return user;
    }

    public async Task<User> UpdateAsync(string id, UpdateUserRequest request, CancellationToken ct)
    {
        var user = await users.UpdateAsync(id, request.Name, request.Email, request.City, request.Version, ct);
        // write-through: next GET gets the fresh value even if this instance's replica is still behind
        await cache.SetAsync(CacheKeys.User(id), user, ct);
        return user;
    }

    public async Task DeleteAsync(string id, CancellationToken ct)
    {
        var (deleted, orderIds) = await users.DeleteWithOrdersAsync(id, ct);
        if (!deleted) throw new NotFoundException($"User {id} not found");

        await cache.RemoveAsync(CacheKeys.User(id), ct);
        foreach (var orderId in orderIds)
            await cache.RemoveAsync(CacheKeys.Order(orderId), ct);
    }

    // GET /api/users/{id}/orders
    public async Task<PagedResult<Order>> GetOrdersAsync(string userId, OrderFilter filter, CancellationToken ct)
    {
        if (!await users.ExistsOnPrimaryAsync(userId, ct)) throw new NotFoundException($"User {userId} not found");

        filter.UserId = userId;
        return await orders.GetAsync(filter, ct);
    }
}
