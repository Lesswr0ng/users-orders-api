using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace UsersOrders.Api.Domain;

public class User
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = null!;

    public string Name { get; set; } = null!;
    public string Email { get; set; } = null!;
    public string City { get; set; } = null!;
    public DateTime CreatedAt { get; set; }

    // Optimistic concurrency: incremented on every update
    public int Version { get; set; }
}
