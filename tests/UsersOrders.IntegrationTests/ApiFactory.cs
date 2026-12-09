using Microsoft.AspNetCore.Mvc.Testing;
using MongoDB.Bson;
using MongoDB.Driver;
using Testcontainers.MongoDb;
using Testcontainers.Redis;

namespace UsersOrders.IntegrationTests;

// Starts real MongoDB (single-node replica set, so transactions work) and Redis in Docker,
// then runs the whole API in memory pointed at them. One instance is shared by all tests.
public class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private const string Database = "usersorders_tests";

    private readonly MongoDbContainer _mongo = new MongoDbBuilder()
        .WithImage("mongo:7")
        .WithUsername(string.Empty)   // no login: throwaway test database
        .WithPassword(string.Empty)
        .WithReplicaSet()
        .Build();

    private readonly RedisContainer _redis = new RedisBuilder()
        .WithImage("redis:7-alpine")
        .Build();

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_mongo.StartAsync(), _redis.StartAsync());

          // Talk to the container's port directly (the replica set member's own host name isn't reachable from here)
          var mongoConnectionString = new MongoUrlBuilder(_mongo.GetConnectionString())
          {
               DirectConnection = true,
               Username = null,
               Password = null
          }.ToString();

          // Same keys as in docker-compose.yml; read by the API when it starts (first CreateClient call)
          Environment.SetEnvironmentVariable("Mongo__ConnectionString", mongoConnectionString);
        Environment.SetEnvironmentVariable("Mongo__Database", Database);
        Environment.SetEnvironmentVariable("Mongo__ReadNodeTag", "");
        Environment.SetEnvironmentVariable("ConnectionStrings__Redis", _redis.GetConnectionString() + ",abortConnect=false");

        // Same unique email index that mongo/init.js creates
        var users = new MongoClient(mongoConnectionString)
            .GetDatabase(Database)
            .GetCollection<BsonDocument>("users");
        await users.Indexes.CreateOneAsync(new CreateIndexModel<BsonDocument>(
            Builders<BsonDocument>.IndexKeys.Ascending("email"),
            new CreateIndexOptions { Unique = true }));
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await _mongo.DisposeAsync();
        await _redis.DisposeAsync();
    }
}

[CollectionDefinition(Name)]
public class ApiCollection : ICollectionFixture<ApiFactory>
{
    public const string Name = "api";
}
