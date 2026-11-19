using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Conventions;
using MongoDB.Driver;
using UsersOrders.Api.Domain;

namespace UsersOrders.Api.Data;

public class MongoContext
{
    public MongoContext(IMongoClient client, IOptions<MongoSettings> options)
    {
        Client = client;
        var database = client.GetDatabase(options.Value.Database);
        Users = database.GetCollection<User>("users");
        Orders = database.GetCollection<Order>("orders");
    }

    public IMongoClient Client { get; }
    public IMongoCollection<User> Users { get; }
    public IMongoCollection<Order> Orders { get; }

    // Must run before any collection is used: camelCase field names (match the seed script),
    // enums stored as strings, unknown fields ignored.
    public static void RegisterConventions()
    {
        var pack = new ConventionPack
        {
            new CamelCaseElementNameConvention(),
            new EnumRepresentationConvention(BsonType.String),
            new IgnoreExtraElementsConvention(true)
        };
        ConventionRegistry.Register("app", pack, _ => true);
    }

    // Each API instance reads from "its" replica (tag node:X); writes always go to the primary.
    // The empty TagSet is a fallback: if that node is down, read from any member.
    public static MongoClient CreateClient(MongoSettings settings)
    {
        var clientSettings = MongoClientSettings.FromConnectionString(settings.ConnectionString);

        if (!string.IsNullOrWhiteSpace(settings.ReadNodeTag))
        {
            clientSettings.ReadPreference = new ReadPreference(
                ReadPreferenceMode.Nearest,
                new[]
                {
                    new TagSet(new[] { new Tag("node", settings.ReadNodeTag) }),
                    new TagSet()
                });
        }

        return new MongoClient(clientSettings);
    }
}
