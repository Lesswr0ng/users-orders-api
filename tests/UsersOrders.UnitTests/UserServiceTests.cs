using NSubstitute;
using UsersOrders.Api.Caching;
using UsersOrders.Api.Domain;
using UsersOrders.Api.Errors;
using UsersOrders.Api.Repositories;
using UsersOrders.Api.Services;

namespace UsersOrders.UnitTests;

// UserService with mocked repositories and cache: no database, no Redis
public class UserServiceTests
{
    private const string UserId = "6740c1f2a9b3e45d12f0a7c3";

    private readonly IUserRepository _users = Substitute.For<IUserRepository>();
    private readonly IOrderRepository _orders = Substitute.For<IOrderRepository>();
    private readonly ICacheService _cache = Substitute.For<ICacheService>();
    private readonly UserService _service;

    public UserServiceTests()
    {
        _service = new UserService(_users, _orders, _cache);
    }

    private static User NewUser() => new()
    {
        Id = UserId,
        Name = "Ion Popescu",
        Email = "ion@example.com",
        City = "Chisinau"
    };

    // 1. Cache hit: the database is not queried at all
    [Fact]
    public async Task GetById_CacheHit_ReturnsCachedUserWithoutQueryingDatabase()
    {
        var user = NewUser();
        _cache.GetAsync<User>(CacheKeys.User(UserId), Arg.Any<CancellationToken>()).Returns(user);

        var result = await _service.GetByIdAsync(UserId, CancellationToken.None);

        Assert.Same(user, result);
        await _users.DidNotReceive().GetByIdAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    // 2. Cache miss: read from the database, then store in the cache (cache-aside)
    [Fact]
    public async Task GetById_CacheMiss_LoadsFromDatabaseAndStoresInCache()
    {
        var user = NewUser();
        _users.GetByIdAsync(UserId, Arg.Any<CancellationToken>()).Returns(user);

        var result = await _service.GetByIdAsync(UserId, CancellationToken.None);

        Assert.Same(user, result);
        await _cache.Received(1).SetAsync(CacheKeys.User(UserId), user, Arg.Any<CancellationToken>());
    }

    // 3. Not in cache and not in the database -> 404
    [Fact]
    public async Task GetById_UnknownUser_ThrowsNotFound()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => _service.GetByIdAsync(UserId, CancellationToken.None));
        await _cache.DidNotReceive().SetAsync(Arg.Any<string>(), Arg.Any<User>(), Arg.Any<CancellationToken>());
    }
}
