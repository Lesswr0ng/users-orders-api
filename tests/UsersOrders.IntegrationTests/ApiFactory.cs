using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Microsoft.AspNetCore.Mvc.Testing;
using MongoDB.Bson;
using MongoDB.Driver;
using Testcontainers.Redis;

namespace UsersOrders.IntegrationTests;

// Starts real MongoDB (single-node replica set, so transactions work) and Redis in Docker,
// then runs the whole API in memory pointed at them. One instance is shared by all tests.
public class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
     private const string Database = "usersorders_tests";

     // Plain mongo:7 container, no authentication (same as docker-compose.yml)
     private readonly IContainer _mongo = new ContainerBuilder()
         .WithImage("mongo:7")
         .WithCommand("--replSet", "rs0", "--bind_ip_all")
         .WithPortBinding(27017, true)
         .WithWaitStrategy(Wait.ForUnixContainer()
             .UntilCommandIsCompleted("mongosh", "--quiet", "--eval", "db.adminCommand('ping')"))
         .Build();

     private readonly RedisContainer _redis = new RedisBuilder()
         .WithImage("redis:7-alpine")
         .Build();

     public async Task InitializeAsync()
     {
          await Task.WhenAll(_mongo.StartAsync(), _redis.StartAsync());
          await InitiateReplicaSetAsync();

          // Talk to the container's mapped port directly
          var mongoConnectionString =
              $"mongodb://{_mongo.Hostname}:{_mongo.GetMappedPublicPort(27017)}/?directConnection=true";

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

     // Single-node replica set rs0, then wait until the node is PRIMARY (like mongo/init.js)
     private async Task InitiateReplicaSetAsync()
     {
          await _mongo.ExecAsync(new[]
          {
            "mongosh", "--quiet", "--eval",
            "rs.initiate({ _id: 'rs0', members: [{ _id: 0, host: 'localhost:27017' }] })"
        });

          for (var i = 0; i < 30; i++)
          {
               var result = await _mongo.ExecAsync(new[]
               {
                "mongosh", "--quiet", "--eval", "db.hello().isWritablePrimary"
            });
               if (result.Stdout.Trim() == "true") return;
               await Task.Delay(1000);
          }

          throw new InvalidOperationException("MongoDB replica set did not get a PRIMARY in 30 seconds");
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