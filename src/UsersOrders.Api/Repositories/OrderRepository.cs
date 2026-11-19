using System.Text.RegularExpressions;
using MongoDB.Bson;
using MongoDB.Driver;
using UsersOrders.Api.Data;
using UsersOrders.Api.Domain;
using UsersOrders.Api.Dtos;
using UsersOrders.Api.Errors;
using UsersOrders.Api.Filters;

namespace UsersOrders.Api.Repositories;

public interface IOrderRepository
{
    Task<PagedResult<Order>> GetAsync(OrderFilter filter, CancellationToken ct);
    Task<Order?> GetByIdAsync(string id, CancellationToken ct);
    Task CreateAsync(Order order, CancellationToken ct);
    Task<Order> UpdateAsync(string id, string product, int quantity, decimal unitPrice, OrderStatus status, int expectedVersion, CancellationToken ct);
    Task<bool> DeleteAsync(string id, CancellationToken ct);
}

public class OrderRepository(MongoContext context) : IOrderRepository
{
    private readonly IMongoCollection<Order> _orders = context.Orders;

    public async Task<PagedResult<Order>> GetAsync(OrderFilter filter, CancellationToken ct)
    {
        var b = Builders<Order>.Filter;
        var query = b.Empty;

        if (!string.IsNullOrWhiteSpace(filter.UserId))
        {
            if (!ObjectId.TryParse(filter.UserId, out _)) throw new BadRequestException("Invalid userId");
            query &= b.Eq(o => o.UserId, filter.UserId);
        }
        if (filter.Status.HasValue)
            query &= b.Eq(o => o.Status, filter.Status.Value);
        if (!string.IsNullOrWhiteSpace(filter.Product))
            query &= b.Regex(o => o.Product, new BsonRegularExpression(Regex.Escape(filter.Product), "i"));
        if (filter.MinTotal.HasValue)
            query &= b.Gte(o => o.Total, filter.MinTotal.Value);
        if (filter.MaxTotal.HasValue)
            query &= b.Lte(o => o.Total, filter.MaxTotal.Value);
        if (filter.From.HasValue)
            query &= b.Gte(o => o.CreatedAt, filter.From.Value);
        if (filter.To.HasValue)
            query &= b.Lte(o => o.CreatedAt, filter.To.Value);

        var sort = filter.SortBy == "total"
            ? (filter.Desc ? Builders<Order>.Sort.Descending(o => o.Total) : Builders<Order>.Sort.Ascending(o => o.Total))
            : (filter.Desc ? Builders<Order>.Sort.Descending(o => o.CreatedAt) : Builders<Order>.Sort.Ascending(o => o.CreatedAt));

        var total = await _orders.CountDocumentsAsync(query, cancellationToken: ct);
        var items = await _orders.Find(query)
            .Sort(sort)
            .Skip((filter.Page - 1) * filter.PageSize)
            .Limit(filter.PageSize)
            .ToListAsync(ct);

        return new PagedResult<Order>(items, filter.Page, filter.PageSize, total);
    }

    public async Task<Order?> GetByIdAsync(string id, CancellationToken ct)
    {
        if (!ObjectId.TryParse(id, out _)) return null;
        return await _orders.Find(Builders<Order>.Filter.Eq(o => o.Id, id)).FirstOrDefaultAsync(ct);
    }

    public Task CreateAsync(Order order, CancellationToken ct) =>
        _orders.InsertOneAsync(order, cancellationToken: ct);

    // Atomic "update only if version matches" -> optimistic concurrency
    public async Task<Order> UpdateAsync(string id, string product, int quantity, decimal unitPrice, OrderStatus status, int expectedVersion, CancellationToken ct)
    {
        if (!ObjectId.TryParse(id, out _)) throw new NotFoundException($"Order {id} not found");

        var filter = Builders<Order>.Filter.Eq(o => o.Id, id)
                   & Builders<Order>.Filter.Eq(o => o.Version, expectedVersion);

        var update = Builders<Order>.Update
            .Set(o => o.Product, product)
            .Set(o => o.Quantity, quantity)
            .Set(o => o.UnitPrice, unitPrice)
            .Set(o => o.Total, quantity * unitPrice)
            .Set(o => o.Status, status)
            .Inc(o => o.Version, 1);

        var updated = await _orders.FindOneAndUpdateAsync(filter, update,
            new FindOneAndUpdateOptions<Order> { ReturnDocument = ReturnDocument.After }, ct);

        if (updated is not null) return updated;

        var exists = await _orders.WithReadPreference(ReadPreference.Primary)
            .Find(Builders<Order>.Filter.Eq(o => o.Id, id))
            .AnyAsync(ct);

        if (!exists) throw new NotFoundException($"Order {id} not found");
        throw new ConflictException($"Order {id} was modified by someone else (version {expectedVersion} is stale)");
    }

    public async Task<bool> DeleteAsync(string id, CancellationToken ct)
    {
        if (!ObjectId.TryParse(id, out _)) return false;
        var result = await _orders.DeleteOneAsync(Builders<Order>.Filter.Eq(o => o.Id, id), ct);
        return result.DeletedCount > 0;
    }
}
