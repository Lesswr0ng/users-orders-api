using System.Text.RegularExpressions;
using MongoDB.Bson;
using MongoDB.Driver;
using UsersOrders.Api.Data;
using UsersOrders.Api.Domain;
using UsersOrders.Api.Dtos;
using UsersOrders.Api.Errors;
using UsersOrders.Api.Filters;

namespace UsersOrders.Api.Repositories;

public interface IUserRepository
{
    Task<PagedResult<User>> GetAsync(UserFilter filter, CancellationToken ct);
    Task<User?> GetByIdAsync(string id, CancellationToken ct);
    Task<bool> ExistsOnPrimaryAsync(string id, CancellationToken ct);
    Task CreateAsync(User user, CancellationToken ct);
    Task<User> UpdateAsync(string id, string name, string email, string city, int expectedVersion, CancellationToken ct);
    Task<(bool Deleted, List<string> DeletedOrderIds)> DeleteWithOrdersAsync(string id, CancellationToken ct);
}

public class UserRepository(MongoContext context) : IUserRepository
{
    private readonly IMongoCollection<User> _users = context.Users;
    private readonly IMongoCollection<Order> _orders = context.Orders;

    public async Task<PagedResult<User>> GetAsync(UserFilter filter, CancellationToken ct)
    {
        var b = Builders<User>.Filter;
        var query = b.Empty;

        if (!string.IsNullOrWhiteSpace(filter.Name))
            query &= b.Regex(u => u.Name, new BsonRegularExpression(Regex.Escape(filter.Name), "i"));
        if (!string.IsNullOrWhiteSpace(filter.Email))
            query &= b.Regex(u => u.Email, new BsonRegularExpression(Regex.Escape(filter.Email), "i"));
        if (!string.IsNullOrWhiteSpace(filter.City))
            query &= b.Eq(u => u.City, filter.City);

        var sort = filter.SortBy == "name"
            ? (filter.Desc ? Builders<User>.Sort.Descending(u => u.Name) : Builders<User>.Sort.Ascending(u => u.Name))
            : (filter.Desc ? Builders<User>.Sort.Descending(u => u.CreatedAt) : Builders<User>.Sort.Ascending(u => u.CreatedAt));

        var total = await _users.CountDocumentsAsync(query, cancellationToken: ct);
        var items = await _users.Find(query)
            .Sort(sort)
            .Skip((filter.Page - 1) * filter.PageSize)
            .Limit(filter.PageSize)
            .ToListAsync(ct);

        return new PagedResult<User>(items, filter.Page, filter.PageSize, total);
    }

    public async Task<User?> GetByIdAsync(string id, CancellationToken ct)
    {
        if (!ObjectId.TryParse(id, out _)) return null;
        return await _users.Find(Builders<User>.Filter.Eq(u => u.Id, id)).FirstOrDefaultAsync(ct);
    }

    // Read from the primary: a secondary may not have replicated a just-created user yet
    public async Task<bool> ExistsOnPrimaryAsync(string id, CancellationToken ct)
    {
        if (!ObjectId.TryParse(id, out _)) return false;
        return await _users.WithReadPreference(ReadPreference.Primary)
            .Find(Builders<User>.Filter.Eq(u => u.Id, id))
            .AnyAsync(ct);
    }

    public async Task CreateAsync(User user, CancellationToken ct)
    {
        try
        {
            await _users.InsertOneAsync(user, cancellationToken: ct);
        }
        catch (MongoWriteException ex) when (ex.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            throw new ConflictException($"Email '{user.Email}' is already used");
        }
    }

    // Atomic "update only if version matches" -> optimistic concurrency.
    // Two parallel PUTs with the same version: one succeeds, the other gets 409.
    public async Task<User> UpdateAsync(string id, string name, string email, string city, int expectedVersion, CancellationToken ct)
    {
        if (!ObjectId.TryParse(id, out _)) throw new NotFoundException($"User {id} not found");

        var filter = Builders<User>.Filter.Eq(u => u.Id, id)
                   & Builders<User>.Filter.Eq(u => u.Version, expectedVersion);

        var update = Builders<User>.Update
            .Set(u => u.Name, name)
            .Set(u => u.Email, email)
            .Set(u => u.City, city)
            .Inc(u => u.Version, 1);

        User? updated;
        try
        {
            updated = await _users.FindOneAndUpdateAsync(filter, update,
                new FindOneAndUpdateOptions<User> { ReturnDocument = ReturnDocument.After }, ct);
        }
        catch (MongoCommandException ex) when (ex.Code == 11000)
        {
            throw new ConflictException($"Email '{email}' is already used");
        }

        if (updated is not null) return updated;

        if (!await ExistsOnPrimaryAsync(id, ct)) throw new NotFoundException($"User {id} not found");
        throw new ConflictException($"User {id} was modified by someone else (version {expectedVersion} is stale)");
    }

    // User + all his orders deleted in one transaction (transactions need a replica set)
    public async Task<(bool Deleted, List<string> DeletedOrderIds)> DeleteWithOrdersAsync(string id, CancellationToken ct)
    {
        if (!ObjectId.TryParse(id, out _)) return (false, new List<string>());

        using var session = await context.Client.StartSessionAsync(cancellationToken: ct);

        // Reads inside a transaction must use the primary
        var txOptions = new TransactionOptions(readPreference: ReadPreference.Primary);

        return await session.WithTransactionAsync(async (s, token) =>
        {
            var userFilter = Builders<User>.Filter.Eq(u => u.Id, id);
            var ordersFilter = Builders<Order>.Filter.Eq(o => o.UserId, id);

            var result = await _users.DeleteOneAsync(s, userFilter, cancellationToken: token);
            if (result.DeletedCount == 0) return (false, new List<string>());

            var orderIds = await _orders.Find(s, ordersFilter).Project(o => o.Id).ToListAsync(token);
            await _orders.DeleteManyAsync(s, ordersFilter, cancellationToken: token);

            return (true, orderIds);
        }, txOptions, ct);
    }
}
